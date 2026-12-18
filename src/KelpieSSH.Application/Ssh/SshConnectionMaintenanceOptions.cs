using System.Text.RegularExpressions;

namespace KelpieSSH.Application.Ssh;

/// <summary>
/// Represents profile-declared privileged maintenance targets: uploaded scripts, read-only databases and local packages.
/// </summary>
/// <remarks>
/// Every target is fixed by the trusted profile. MCP callers only choose among the declared names, so the
/// dedicated operations cannot be pointed at other paths, users or actions. Any change to this section is treated
/// as a privilege expansion by <see cref="SshProfileAuthorizationEvaluator"/> unless the section is removed.
/// </remarks>
public sealed class SshConnectionMaintenanceOptions
{
    internal const string NamePattern = "^[a-z][a-z0-9_-]{0,63}$";
    internal const string ActionPattern = "^[a-z][a-z0-9-]{0,31}$";
    internal const string UnixUserPattern = "^[a-z_][a-z0-9_-]{0,31}$";
    internal const string IdentifierPattern = "^[A-Za-z_][A-Za-z0-9_]{0,63}$";
    internal const string AbsolutePathPattern = "^/[A-Za-z0-9_-][A-Za-z0-9_.-]*(/[A-Za-z0-9_-][A-Za-z0-9_.-]*){0,11}$";
    internal const int MaxScriptTimeoutSeconds = 3600;

    /// <summary>Placeholder for the installed version, allowed once as a whole segment of a config check executable path.</summary>
    internal const string VersionPlaceholder = "{version}";

