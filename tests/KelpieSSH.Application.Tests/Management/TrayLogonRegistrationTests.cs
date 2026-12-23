using System.Xml.Linq;
using FluentAssertions;
using KelpieSSH.Application.Management;

namespace KelpieSSH.Application.Tests.Management;

public sealed class TrayLogonRegistrationTests
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "Kelpie 試験 & root");
    private readonly TrayLogonTask _task = new(Root, Sid);
    private readonly FakeStores _stores = new();
    private readonly List<string> _log = [];

    private TrayLogonRegistration Create() => new(_task, _stores, _stores, _log.Add);

    [Fact]
    public void BuildXml_Definition_RunsUnelevatedAtUserLogonWithoutLimits()
    {
        var root = XDocument.Parse(_task.BuildXml()).Root!;
        var ns = root.Name.Namespace;
        string Value(string name) => root.Descendants(ns + name).Single().Value;

        root.Descendants(ns + "LogonTrigger").Single().Element(ns + "UserId")!.Value.Should().Be(Sid);
        Value("LogonType").Should().Be("InteractiveToken");
        Value("RunLevel").Should().Be("LeastPrivilege");
        Value("ExecutionTimeLimit").Should().Be("PT0S");
        Value("DisallowStartIfOnBatteries").Should().Be("false");
        Value("StopIfGoingOnBatteries").Should().Be("false");
        Value("Command").Should().Be(Path.Combine(Root, "bin", "KelpieMCPTray.exe"));
        Value("Arguments").Should().Be("--install-root \"" + Root + "\"");
    }

    [Fact]
    public void Name_DifferentUserOrInstallation_IsDifferent()
    {
        new TrayLogonTask(Root, Sid + "2").Name.Should().NotBe(_task.Name);
        new TrayLogonTask(Root + "2", Sid).Name.Should().NotBe(_task.Name);
        new TrayLogonTask(Root + Path.DirectorySeparatorChar + ".", Sid).Name.Should().Be(_task.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not xml")]
    [InlineData("<Task />")]
    public void IsActive_MissingOrDamagedDefinition_ReturnsFalse(string? xml) => _task.IsActive(xml).Should().BeFalse();

    [Fact]
    public void IsActive_EnabledOmittedByScheduler_ReturnsTrue()
    {
        var root = XDocument.Parse(_task.BuildXml()).Root!;
        root.Descendants(root.Name.Namespace + "Enabled").Remove();
        _task.IsActive(root.ToString()).Should().BeTrue();
    }

    [Theory]
    [InlineData("LogonTrigger")]
    [InlineData("Settings")]
    public void IsActive_TurnedOffInTaskScheduler_ReturnsFalseButStaysOwn(string parent)
    {
        var xml = TurnedOff(parent);
        _task.IsActive(xml).Should().BeFalse();
        _task.IsOwn(xml).Should().BeTrue();
    }

    [Fact]
    public void Set_Enabled_RegistersTaskThenRemovesLegacyEntry()
    {
        _stores.Run = _task.LegacyRunValue;
        Create().Set(true);
        _stores.Calls.Should().Equal("register", "delete-run");
        Create().IsRegistered().Should().BeTrue();
    }

    [Fact]
    public void Set_EnabledTwice_DoesNotReplaceActiveTask()
    {
        Create().Set(true);
        Create().Set(true);
        _stores.Calls.Should().Equal("register");
    }

    [Fact]
    public void Set_EnabledAfterTurnedOffInTaskScheduler_RegistersAgain()
    {
        _stores.Task = TurnedOff("Settings");
        Create().Set(true);
        Create().IsRegistered().Should().BeTrue();
    }

    [Fact]
    public void Set_Disabled_RemovesTaskAndLegacyEntry()
    {
        _stores.Task = TurnedOff("Settings");
        _stores.Run = _task.LegacyRunValue;
        Create().Set(false);
        _stores.Task.Should().BeNull();
        _stores.Run.Should().BeNull();
    }

    [Fact]
    public void Set_DisabledWithForeignEntries_KeepsThemAndLogs()
    {
        _stores.Task = new TrayLogonTask(Root + "2", Sid).BuildXml();
        _stores.Run = "\"other.exe\"";
        Create().Set(false);
        _stores.Calls.Should().BeEmpty();
        _log.Should().HaveCount(2).And.OnlyContain(line => line.Contains("kept"));
    }

    [Fact]
    public void Set_DisabledWithoutEntries_OnlyLogs()
    {
        Create().Set(false);
        _stores.Calls.Should().BeEmpty();
        _log.Should().ContainSingle();
    }

    [Fact]
    public void MigrateLegacy_ActiveEntry_MovesToTask()
    {
        _stores.Run = _task.LegacyRunValue;
        Create().MigrateLegacy();
        _task.IsActive(_stores.Task).Should().BeTrue();
        _stores.Run.Should().BeNull();
    }

    [Fact]
    public void MigrateLegacy_RegistrationFails_KeepsLegacyEntry()
    {
        _stores.Run = _task.LegacyRunValue;
        _stores.RegisterError = new UnauthorizedAccessException();
        var registration = Create();
        registration.Invoking(r => r.MigrateLegacy()).Should().Throw<UnauthorizedAccessException>();
        registration.IsRegistered().Should().BeTrue();
        _stores.Run.Should().Be(_task.LegacyRunValue);
    }

    [Fact]
    public void MigrateLegacy_EntryTurnedOffByUser_ChangesNothing()
    {
        _stores.Run = _task.LegacyRunValue;
        _stores.TurnedOff = true;
        Create().MigrateLegacy();
        _stores.Calls.Should().BeEmpty();
        Create().IsRegistered().Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("\"other.exe\"")]
    public void MigrateLegacy_NoOwnEntry_ChangesNothing(string? run)
    {
        _stores.Run = run;
        Create().MigrateLegacy();
        _stores.Calls.Should().BeEmpty();
    }

    private string TurnedOff(string parent)
    {
        var root = XDocument.Parse(_task.BuildXml()).Root!;
        var ns = root.Name.Namespace;
        root.Descendants(ns + parent).Single().Element(ns + "Enabled")!.Value = "false";
        return root.ToString();
    }

    private sealed class FakeStores : ITrayLogonTaskStore, ITrayLogonRunStore
    {
        public string? Task { get; set; }
        public string? Run { get; set; }
        public bool TurnedOff { get; set; }
        public Exception? RegisterError { get; set; }
        public List<string> Calls { get; } = [];

        string? ITrayLogonTaskStore.Read() => Task;
        void ITrayLogonTaskStore.Register(string xml)
        {
            if (RegisterError is not null) throw RegisterError;
            Task = xml;
            Calls.Add("register");
        }
        void ITrayLogonTaskStore.Delete() { Task = null; Calls.Add("delete-task"); }
        string? ITrayLogonRunStore.Read() => Run;
        bool ITrayLogonRunStore.IsTurnedOff() => TurnedOff;
        void ITrayLogonRunStore.Delete() { Run = null; Calls.Add("delete-run"); }
    }
}
