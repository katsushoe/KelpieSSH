using System.Diagnostics;
using System.Text;
using FluentAssertions;
using KelpieSSH.Application.Ssh;

namespace KelpieSSH.Application.Tests.Ssh;

/// <summary>
/// Runs the real cron scripts in a local POSIX shell with stand-ins for crontab and getent.
/// </summary>
public sealed class CronCommandScriptsTests : IDisposable
{
    private const string Expression = "*/5 * * * *";
    private const string LogPath = "/var/log/kelpie/job.log";
    private const string OldLine = "0 1 * * * /opt/old >> /var/log/old.log 2>&1 # kelpie-managed:user:deploy";

    private const string Prologue = """
root="$KELPIE_TEST_ROOT"
crontab() {
    crontab_user=me
    if [ "$1" = "-u" ]; then crontab_user="$2"; shift 2; fi
    crontab_file="$root/spool/$crontab_user"
    if [ -f "$root/deny-$1" ]; then printf 'permission denied\n' >&2; return 1; fi
    case "$1" in
        -l) [ -f "$crontab_file" ] || { printf 'no crontab for %s\n' "$crontab_user" >&2; return 1; }; cat "$crontab_file" ;;
        -r) rm "$crontab_file" ;;
        -) cat > "$crontab_file" ;;
    esac
}
getent() { [ "$2" != "missing" ]; }
mv() { if [ -f "$root/deny-mv" ]; then printf 'permission denied\n' >&2; return 1; fi; command mv "$@"; }

""";

    private readonly string root = Path.Combine(Path.GetTempPath(), "kelpie-cron-" + Guid.NewGuid().ToString("N"));