    /// <summary>Gets or sets uploaded scripts that may be run as root, keyed by script name.</summary>
    public Dictionary<string, MaintenanceScriptOptions> Scripts { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets databases that may be counted read-only, keyed by database name.</summary>
    public Dictionary<string, MaintenanceDatabaseOptions> Databases { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets service configuration checks that run an installed binary as root, keyed by check name.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, MaintenanceConfigCheckOptions>? ConfigChecks { get; set; }

    /// <summary>Gets or sets local package installation settings.</summary>
    public MaintenanceLocalPackageOptions LocalPackages { get; set; } = new();

    /// <summary>Gets a value indicating whether no maintenance target is declared.</summary>
    public bool IsEmpty => (Scripts?.Count ?? 0) == 0
        && (Databases?.Count ?? 0) == 0
        && (ConfigChecks?.Count ?? 0) == 0
        && (LocalPackages?.StagingRoots?.Count ?? 0) == 0;

    /// <summary>
    /// Throws when a declared target is invalid.
    /// </summary>
    public void Validate()
    {
        foreach (var (name, script) in Scripts ?? [])
        {
            Require(name, NamePattern, "Maintenance script name");
            ArgumentNullException.ThrowIfNull(script, $"Maintenance script {name}");
            RequirePath(script.Directory, $"Maintenance script {name} Directory");
            if (string.IsNullOrWhiteSpace(script.FilePattern)
                || !script.FilePattern.StartsWith('^')
                || !script.FilePattern.EndsWith('$')
                || script.FilePattern.Contains('/', StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Maintenance script {name} FilePattern must be an anchored file name pattern (^...$) without '/'.");
            }

            try
            {
                _ = new Regex(script.FilePattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
            }
            catch (ArgumentException ex)
            {
                throw new InvalidOperationException($"Maintenance script {name} FilePattern is invalid: {ex.Message}");
            }

            if (script.Actions is null || script.Actions.Count == 0)
            {
                throw new InvalidOperationException($"Maintenance script {name} needs at least one action.");
            }

            foreach (var action in script.Actions)
            {
                Require(action, ActionPattern, $"Maintenance script {name} action");
            }

            if (script.TimeoutSeconds is < 1 or > MaxScriptTimeoutSeconds)
            {
                throw new InvalidOperationException($"Maintenance script {name} TimeoutSeconds must be 1 to {MaxScriptTimeoutSeconds}.");
            }
        }

        foreach (var (name, database) in Databases ?? [])
        {
            Require(name, NamePattern, "Maintenance database name");
            ArgumentNullException.ThrowIfNull(database, $"Maintenance database {name}");
            if (!string.Equals(database.Engine, "sqlite", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Maintenance database {name} Engine must be sqlite.");
            }

            RequirePath(database.Path, $"Maintenance database {name} Path");
            Require(database.RunAs, UnixUserPattern, $"Maintenance database {name} RunAs");
            if (string.Equals(database.RunAs, "root", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Maintenance database {name} RunAs must not be root.");
            }

            foreach (var table in database.Tables ?? [])
            {
                Require(table, IdentifierPattern, $"Maintenance database {name} table");
            }
        }

        foreach (var (name, check) in ConfigChecks ?? [])
        {
            Require(name, NamePattern, "Maintenance config check name");
            ArgumentNullException.ThrowIfNull(check, $"Maintenance config check {name}");
            if (!string.Equals(check.Engine, "php-fpm", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Maintenance config check {name} Engine must be php-fpm.");
            }

            var segments = (check.Executable ?? string.Empty).Split('/');
            if (segments.Count(segment => segment == VersionPlaceholder) > 1)
            {
                throw new InvalidOperationException($"Maintenance config check {name} Executable may contain {VersionPlaceholder} only once.");
            }

            RequirePath(string.Join('/', segments.Select(segment => segment == VersionPlaceholder ? "0" : segment)), $"Maintenance config check {name} Executable");
            Require(segments[^1], "^php-fpm[0-9.]*$", $"Maintenance config check {name} Executable file name");
            RequirePath(check.ConfigFile, $"Maintenance config check {name} ConfigFile");
            if (!string.IsNullOrEmpty(check.IniFile))
            {
                RequirePath(check.IniFile, $"Maintenance config check {name} IniFile");
            }
        }

        foreach (var root in LocalPackages?.StagingRoots ?? [])
        {
            RequirePath(root, "LocalPackages.StagingRoots entry");
        }
    }

    /// <summary>
    /// Returns the declared script or throws.
    /// </summary>
    /// <param name="name">The script name.</param>
    public MaintenanceScriptOptions GetScript(string name)
    {
        return Scripts is not null && Scripts.TryGetValue(name ?? string.Empty, out var script)
            ? script
            : throw new InvalidOperationException($"Maintenance script is not declared in the profile: {name}");
    }

    /// <summary>
    /// Returns the declared database or throws.
    /// </summary>
    /// <param name="name">The database name.</param>
    public MaintenanceDatabaseOptions GetDatabase(string name)
    {
        return Databases is not null && Databases.TryGetValue(name ?? string.Empty, out var database)
            ? database
            : throw new InvalidOperationException($"Maintenance database is not declared in the profile: {name}");
    }

    private static void Require(string? value, string pattern, string label)
    {
        if (string.IsNullOrEmpty(value) || !Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant))
        {
            throw new InvalidOperationException($"{label} is invalid: {value}");
        }
    }

    private static void RequirePath(string? value, string label)
    {
        Require(value, AbsolutePathPattern, label);
        if (value!.Split('/').Any(segment => segment is "." or ".."))
        {
            throw new InvalidOperationException($"{label} must not contain '.' or '..' segments: {value}");
        }
    }
}

/// <summary>
/// Represents an uploaded maintenance script that may be run as root after a SHA-256 check.
/// </summary>
public sealed class MaintenanceScriptOptions
{
    /// <summary>Gets or sets the directory the script is uploaded to.</summary>
    public string Directory { get; set; } = string.Empty;

    /// <summary>Gets or sets the anchored regular expression for allowed file names.</summary>
    public string FilePattern { get; set; } = string.Empty;

    /// <summary>Gets or sets the allowed first argument values.</summary>
    public List<string> Actions { get; set; } = [];

    /// <summary>Gets or sets the run timeout in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 600;
}

/// <summary>
/// Represents a database that may be counted read-only as a dedicated service user.
/// </summary>
public sealed class MaintenanceDatabaseOptions
{
    /// <summary>Gets or sets the database engine. Only sqlite is supported.</summary>
    public string Engine { get; set; } = "sqlite";

    /// <summary>Gets or sets the database file path.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Gets or sets the service user that opens the database.</summary>
    public string RunAs { get; set; } = string.Empty;

    /// <summary>Gets or sets the tables that may be counted. Empty allows any table name.</summary>
    public List<string> Tables { get; set; } = [];
}

/// <summary>
/// Represents a service configuration check that runs an installed, root-owned binary in its test mode.
/// </summary>
public sealed class MaintenanceConfigCheckOptions
{
    /// <summary>Gets or sets the check engine. Only php-fpm is supported.</summary>
    public string Engine { get; set; } = "php-fpm";

    /// <summary>Gets or sets the binary path. One whole segment may be <c>{version}</c>, chosen by the caller.</summary>
    public string Executable { get; set; } = string.Empty;

    /// <summary>Gets or sets the php-fpm configuration file.</summary>
    public string ConfigFile { get; set; } = string.Empty;

    /// <summary>Gets or sets the php.ini file. Empty uses the binary's default.</summary>
    public string IniFile { get; set; } = string.Empty;
}

/// <summary>
/// Represents local package installation settings.
/// </summary>
public sealed class MaintenanceLocalPackageOptions
{
    /// <summary>Gets or sets the directories local package files may be installed from.</summary>
    public List<string> StagingRoots { get; set; } = [];
}
