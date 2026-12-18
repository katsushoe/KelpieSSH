using System.ComponentModel;
using System.Text.RegularExpressions;
using Kelpie.Core;
using KelpieSSH.Application.Ssh;
using ModelContextProtocol.Server;

namespace KelpieMCPServer;

public sealed partial class KelpieTools
{
    private static readonly Regex MaintenanceNameRegex = new(
        "^[a-z][a-z0-9_-]{0,63}$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(200));

    /// <summary>
    /// Checks an uploaded maintenance script declared in the profile and returns its confirmation token.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="script">The script name declared in the profile's Maintenance.Scripts.</param>
    /// <param name="file">The uploaded file name in the declared directory.</param>
    /// <param name="action">The first argument, one of the declared actions.</param>
    /// <param name="sha256">The expected lowercase SHA-256 of the uploaded file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_maintenance_script_check")]
    [Description("Checks an uploaded maintenance script declared in the profile (location, owner, mode, SHA-256) and returns the confirmation token for ssh_maintenance_script_run. Does not run the script.")]
    public static async Task<SshToolResult> CheckSshMaintenanceScriptAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string script,
        string file,
        string action,
        string sha256,
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_maintenance_script_check script={script}, file={file}, action={action}, sha256={sha256}, profile={profileName}");
        if (!MaintenanceNameRegex.IsMatch(script ?? string.Empty))
        {
            return CreateRejectedSshToolResult(profileName, "maintenance_script_check", $"Maintenance script name is invalid: {script}");
        }

        return await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.ScriptCheckPrefix + script,
            CreateScriptArguments(file, action, sha256),
            profileName,
            cancellationToken);
    }

    /// <summary>
    /// Runs an uploaded maintenance script as root after explicit confirmation and a SHA-256 check of a root-owned copy.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="script">The script name declared in the profile's Maintenance.Scripts.</param>
    /// <param name="file">The uploaded file name in the declared directory.</param>
    /// <param name="action">The first argument, one of the declared actions.</param>
    /// <param name="sha256">The expected lowercase SHA-256 of the uploaded file.</param>
    /// <param name="confirmation">The token returned by ssh_maintenance_script_check: maintenance_script_run:&lt;script&gt;:&lt;file&gt;:&lt;action&gt;:&lt;sha256&gt;.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_maintenance_script_run")]
    [Description("Runs an uploaded maintenance script declared in the profile as root with one declared action, after explicit confirmation. The file is copied to a root-only directory and run only when the copy's SHA-256 matches.")]
    public static async Task<SshToolResult> RunSshMaintenanceScriptAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string script,
        string file,
        string action,
        string sha256,
        string confirmation,
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_maintenance_script_run script={script}, file={file}, action={action}, sha256={sha256}, profile={profileName}");
        if (!MaintenanceNameRegex.IsMatch(script ?? string.Empty))
        {
            return CreateRejectedSshToolResult(profileName, "maintenance_script_run", $"Maintenance script name is invalid: {script}");
        }

        if (!TryGetConfirmationError("maintenance_script_run", $"{script}:{file}:{action}:{sha256}", confirmation, out var confirmationError))
        {
            return CreateRejectedSshToolResult(profileName, "maintenance_script_run", confirmationError);
        }

        var result = await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.ScriptRunPrefix + script,
            CreateScriptArguments(file, action, sha256),
            profileName,
            cancellationToken);
        KpLog.Info($"MCP audit: ssh_maintenance_script_run profile={profileName}, script={script}, file={file}, action={action}, sha256={sha256}, exitCode={result.ExitCode}, error={result.Error}");
        return result;
    }

    /// <summary>
    /// Counts the rows of one table in a declared database, opened read-only as the declared service user.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="database">The database name declared in the profile's Maintenance.Databases.</param>
    /// <param name="table">The table name.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_database_readonly_count")]
    [Description("Counts the rows of one table in a database declared in the profile. The database is opened read-only (sqlite3 -readonly) as the declared service user.")]
    public static async Task<SshToolResult> CountSshDatabaseRowsAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string database,
        string table,
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_database_readonly_count database={database}, table={table}, profile={profileName}");
        if (!MaintenanceNameRegex.IsMatch(database ?? string.Empty))
        {
            return CreateRejectedSshToolResult(profileName, "maintenance_db_count", $"Maintenance database name is invalid: {database}");
        }

        return await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.DatabaseCountPrefix + database,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["table"] = table },
            profileName,
            cancellationToken);
    }

    /// <summary>
    /// Runs the integrity check of a declared database, opened read-only as the declared service user.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="database">The database name declared in the profile's Maintenance.Databases.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_database_readonly_integrity_check")]
    [Description("Runs PRAGMA integrity_check on a database declared in the profile. The database is opened read-only (sqlite3 -readonly) as the declared service user. Reports integrity=ok, or integrity=failed with up to 20 problems and exit code 3. May take minutes on a large database.")]
    public static async Task<SshToolResult> CheckSshDatabaseIntegrityAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string database,
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_database_readonly_integrity_check database={database}, profile={profileName}");
        if (!MaintenanceNameRegex.IsMatch(database ?? string.Empty))
        {
            return CreateRejectedSshToolResult(profileName, "maintenance_db_integrity", $"Maintenance database name is invalid: {database}");
        }

        return await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.DatabaseIntegrityPrefix + database,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            profileName,
            cancellationToken);
    }

    /// <summary>
    /// Tests the php-fpm configuration with an installed binary declared in the profile, without restarting anything.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="check">The check name declared in the profile's Maintenance.ConfigChecks.</param>
    /// <param name="version">The installed version that replaces {version} in the declared executable path. Omit it when the path has no placeholder.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_php_fpm_config_test")]
    [Description("Runs php-fpm -t as root with the binary, configuration file and php.ini declared in the profile, to test an installed version before restarting the service. Refuses paths that accounts other than root can change. Does not restart or reload the service.")]
    public static async Task<SshToolResult> TestSshPhpFpmConfigAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string check,
        string version = "",
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_php_fpm_config_test check={check}, version={version}, profile={profileName}");
        if (!MaintenanceNameRegex.IsMatch(check ?? string.Empty))
        {
            return CreateRejectedSshToolResult(profileName, "maintenance_config_check", $"Maintenance config check name is invalid: {check}");
        }

        var arguments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(version))
        {
            arguments["version"] = version;
        }

        return await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.ConfigCheckPrefix + check,
            arguments,
            profileName,
            cancellationToken);
    }

    /// <summary>
    /// Inspects a local RPM file under a declared staging root and returns its confirmation token.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="rpmPath">The RPM path under Maintenance.LocalPackages.StagingRoots.</param>
    /// <param name="sha256">The expected lowercase SHA-256 of the RPM file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_rpm_local_inspect")]
    [Description("Inspects a local RPM under a declared staging root: SHA-256, name and version, installed version and direction, files, config files, requirements, scriptlets, rpm -V of the installed package and rpm -U --test. Returns the confirmation token for ssh_rpm_local_install. Changes nothing.")]
    public static async Task<SshToolResult> InspectSshLocalRpmAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string rpmPath,
        string sha256,
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_rpm_local_inspect rpmPath={rpmPath}, sha256={sha256}, profile={profileName}");
        return await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.RpmInspectCommand,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["rpmPath"] = rpmPath,
                ["sha256"] = sha256,
            },
            profileName,
            cancellationToken);
    }

    /// <summary>
    /// Installs a local RPM after explicit confirmation, backing up the installed package's files first.
    /// </summary>
    /// <param name="sshCommandService">The SSH command service.</param>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="rpmPath">The RPM path under Maintenance.LocalPackages.StagingRoots.</param>
    /// <param name="sha256">The expected lowercase SHA-256 of the RPM file.</param>
    /// <param name="direction">The direction reported by ssh_rpm_local_inspect: install, upgrade or downgrade.</param>
    /// <param name="confirmation">The token returned by ssh_rpm_local_inspect: rpm_local_install:&lt;sha256&gt;:&lt;direction&gt;.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The SSH command result.</returns>
    [McpServerTool(Name = "ssh_rpm_local_install")]
    [Description("Installs a local RPM after explicit confirmation: re-checks the SHA-256 of a root-owned copy and the direction, backs up the installed package's files and the new RPM under /var/backups/kelpie/rpm, runs rpm -U (with --oldpackage for a downgrade) and rpm -V.")]
    public static async Task<SshToolResult> InstallSshLocalRpmAsync(
        SshCommandService sshCommandService,
        ISshConnectionProfileCatalog profileCatalog,
        string profileName,
        string rpmPath,
        string sha256,
        string direction,
        string confirmation,
        CancellationToken cancellationToken = default)
    {
        KpLog.Info($"MCP SSH tool called: ssh_rpm_local_install rpmPath={rpmPath}, sha256={sha256}, direction={direction}, profile={profileName}");
        if (!TryGetConfirmationError("rpm_local_install", $"{sha256}:{direction}", confirmation, out var confirmationError))
        {
            return CreateRejectedSshToolResult(profileName, MaintenanceCommandProvider.RpmInstallCommand, confirmationError);
        }

        var result = await ExecuteSshCommandAsync(
            sshCommandService,
            profileCatalog,
            MaintenanceCommandProvider.RpmInstallCommand,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["rpmPath"] = rpmPath,
                ["sha256"] = sha256,
                ["direction"] = direction,
            },
            profileName,
            cancellationToken);
        KpLog.Info($"MCP audit: ssh_rpm_local_install profile={profileName}, rpmPath={rpmPath}, sha256={sha256}, direction={direction}, exitCode={result.ExitCode}, error={result.Error}");
        return result;
    }

    private static Dictionary<string, string> CreateScriptArguments(string file, string action, string sha256)
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["file"] = file,
            ["action"] = action,
            ["sha256"] = sha256,
        };
    }
}