    public CronCommandScriptsTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "spool"));
        Directory.CreateDirectory(Path.Combine(root, "etc", "cron.d"));
    }

    private string SystemPath => Path.Combine(root, "etc", "cron.d", "kelpie-managed");

    public void Dispose()
    {
        Directory.Delete(root, recursive: true);
    }

    [ShellFact]
    public void Write_WhenAnotherUserSharesThePrefix_KeepsTheOtherUsersEntry()
    {
        Run(CronCommandScripts.Write, "system", "deploy2", "default", Expression, "/opt/two", LogPath).ExitCode.Should().Be(0);

        var result = Run(CronCommandScripts.Write, "system", "deploy", "default", Expression, "/opt/one", LogPath);

        result.Output.Should().Contain("changed=true").And.Contain("replaced=false");
        File.ReadAllLines(SystemPath).Should().Equal(
            $"{Expression} deploy2 /opt/two >> {LogPath} 2>&1 # kelpie-managed:system:deploy2",
            $"{Expression} deploy /opt/one >> {LogPath} 2>&1 # kelpie-managed:system:deploy");
    }

    [ShellFact]
    public void Write_WhenJobNamesDiffer_KeepsOneEntryPerJob()
    {
        SetCrontab("deploy", OldLine);

        Run(CronCommandScripts.Write, "user", "deploy", "backup", Expression, "/opt/backup", LogPath);
        Run(CronCommandScripts.Write, "user", "deploy", "backup-db", Expression, "/opt/db", LogPath);
        var result = Run(CronCommandScripts.Write, "user", "deploy", "backup", Expression, "/opt/new", LogPath);

        result.Output.Should().Contain("replaced=true").And.Contain("jobName=backup")
            .And.Contain("rollbackConfirmation=cron_rollback:user:deploy:backup");
        ReadCrontab("deploy").Should().Equal(
            OldLine,
            $"{Expression} /opt/db >> {LogPath} 2>&1 # kelpie-managed:user:deploy:backup-db",
            $"{Expression} /opt/new >> {LogPath} 2>&1 # kelpie-managed:user:deploy:backup");
    }

    [ShellFact]
    public void Write_WhenJobIsDefault_ReplacesAnEntryWrittenBeforeJobNamesExisted()
    {
        SetCrontab("deploy", "MAILTO=\"\"", "", "# note", OldLine);

        Run(CronCommandScripts.Write, "user", "deploy", "default", Expression, "/opt/new", LogPath);

        ReadCrontab("deploy").Should().Equal(
            "MAILTO=\"\"", "", "# note", $"{Expression} /opt/new >> {LogPath} 2>&1 # kelpie-managed:user:deploy");
    }

    [ShellFact]
    public void Write_WhenCrontabCannotBeRead_ReportsFailureAndDoesNotReplaceIt()
    {
        SetCrontab("deploy", "0 0 * * * /opt/manual");
        Deny("-l");

        var result = Run(CronCommandScripts.Write, "user", "deploy", "default", Expression, "/opt/new", LogPath);

        result.ExitCode.Should().Be(1);
        result.Output.Should().Contain("changed=false").And.Contain("standardErrorSummary=permission denied");
        ReadCrontab("deploy").Should().Equal("0 0 * * * /opt/manual");
    }

    [ShellTheory]
    [InlineData("user", "-")]
    [InlineData("system", "mv")]
    public void Write_WhenTheChangeFails_ReportsFailure(string target, string denied)
    {
        Deny(denied);

        var result = Run(CronCommandScripts.Write, target, "deploy", "default", Expression, "/opt/new", LogPath);

        result.ExitCode.Should().Be(1);
        result.Output.Should().Contain("changed=false").And.Contain("standardErrorSummary=permission denied")
            .And.NotContain("changed=true");
        Directory.GetFileSystemEntries(Path.Combine(root, "etc", "cron.d")).Should().BeEmpty();
    }

    [ShellFact]
    public void Write_WhenRunUserIsMissing_ChangesNothing()
    {
        var result = Run(CronCommandScripts.Write, "system", "missing", "default", Expression, "/opt/new", LogPath);

        result.ExitCode.Should().Be(2);
        result.Output.Should().Contain("changed=false").And.Contain("run user does not exist");
        File.Exists(SystemPath).Should().BeFalse();
    }

    [ShellTheory]
    [InlineData("user")]
    [InlineData("system")]
    public void Remove_ThenRollback_RestoresOnlyThatEntry(string target)
    {
        Run(CronCommandScripts.Write, target, "deploy", "one", Expression, "/opt/one", LogPath);
        Run(CronCommandScripts.Write, target, "deploy", "two", Expression, "/opt/two", LogPath);

        var removed = Run(CronCommandScripts.Remove, target, "deploy", "one");
        ReadTarget(target).Should().ContainSingle().Which.Should().EndWith(":two");
        Run(CronCommandScripts.Write, target, "deploy", "three", Expression, "/opt/three", LogPath);
        var restored = Run(CronCommandScripts.Rollback, target, "deploy", "one");

        removed.Output.Should().Contain("entryExists=true").And.Contain("changed=true");
        restored.Output.Should().Contain("backupExists=true").And.Contain("restored=true");
        ReadTarget(target).Select(line => line[(line.LastIndexOf(':') + 1)..]).Should().Equal("two", "three", "one");
    }

    [ShellTheory]
    [InlineData("user")]
    [InlineData("system")]
    public void Remove_WhenItWasTheOnlyEntry_LeavesNoCrontab(string target)
    {
        Run(CronCommandScripts.Write, target, "deploy", "one", Expression, "/opt/one", LogPath);

        Run(CronCommandScripts.Remove, target, "deploy", "one").Output.Should().Contain("changed=true");

        File.Exists(target == "user" ? CrontabPath("deploy") : SystemPath).Should().BeFalse();
    }

    [ShellFact]
    public void Remove_WhenEntryIsMissing_KeepsTheBackupAndReportsNoChange()
    {
        Run(CronCommandScripts.Write, "user", "deploy", "one", Expression, "/opt/one", LogPath);
        Run(CronCommandScripts.Remove, "user", "deploy", "one");

        var result = Run(CronCommandScripts.Remove, "user", "deploy", "one");

        result.ExitCode.Should().Be(2);
        result.Output.Should().Contain("entryExists=false").And.Contain("changed=false");
        Run(CronCommandScripts.Rollback, "user", "deploy", "one").Output.Should().Contain("restored=true");
        ReadCrontab("deploy").Should().ContainSingle();
    }

    [ShellFact]
    public void Rollback_WhenTheWriteAddedTheEntry_RemovesItAndKeepsLaterManualLines()
    {
        Run(CronCommandScripts.Write, "user", "deploy", "default", Expression, "/opt/one", LogPath);
        File.AppendAllText(CrontabPath("deploy"), "0 0 * * * /opt/manual\n");

        Run(CronCommandScripts.Rollback, "user", "deploy", "default").Output.Should().Contain("restored=true");

        ReadCrontab("deploy").Should().Equal("0 0 * * * /opt/manual");
    }

    [ShellFact]
    public void Rollback_WhenOnlyAnOldWholeFileBackupExists_TakesOnlyThisEntryFromIt()
    {
        SetCrontab("deploy", "0 0 * * * /opt/manual", OldLine.Replace("/opt/old", "/opt/new"));
        var backupDirectory = Path.Combine(root, "var", "backups", "kelpie", "cron");
        Directory.CreateDirectory(backupDirectory);
        File.WriteAllText(Path.Combine(backupDirectory, "user-deploy-latest.cron"), "5 5 * * * /opt/gone\n" + OldLine + "\n");

        Run(CronCommandScripts.Rollback, "user", "deploy", "default").Output.Should().Contain("restored=true");

        ReadCrontab("deploy").Should().Equal("0 0 * * * /opt/manual", OldLine);
    }

    [ShellFact]
    public void Rollback_WhenNoBackupExists_ReportsIt()
    {
        var result = Run(CronCommandScripts.Rollback, "user", "deploy", "one");

        result.ExitCode.Should().Be(2);
        result.Output.Should().Contain("backupExists=false").And.Contain("restored=false");
    }

    [ShellFact]
    public void CheckWrite_ReportsTokenAndWhetherTheEntryExists()
    {
        Run(CronCommandScripts.Write, "system", "deploy", "one", Expression, "/opt/one", LogPath);

        var existing = Run(CronCommandScripts.CheckWrite, "system", "deploy", "one", Expression, "/opt/one", LogPath);
        var added = Run(CronCommandScripts.CheckWrite, "system", "deploy", "default", Expression, "/opt/one", LogPath);
        var hidden = Run(CronCommandScripts.CheckWrite, "user", "deploy", "one", Expression, "/opt/one", LogPath);

        existing.Output.Should().Contain("entryExists=true").And.Contain("confirmation=cron_write:system:deploy:one\n");
        added.Output.Should().Contain("entryExists=false").And.Contain("confirmation=cron_write:system:deploy\n");
        hidden.Output.Should().Contain("entryExists=unknown");
    }

    [ShellFact]
    public void List_WhenUserIsGiven_ReadsOnlyThatUsersCrontab()
    {
        SetCrontab("me", "0 1 * * * /opt/mine");
        SetCrontab("deploy", "# comment", "0 2 * * * /opt/theirs");
        File.WriteAllText(SystemPath, "0 3 * * * root /opt/system\n");

        var own = Run(CronCommandScripts.List, "100");
        own.ExitCode.Should().Be(0);
        own.Output.Should().Contain("/opt/mine").And.Contain("/opt/system").And.NotContain("/opt/theirs");
        Run(CronCommandScripts.List, "100", "deploy").Should().Be((0, "user-crontab(deploy):0 2 * * * /opt/theirs\n"));
        Run(CronCommandScripts.List, "100", "nobody").Should().Be((0, string.Empty));
    }

    [ShellTheory]
    [InlineData("1", 1)]
    [InlineData("2", 2)]
    [InlineData("3", 3)]
    [InlineData("4", 3)]
    public void List_WhetherOrNotTheLimitIsReached_Succeeds(string limit, int expectedLines)
    {
        File.WriteAllText(SystemPath, "0 3 * * * root /opt/system\n");
        SetCrontab("me", "0 1 * * * /opt/one", "0 2 * * * /opt/two", "# last line is a comment");

        var result = Run(CronCommandScripts.List, limit);

        result.ExitCode.Should().Be(0);
        result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().HaveCount(expectedLines);
    }

    [ShellFact]
    public void List_WhenAnotherUsersCrontabCannotBeRead_Fails()
    {
        Deny("-l");

        Run(CronCommandScripts.List, "100", "deploy").ExitCode.Should().NotBe(0);
    }

    private string CrontabPath(string user) => Path.Combine(root, "spool", user);

    private void SetCrontab(string user, params string[] lines) =>
        File.WriteAllText(CrontabPath(user), string.Join('\n', lines) + "\n");

    private string[] ReadCrontab(string user) => File.ReadAllLines(CrontabPath(user));

    private string[] ReadTarget(string target) => target == "user" ? ReadCrontab("deploy") : File.ReadAllLines(SystemPath);

    private void Deny(string operation) => File.WriteAllText(Path.Combine(root, "deny-" + operation), string.Empty);

    private (int ExitCode, string Output) Run(string script, params string[] arguments)
    {
        script.Should().NotContain("\r");
        var redirected = script
            .Replace("/etc/cron", "$root/etc/cron", StringComparison.Ordinal)
            .Replace("/var/backups", "$root/var/backups", StringComparison.Ordinal);
        var start = new ProcessStartInfo(PosixShell.Path!, "-s")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        start.Environment["KELPIE_TEST_ROOT"] = root.Replace('\\', '/');
        start.Environment["PATH"] = Path.GetDirectoryName(PosixShell.Path) + Path.PathSeparator + start.Environment["PATH"];

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        process.StandardInput.Write("set -- " + string.Join(' ', arguments.Select(argument => $"'{argument}'")) + "\n");
        process.StandardInput.Write(Prologue + redirected);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(30000).Should().BeTrue();
        error.GetAwaiter().GetResult().Should().NotContain("syntax error");
        return (process.ExitCode, output);
    }

    private static class PosixShell
    {
        internal static readonly string? Path = (OperatingSystem.IsWindows()
            ? new[] { @"C:\Program Files\Git\usr\bin\sh.exe" }
            : ["/bin/sh"]).FirstOrDefault(File.Exists);

        internal static string? SkipReason => Path is null ? "A POSIX shell is not available." : null;
    }

    private sealed class ShellFactAttribute : FactAttribute
    {
        public ShellFactAttribute() => Skip = PosixShell.SkipReason;
    }

    private sealed class ShellTheoryAttribute : TheoryAttribute
    {
        public ShellTheoryAttribute() => Skip = PosixShell.SkipReason;
    }
}
