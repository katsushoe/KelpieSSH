using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using KelpieSSH.Application.Ssh;

namespace KelpieSSH.Application.Tests.Ssh;

public sealed class MaintenanceCommandProviderTests
{
    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void Supports_WithoutMaintenanceTargets_ShouldReturnFalse()
    {
        new MaintenanceCommandProvider().Supports(CreateProfile(new SshConnectionMaintenanceOptions())).Should().BeFalse();
    }

    [Fact]
    public void GetCommands_ShouldCreateACheckAndAConfirmedRunPerDeclaredScript()
    {
        var commands = CreateCatalog();

        commands.Should().ContainKey("maintenance_script_check__wonderdungeon-prod");
        commands["maintenance_script_check__wonderdungeon-prod"].RiskLevel.Should().Be(SshCommandRiskLevel.ReadOnly);
        commands["maintenance_script_run__wonderdungeon-prod"].RiskLevel.Should().Be(SshCommandRiskLevel.ConfirmRequired);
        commands["maintenance_script_run__wonderdungeon-prod"].DefaultTimeout.Should().Be(TimeSpan.FromSeconds(660));
        commands[MaintenanceCommandProvider.RpmInstallCommand].RiskLevel.Should().Be(SshCommandRiskLevel.ConfirmRequired);
    }

    [Fact]
    public void DefaultCatalog_ShouldAcceptTheDeclaredCommandsForTheProfile()
    {
        var catalog = AllowedCommandCatalog.CreateForProfile(
            CreateProfile(CreateMaintenance()),
            CommandProcessingProviderCatalog.CreateDefault());

        catalog.List().Select(command => command.Name).Should().Contain(
        [
            "maintenance_script_check__wonderdungeon-prod",
            "maintenance_script_run__wonderdungeon-prod",
            "maintenance_db_count__wonderdungeon",
            "maintenance_db_integrity__wonderdungeon",
            "maintenance_config_check__php85",
            MaintenanceCommandProvider.RpmInspectCommand,
            MaintenanceCommandProvider.RpmInstallCommand,
        ]);
    }

    [Fact]
    public void ScriptRun_ShouldFixTheDirectoryAndAcceptOnlyDeclaredFilesAndActions()
    {
        var command = CreateCatalog()["maintenance_script_run__wonderdungeon-prod"];

        var text = command.BuildCommandText(Arguments("update-prod-ee17df7.sh", "update", Sha));

        text.Should().StartWith("sudo -n sh -c ");
        text.Should().Contain("'/tmp/wonderdungeon-upload' 'update-prod-ee17df7.sh' 'update' '" + Sha + "' 'wonderdungeon-prod' 600");
        ((Action)(() => command.BuildCommandText(Arguments("../evil.sh", "update", Sha)))).Should().Throw<InvalidOperationException>();
        ((Action)(() => command.BuildCommandText(Arguments("update-prod-EE17DF7.sh", "update", Sha)))).Should().Throw<InvalidOperationException>();
        ((Action)(() => command.BuildCommandText(Arguments("update-prod-ee17df7.sh", "purge", Sha)))).Should().Throw<InvalidOperationException>();
        ((Action)(() => command.BuildCommandText(Arguments("update-prod-ee17df7.sh", "update", "abc")))).Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("update\" x.sh")]
    [InlineData("update$HOME.sh")]
    [InlineData("update'x.sh")]
    [InlineData("update x.sh")]
    [InlineData("-rf/x.sh")]
    public void ScriptRun_WithALoosePattern_ShouldStillRejectUnsafeFileNames(string file)
    {
        var options = CreateMaintenance();
        options.Scripts["wonderdungeon-prod"].FilePattern = "^.*$";
        var command = new MaintenanceCommandProvider().GetCommands(CreateProfile(options))
            .Single(candidate => candidate.Name == "maintenance_script_run__wonderdungeon-prod");

        ((Action)(() => command.BuildCommandText(Arguments(file, "update", Sha)))).Should().Throw<InvalidOperationException>();
        ((Action)(() => command.BuildCommandText(Arguments("update.sh", "update", Sha)))).Should().NotThrow();
    }

    [Fact]
    public void DatabaseCount_ShouldRunAsTheDeclaredUserAndAcceptOnlyDeclaredTables()
    {
        var command = CreateCatalog()["maintenance_db_count__wonderdungeon"];

        var text = command.BuildCommandText(new Dictionary<string, string> { ["table"] = "players" });

        text.Should().StartWith("sudo -n -u 'wonderdungeon' sh -c ");
        text.Should().Contain("'/var/lib/wonderdungeon/online.db' 'players' 'wonderdungeon'");
        ((Action)(() => command.BuildCommandText(new Dictionary<string, string> { ["table"] = "sqlite_master" })))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void DatabaseIntegrityCheck_ShouldOpenTheDeclaredDatabaseReadOnlyAsTheDeclaredUser()
    {
        var command = CreateCatalog()["maintenance_db_integrity__wonderdungeon"];

        command.RiskLevel.Should().Be(SshCommandRiskLevel.ReadOnly);
        command.BuildCommandText().Should().StartWith("sudo -n -u 'wonderdungeon' sh -c ")
            .And.Contain("'/var/lib/wonderdungeon/online.db' 'wonderdungeon'");
        DecodeScript(command).Should().Contain("sqlite3 -readonly");
    }

    [Fact]
    public void ConfigCheck_ShouldOnlyLetTheCallerChooseTheVersion()
    {
        var command = CreateCatalog()["maintenance_config_check__php85"];

        command.RiskLevel.Should().Be(SshCommandRiskLevel.ReadOnly);
        command.BuildCommandText(new Dictionary<string, string> { ["version"] = "8.5.14" })
            .Should().Contain("'/opt/akatsukisoft/php85/''8.5.14''/sbin/php-fpm' '/etc/php-fpm.conf' '/etc/opt/akatsukisoft/php85/php.ini' 'php85'");
        ((Action)(() => command.BuildCommandText())).Should().Throw<InvalidOperationException>();
        foreach (var version in new[] { "..", "../8", "8.5/x", "8.5.14;id", "" })
        {
            ((Action)(() => command.BuildCommandText(new Dictionary<string, string> { ["version"] = version })))
                .Should().Throw<InvalidOperationException>(version);
        }
    }

    [Fact]
    public void ConfigCheck_WithoutAVersionPlaceholder_ShouldTakeNoArguments()
    {
        var options = CreateMaintenance();
        options.ConfigChecks!["php85"].Executable = "/usr/sbin/php-fpm";
        options.ConfigChecks["php85"].IniFile = string.Empty;
        options.Validate();
        var command = new MaintenanceCommandProvider().GetCommands(CreateProfile(options))
            .Single(candidate => candidate.Name == "maintenance_config_check__php85");

        command.BuildCommandText().Should().Contain("'/usr/sbin/php-fpm' '/etc/php-fpm.conf' '' 'php85'");
    }

    [Fact]
    public void AuthorizationSnapshot_WithoutConfigChecks_ShouldKeepTheFormatOfEarlierVersions()
    {
        var options = CreateMaintenance();
        options.ConfigChecks = null;

        SshProfileAuthorizationSnapshot.FromProfile(CreateProfile(options)).MaintenancePolicy.Should().NotContain("ConfigChecks");
    }

    [Theory]
    [InlineData("/home/alma/rpm-staging/akatsuki-php85-runtime-8.5.14-1.el10.x86_64.rpm", true)]
    [InlineData("/home/alma/rpm-staging/php85-build-20261218/out/akatsuki-php85-runtime-8.5.14-1.el10.x86_64.rpm", true)]
    [InlineData("/home/alma/rpm-staging/../.ssh/x.rpm", false)]
    [InlineData("/home/alma/rpm-stagingx/a.rpm", false)]
    [InlineData("/etc/a.rpm", false)]
    [InlineData("/home/alma/rpm-staging/a.tar", false)]
    public void RpmInspect_ShouldAcceptOnlyRpmFilesUnderStagingRoots(string path, bool allowed)
    {
        var command = CreateCatalog()[MaintenanceCommandProvider.RpmInspectCommand];

        var build = () => command.BuildCommandText(new Dictionary<string, string> { ["rpmPath"] = path, ["sha256"] = Sha });

        if (allowed)
        {
            build.Should().NotThrow();
        }
        else
        {
            build.Should().Throw<InvalidOperationException>();
        }
    }

    [Fact]
    public void RpmCommands_ShouldNotBeOfferedForNonRpmProfiles()
    {
        var profile = CreateProfile(CreateMaintenance(), packageManager: "apt");

        new MaintenanceCommandProvider().GetCommands(profile).Select(command => command.Name)
            .Should().NotContain(MaintenanceCommandProvider.RpmInspectCommand);
    }

    [Fact]
    public void RpmInstall_ShouldRequireTheInstallPackagePolicy()
    {
        var command = CreateCatalog()[MaintenanceCommandProvider.RpmInstallCommand];
        var safe = CreateProfile(CreateMaintenance(), mode: KelpiePolicyMode.Safe);
        var maintenance = CreateProfile(CreateMaintenance(), mode: KelpiePolicyMode.Maintenance);

        ((Action)(() => KelpiePolicyEvaluator.Default.EnsureAllowed(safe, command, command.CommandTemplate, KelpieExecutionChannel.Mcp)))
            .Should().Throw<KelpiePolicyError>();
        ((Action)(() => KelpiePolicyEvaluator.Default.EnsureAllowed(maintenance, command, command.CommandTemplate, KelpieExecutionChannel.Mcp)))
            .Should().NotThrow();
    }

    [Theory]
    [InlineData("maintenance_script_run__x", true)]
    [InlineData("maintenance_db_count__x", true)]
    [InlineData("rpm_local_install", true)]
    [InlineData("pkg_install", false)]
    public void IsMaintenanceCommand_ShouldMatchTheProviderPrefixes(string name, bool expected)
    {
        MaintenanceCommandProvider.IsMaintenanceCommand(name).Should().Be(expected);
    }

    [Fact]
    public void Validate_ShouldRejectUnsafeDeclarations()
    {
        Invalid(options => options.Scripts["x"].FilePattern = "update-.*\\.sh");
        Invalid(options => options.Scripts["x"].FilePattern = "^sub/update\\.sh$");
        Invalid(options => options.Scripts["x"].Directory = "/tmp/../etc");
        Invalid(options => options.Scripts["x"].Directory = "tmp/upload");
        Invalid(options => options.Scripts["x"].Actions = []);
        Invalid(options => options.Scripts["x"].TimeoutSeconds = 7200);
        Invalid(options => options.Databases["db"].RunAs = "root");
        Invalid(options => options.Databases["db"].Tables = ["players; drop"]);
        Invalid(options => options.LocalPackages.StagingRoots = ["/home/alma/'x"]);
        Invalid(options => options.ConfigChecks!["php"].Engine = "nginx");
        Invalid(options => options.ConfigChecks!["php"].Executable = "/opt/php/{version}/bin/sh");
        Invalid(options => options.ConfigChecks!["php"].Executable = "/opt/{version}/{version}/php-fpm");
        Invalid(options => options.ConfigChecks!["php"].Executable = "/opt/php{version}/php-fpm");
        Invalid(options => options.ConfigChecks!["php"].Executable = "/opt/../php-fpm");
        Invalid(options => options.ConfigChecks!["php"].ConfigFile = "");
        Invalid(options => options.ConfigChecks!["php"].IniFile = "php.ini");

        static void Invalid(Action<SshConnectionMaintenanceOptions> change)
        {
            var options = new SshConnectionMaintenanceOptions
            {
                Scripts = { ["x"] = new MaintenanceScriptOptions { Directory = "/tmp/upload", FilePattern = "^a\\.sh$", Actions = ["check"] } },
                Databases = { ["db"] = new MaintenanceDatabaseOptions { Path = "/var/lib/app/app.db", RunAs = "app" } },
                ConfigChecks = new() { ["php"] = new MaintenanceConfigCheckOptions { Executable = "/opt/php/{version}/sbin/php-fpm", ConfigFile = "/etc/php-fpm.conf" } },
            };
            change(options);
            ((Action)options.Validate).Should().Throw<InvalidOperationException>();
        }
    }

    [Fact]
    public void AuthorizationSnapshot_ShouldTreatAddedOrChangedTargetsAsExpansionAndRemovalAsReduction()
    {
        var none = SshProfileAuthorizationSnapshot.FromProfile(CreateProfile(new SshConnectionMaintenanceOptions()));
        var declared = SshProfileAuthorizationSnapshot.FromProfile(CreateProfile(CreateMaintenance()));
        var changedOptions = CreateMaintenance();
        changedOptions.Scripts["wonderdungeon-prod"].Actions.Add("purge");
        var changed = SshProfileAuthorizationSnapshot.FromProfile(CreateProfile(changedOptions));

        SshProfileAuthorizationEvaluator.Compare(none, declared).Kind.Should().Be(SshProfileAuthorizationChangeKind.PrivilegeExpansion);
        SshProfileAuthorizationEvaluator.Compare(declared, changed).Kind.Should().Be(SshProfileAuthorizationChangeKind.PrivilegeExpansion);
        SshProfileAuthorizationEvaluator.Compare(declared, none).Kind.Should().Be(SshProfileAuthorizationChangeKind.PrivilegeReduction);
        SshProfileAuthorizationEvaluator.Compare(declared, declared).Kind.Should().Be(SshProfileAuthorizationChangeKind.None);
    }

    [Fact]
    public void ProfileOptions_ShouldReadTheMaintenanceSectionFromJson()
    {
        const string json = """
        {
          "Name": "vps01-ops",
          "Host": { "Address": "example.invalid" },
          "Auth": { "UserName": "kelpieops", "Method": "privateKey", "PrivateKeyFile": "key" },
          "Platform": { "OsFamily": "alma" },
          "Mode": "Expert",
          "Terminal": { "Enabled": false },
          "Maintenance": {
            "Scripts": {
              "wonderdungeon-prod": {
                "Directory": "/tmp/wonderdungeon-upload",
                "FilePattern": "^update-prod-[0-9a-f]{7}\\.sh$",
                "Actions": [ "update", "rollback", "check", "status" ]
              }
            },
            "Databases": { "wonderdungeon": { "Path": "/var/lib/wonderdungeon/online.db", "RunAs": "wonderdungeon" } },
            "LocalPackages": { "StagingRoots": [ "/home/alma/rpm-staging" ] }
          }
        }
        """;
        var options = System.Text.Json.JsonSerializer.Deserialize<SshConnectionProfileOptions>(
            json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var profile = options.ToProfile(Path.GetFullPath("config"));

        profile.TerminalEnabled.Should().BeFalse();
        profile.Maintenance.GetScript("wonderdungeon-prod").Actions.Should().Equal("update", "rollback", "check", "status");
        profile.Maintenance.GetDatabase("wonderdungeon").RunAs.Should().Be("wonderdungeon");
        profile.Maintenance.LocalPackages.StagingRoots.Should().Equal("/home/alma/rpm-staging");
    }

    [Fact]
    public async Task ManagedOperation_ShouldKeepTheDeclarationsAndThePinnedHostKeyOnTheWayToTheRunner()
    {
        // The MCP tools pass the profile through SshRemoteOperation; the declarations must survive that conversion.
        var runner = new RecordingRunner();
        var service = new SshCommandService(CommandProcessingProviderCatalog.CreateDefault(), runner);
        var profile = CreateProfile(CreateMaintenance());
        var operation = SshRemoteOperation.FromProfile(
            new SshConnectionProfile
            {
                Name = profile.Name,
                Host = profile.Host,
                UserName = profile.UserName,
                PrivateKeyPath = profile.PrivateKeyPath,
                HostKeyFingerprintSha256 = "SHA256:pinned-for-test",
                OsFamily = profile.OsFamily,
                PackageManager = profile.PackageManager,
                Mode = profile.Mode,
                Maintenance = profile.Maintenance,
            },
            "managed",
            "maintenance_script_check__wonderdungeon-prod",
            Arguments("update-prod-ee17df7.sh", "update", Sha));

        var result = await service.ExecuteAsync(operation, KelpieExecutionChannel.Mcp);

        result.CommandName.Should().Be("maintenance_script_check__wonderdungeon-prod");
        runner.Requests.Should().ContainSingle();
        runner.Requests[0].Profile.HostKeyFingerprintSha256.Should().Be("SHA256:pinned-for-test");
        operation.ToConnectionProfile().Maintenance.GetScript("wonderdungeon-prod").Directory.Should().Be("/tmp/wonderdungeon-upload");
    }

    [Fact]
    public void RemoteTarget_ShouldNotReadMaintenanceDeclarationsFromCallerJson()
    {
        var target = System.Text.Json.JsonSerializer.Deserialize<SshRemoteTarget>(
            """{"os_family":"rhel","maintenance":{"Scripts":{"x":{"Directory":"/tmp","FilePattern":"^a$","Actions":["run"]}}}}""");

        target!.Maintenance.Should().BeNull();
    }

    [Theory]
    [InlineData("maintenance_script_check__wonderdungeon-prod")]
    [InlineData("maintenance_script_run__wonderdungeon-prod")]
    [InlineData(MaintenanceCommandProvider.RpmInspectCommand)]
    [InlineData(MaintenanceCommandProvider.RpmInstallCommand)]
    public void PrivilegedCopies_ShouldNotFollowSymbolicLinksAndShouldBeBounded(string commandName)
    {
        var script = DecodeScript(CreateCatalog()[commandName]);

        script.Should().Contain("cp -P --");
        script.Should().Contain("ulimit -f");
        script.Should().MatchRegex(@"\[ -L ""\$(2|pkg)"" \] \|\| \[ ! -f ""\$(2|pkg)"" \]");
        script.Should().NotContain("cp -- \"$path\"");
        script.Should().NotContain("cp -- \"$src\"");
    }

    [Fact]
    public void RpmInstall_ShouldRefuseToInstallWhenAnyBackupStepFails()
    {
        var script = DecodeScript(CreateCatalog()[MaintenanceCommandProvider.RpmInstallCommand]);

        script.Should().Contain("mkdir -p \"$backup_dir\" || backup_failed");
        script.Should().Contain("cp -- \"$pkg\" \"$backup_dir/new-$nevra.rpm\" || backup_failed");
        script.IndexOf("backup_failed()", StringComparison.Ordinal).Should()
            .BeLessThan(script.IndexOf("exec rpm -U", StringComparison.Ordinal));
    }

    [Fact]
    public void RemoteScripts_ShouldBeValidPosixShell()
    {
        var shell = FindShell();
        if (shell is null)
        {
            return;
        }

        foreach (var command in CreateCatalog().Values)
        {
            var match = Regex.Match(command.CommandTemplate, "printf %s '([A-Za-z0-9+/=]+)'");
            match.Success.Should().BeTrue(command.Name);
            var script = Encoding.UTF8.GetString(Convert.FromBase64String(match.Groups[1].Value));
            var start = new ProcessStartInfo(shell, "-n")
            {
                RedirectStandardInput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using var process = Process.Start(start)!;
            script.Should().NotContain("\r", command.Name);
            process.StandardInput.Write(script);
            process.StandardInput.Close();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit(10000);
            process.ExitCode.Should().Be(0, $"{command.Name}: {error}");
        }
    }

    private static string DecodeScript(AllowedCommandDefinition command)
    {
        var match = Regex.Match(command.CommandTemplate, "printf %s '([A-Za-z0-9+/=]+)'");
        match.Success.Should().BeTrue(command.Name);
        return Encoding.UTF8.GetString(Convert.FromBase64String(match.Groups[1].Value));
    }

    private static string? FindShell()
    {
        string[] candidates = OperatingSystem.IsWindows()
            ? [@"C:\Program Files\Git\usr\bin\sh.exe", @"C:\Program Files\Git\bin\sh.exe"]
            : ["/bin/sh"];
        return candidates.FirstOrDefault(File.Exists);
    }

    private static Dictionary<string, string> Arguments(string file, string action, string sha)
    {
        return new Dictionary<string, string> { ["file"] = file, ["action"] = action, ["sha256"] = sha };
    }

    private static Dictionary<string, AllowedCommandDefinition> CreateCatalog()
    {
        return new MaintenanceCommandProvider()
            .GetCommands(CreateProfile(CreateMaintenance()))
            .ToDictionary(command => command.Name, StringComparer.OrdinalIgnoreCase);
    }

    private static SshConnectionMaintenanceOptions CreateMaintenance()
    {
        var options = new SshConnectionMaintenanceOptions
        {
            Scripts =
            {
                ["wonderdungeon-prod"] = new MaintenanceScriptOptions
                {
                    Directory = "/tmp/wonderdungeon-upload",
                    FilePattern = "^update-prod-[0-9a-f]{7}\\.sh$",
                    Actions = ["update", "rollback", "check", "status"],
                },
            },
            Databases =
            {
                ["wonderdungeon"] = new MaintenanceDatabaseOptions
                {
                    Path = "/var/lib/wonderdungeon/online.db",
                    RunAs = "wonderdungeon",
                    Tables = ["players", "sessions"],
                },
            },
            ConfigChecks = new()
            {
                ["php85"] = new MaintenanceConfigCheckOptions
                {
                    Executable = "/opt/akatsukisoft/php85/{version}/sbin/php-fpm",
                    ConfigFile = "/etc/php-fpm.conf",
                    IniFile = "/etc/opt/akatsukisoft/php85/php.ini",
                },
            },
            LocalPackages = new MaintenanceLocalPackageOptions { StagingRoots = ["/home/alma/rpm-staging"] },
        };
        options.Validate();
        return options;
    }

    private sealed class RecordingRunner : ISshCommandRunner
    {
        public List<SshCommandRequest> Requests { get; } = [];

        public Task<SshCommandResult> ExecuteAsync(SshCommandRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new SshCommandResult(request.CommandName, request.CommandText, 0, "exists=true\n", string.Empty, now, now, false));
        }
    }

    private static SshConnectionProfile CreateProfile(
        SshConnectionMaintenanceOptions maintenance,
        string packageManager = "dnf",
        KelpiePolicyMode mode = KelpiePolicyMode.Expert)
    {
        return new SshConnectionProfile
        {
            Name = "vps01-ops",
            Host = "example.invalid",
            UserName = "kelpieops",
            PrivateKeyPath = "key",
            OsFamily = "rhel",
            PackageManager = packageManager,
            Mode = mode,
            TerminalEnabled = false,
            Maintenance = maintenance,
        };
    }
}
