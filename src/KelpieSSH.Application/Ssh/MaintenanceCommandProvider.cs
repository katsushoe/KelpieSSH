using System.Text;
using System.Text.RegularExpressions;

namespace KelpieSSH.Application.Ssh;

/// <summary>
/// Provides privileged maintenance commands for targets declared in the profile's <c>Maintenance</c> section:
/// uploaded scripts run as root after a SHA-256 check, read-only database counts and integrity checks, service
/// configuration checks and local RPM installation.
/// </summary>
/// <remarks>
/// Paths, users and allowed values come from the trusted profile and are fixed in the command text; callers only
/// supply values that match the declared patterns. Each privileged command copies its input into a root-only
/// directory and checks the SHA-256 of that copy, so a file changed after the check is never executed.
/// Root-side start and end records are written to the system journal with the tag <c>kelpie-audit</c>.
/// </remarks>
public sealed class MaintenanceCommandProvider : IAllowedCommandProvider
{
    /// <summary>Prefix of the per-script check command names.</summary>
    public const string ScriptCheckPrefix = "maintenance_script_check__";

    /// <summary>Prefix of the per-script run command names.</summary>
    public const string ScriptRunPrefix = "maintenance_script_run__";

    /// <summary>Prefix of the per-database count command names.</summary>
    public const string DatabaseCountPrefix = "maintenance_db_count__";

    /// <summary>Prefix of the per-database integrity check command names.</summary>
    public const string DatabaseIntegrityPrefix = "maintenance_db_integrity__";

    /// <summary>Prefix of the per-service configuration check command names.</summary>
    public const string ConfigCheckPrefix = "maintenance_config_check__";

    /// <summary>Name of the local RPM inspection command.</summary>
    public const string RpmInspectCommand = "rpm_local_inspect";

    /// <summary>Name of the local RPM installation command.</summary>
    public const string RpmInstallCommand = "rpm_local_install";

    private const string Sha256Pattern = "^[0-9a-f]{64}$";
    private const string VersionPattern = "^[0-9]{1,4}(\\.[0-9]{1,4}){0,3}(-[0-9]{1,4})?$";
    private const string DirectionPattern = "^(install|upgrade|downgrade)$";
    private const string PathSegmentPattern = "[A-Za-z0-9_+-][A-Za-z0-9_.+-]*";
    private static readonly TimeSpan RpmInspectTimeout = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan RpmInstallTimeout = TimeSpan.FromSeconds(900);
    private static readonly TimeSpan DatabaseCountTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DatabaseIntegrityTimeout = TimeSpan.FromSeconds(600);
    private static readonly TimeSpan ConfigCheckTimeout = TimeSpan.FromSeconds(90);

    /// <inheritdoc />
    public IReadOnlyCollection<string> OsFamilies { get; } = ["*"];

    /// <inheritdoc />
    public bool Supports(SshConnectionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return !profile.Maintenance.IsEmpty;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<AllowedCommandDefinition> GetCommands(SshConnectionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var maintenance = profile.Maintenance;
        var commands = new List<AllowedCommandDefinition>();

        foreach (var (name, script) in maintenance.Scripts ?? [])
        {
            var fileParameter = new AllowedCommandParameterDefinition("file", MaxLength: 128, Pattern: CreateFileNamePattern(script.FilePattern));
            var actionParameter = new AllowedCommandParameterDefinition("action", MaxLength: 32, Pattern: CreateChoicePattern(script.Actions));
            var shaParameter = new AllowedCommandParameterDefinition("sha256", MaxLength: 64, Pattern: Sha256Pattern);
            var fixedArguments = $"{Quote(script.Directory)} {{file}} {{action}} {{sha256}} {Quote(name)}";
            commands.Add(new(
                ScriptCheckPrefix + name,
                CreateEncodedSudoShellCommand(ScriptCheckScript, fixedArguments),
                TimeSpan.FromSeconds(60),
                [fileParameter, actionParameter, shaParameter]));
            commands.Add(new(
                ScriptRunPrefix + name,
                CreateEncodedSudoShellCommand(ScriptRunScript, $"{fixedArguments} {script.TimeoutSeconds}"),
                TimeSpan.FromSeconds(script.TimeoutSeconds + 60),
                [fileParameter, actionParameter, shaParameter],
                SshCommandRiskLevel.ConfirmRequired));
        }

        foreach (var (name, database) in maintenance.Databases ?? [])
        {
            var tablePattern = database.Tables is { Count: > 0 }
                ? CreateChoicePattern(database.Tables)
                : SshConnectionMaintenanceOptions.IdentifierPattern;
            commands.Add(new(
                DatabaseCountPrefix + name,
                $"sudo -n -u {Quote(database.RunAs)} sh -c \"printf %s '{Encode(DatabaseCountScript)}' | base64 -d | sh -s -- {Quote(database.Path)} {{table}} {Quote(name)}\"",
                DatabaseCountTimeout,
                [new AllowedCommandParameterDefinition("table", MaxLength: 64, Pattern: tablePattern)]));
            commands.Add(new(
                DatabaseIntegrityPrefix + name,
                $"sudo -n -u {Quote(database.RunAs)} sh -c \"printf %s '{Encode(DatabaseIntegrityScript)}' | base64 -d | sh -s -- {Quote(database.Path)} {Quote(name)}\"",
                DatabaseIntegrityTimeout));
        }

        foreach (var (name, check) in maintenance.ConfigChecks ?? [])
        {
            var hasVersion = check.Executable.Contains(SshConnectionMaintenanceOptions.VersionPlaceholder, StringComparison.Ordinal);
            // The caller's version is quoted on its own between the two fixed, quoted halves of the path.
            var executable = string.Join(
                SshConnectionMaintenanceOptions.VersionPlaceholder,
                check.Executable.Split(SshConnectionMaintenanceOptions.VersionPlaceholder).Select(Quote));
            commands.Add(new(
                ConfigCheckPrefix + name,
                CreateEncodedSudoShellCommand(PhpFpmConfigCheckScript, $"{executable} {Quote(check.ConfigFile)} {Quote(check.IniFile ?? string.Empty)} {Quote(name)}"),
                ConfigCheckTimeout,
                hasVersion ? [new AllowedCommandParameterDefinition("version", MaxLength: 32, Pattern: VersionPattern)] : []));
        }

        var roots = maintenance.LocalPackages?.StagingRoots ?? [];
        if (roots.Count > 0 && IsRpmProfile(profile))
        {
            var rpmPathParameter = new AllowedCommandParameterDefinition("rpmPath", MaxLength: 255, Pattern: CreateRpmPathPattern(roots));
            var shaParameter = new AllowedCommandParameterDefinition("sha256", MaxLength: 64, Pattern: Sha256Pattern);
            commands.Add(new(
                RpmInspectCommand,
                CreateEncodedSudoShellCommand(RpmCommonFunctions + RpmInspectScript, "{rpmPath} {sha256}"),
                RpmInspectTimeout,
                [rpmPathParameter, shaParameter]));
            commands.Add(new(
                RpmInstallCommand,
                CreateEncodedSudoShellCommand(RpmCommonFunctions + RpmInstallScript, "{rpmPath} {sha256} {direction}"),
                RpmInstallTimeout,
                [rpmPathParameter, shaParameter, new AllowedCommandParameterDefinition("direction", MaxLength: 16, Pattern: DirectionPattern)],
                SshCommandRiskLevel.ConfirmRequired));
        }

        return commands;
    }

    /// <summary>
    /// Returns whether the command name belongs to this provider and must be called through its dedicated tools.
    /// </summary>
    /// <param name="commandName">The command name.</param>
    public static bool IsMaintenanceCommand(string commandName)
    {
        return commandName.StartsWith("maintenance_", StringComparison.OrdinalIgnoreCase)
            || commandName.StartsWith("rpm_local_", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRpmProfile(SshConnectionProfile profile)
    {
        return profile.PackageManager is not null
            && (profile.PackageManager.Equals("dnf", StringComparison.OrdinalIgnoreCase)
                || profile.PackageManager.Equals("yum", StringComparison.OrdinalIgnoreCase)
                || profile.PackageManager.Equals("zypper", StringComparison.OrdinalIgnoreCase));
    }

    private static string CreateChoicePattern(IEnumerable<string> values)
    {
        return "^(" + string.Join('|', values.Select(Regex.Escape)) + ")$";
    }

    private static string CreateFileNamePattern(string declaredPattern)
    {
        // The declared pattern may be loose, so the name must also be one safe path segment without quotes or spaces.
        return $"^(?={PathSegmentPattern}\\z)(?:{declaredPattern})";
    }

    private static string CreateRpmPathPattern(IEnumerable<string> roots)
    {
        var alternatives = string.Join('|', roots.Select(root => Regex.Escape(root.TrimEnd('/'))));
        return $"^({alternatives})(/{PathSegmentPattern}){{1,8}}\\.rpm$";
    }

    private static string Quote(string value)
    {
        // Profile values are validated against strict patterns without quotes; quoting keeps them single words.
        return "'" + value.Replace("'", string.Empty, StringComparison.Ordinal) + "'";
    }

    private static string Encode(string script)
    {
        // Raw string literals keep the source file's line endings; the remote shell needs LF.
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(script.Replace("\r\n", "\n", StringComparison.Ordinal)));
    }

    private static string CreateEncodedSudoShellCommand(string script, string arguments)
    {
        return $"sudo -n sh -c \"printf %s '{Encode(script)}' | base64 -d | sh -s -- {arguments}\"";
    }

    private const string CopyScriptFunction = """
# Copies without following symbolic links, bounded in size and time, and refuses anything but a regular file.
# The upload directory is writable by another account, so the file may be swapped after the first check.
copy_script() {
    if ! ( ulimit -f 65536; exec timeout 120 cp -P -- "$1" "$2" ) < /dev/null 2>/dev/null \
        || [ -L "$2" ] || [ ! -f "$2" ] || [ "$(stat -c '%s' "$2")" -gt 33554432 ]; then
        rm -f "$2"
        printf 'exists=false\n'
        printf 'error=the file is not a regular file of at most 32 MiB\n'
        return 1
    fi
}

""";

    private const string ScriptCheckScript = CopyScriptFunction + """
dir="$1"
file="$2"
action="$3"
expected="$4"
name="$5"
path="$dir/$file"

printf 'script=%s\n' "$name"
printf 'path=%s\n' "$path"
printf 'action=%s\n' "$action"
case "$file" in
    */*|.|..) printf 'exists=false\n'; exit 2 ;;
esac
if [ -L "$path" ] || [ ! -f "$path" ]; then
    printf 'exists=false\n'
    exit 2
fi

umask 077
mkdir -p /var/lib/kelpie/maintenance
chmod 0700 /var/lib/kelpie /var/lib/kelpie/maintenance 2>/dev/null
work=$(mktemp -d /var/lib/kelpie/maintenance/check.XXXXXX) || exit 1
trap 'rm -rf "$work"' EXIT
copy_script "$path" "$work/script" || exit 2
printf 'exists=true\n'
printf 'owner=%s\n' "$(stat -c '%U:%G' "$path")"
printf 'mode=%s\n' "$(stat -c '%a' "$path")"
printf 'size=%s\n' "$(stat -c '%s' "$work/script")"
printf 'interpreter=%s\n' "$(head -n 1 "$work/script" | sed -n 's/^#!//p' | tr -d '\r' | cut -c1-120)"
actual=$(sha256sum "$work/script" | cut -d ' ' -f 1)
printf 'sha256=%s\n' "$actual"
if [ "$actual" != "$expected" ]; then
    printf 'sha256Matches=false\n'
    exit 3
fi

printf 'sha256Matches=true\n'
printf 'requiresConfirmation=true\n'
printf 'confirmation=maintenance_script_run:%s:%s:%s:%s\n' "$name" "$file" "$action" "$expected"
""";

    private const string ScriptRunScript = CopyScriptFunction + """
dir="$1"
file="$2"
action="$3"
expected="$4"
name="$5"
timeout_seconds="$6"
path="$dir/$file"
actor="${SUDO_USER:-unknown}"

printf 'script=%s\n' "$name"
printf 'path=%s\n' "$path"
printf 'action=%s\n' "$action"
case "$file" in
    */*|.|..) printf 'executed=false\n'; exit 2 ;;
esac
if [ -L "$path" ] || [ ! -f "$path" ]; then
    printf 'exists=false\n'
    printf 'executed=false\n'
    exit 2
fi

umask 077
mkdir -p /var/lib/kelpie/maintenance
chmod 0700 /var/lib/kelpie /var/lib/kelpie/maintenance 2>/dev/null
work=$(mktemp -d /var/lib/kelpie/maintenance/run.XXXXXX) || exit 1
trap 'rm -rf "$work"' EXIT
copy_script "$path" "$work/$file" || { printf 'executed=false\n'; exit 2; }
chmod 0700 "$work/$file"
actual=$(sha256sum "$work/$file" | cut -d ' ' -f 1)
printf 'sha256=%s\n' "$actual"
if [ "$actual" != "$expected" ]; then
    printf 'sha256Matches=false\n'
    printf 'executed=false\n'
    logger -t kelpie-audit "maintenance_script_run refused script=$name file=$file action=$action reason=sha256-mismatch actor=$actor"
    exit 3
fi

printf 'sha256Matches=true\n'
logger -t kelpie-audit "maintenance_script_run start script=$name file=$file action=$action sha256=$expected actor=$actor"
started=$(date +%s)
cd "$dir" || exit 1
# The script gets the usual umask, and no stdin: stdin is the pipe this shell reads its own commands from.
(umask 022; exec timeout -k 30 "$timeout_seconds" "$work/$file" "$action") < /dev/null > "$work/output.log" 2>&1
code=$?
elapsed=$(( $(date +%s) - started ))
logger -t kelpie-audit "maintenance_script_run end script=$name file=$file action=$action exit=$code seconds=$elapsed actor=$actor"
printf 'executed=true\n'
printf 'exitCode=%s\n' "$code"
printf 'timedOut=%s\n' "$([ "$elapsed" -ge "$timeout_seconds" ] && printf true || printf false)"
printf 'elapsedSeconds=%s\n' "$elapsed"
printf 'outputBytes=%s\n' "$(wc -c < "$work/output.log" | tr -d ' ')"
printf -- '--- output (last 60000 bytes) ---\n'
tail -c 60000 "$work/output.log"
exit "$code"
""";

    private const string DatabaseCountScript = """
db="$1"
table="$2"
name="$3"

printf 'database=%s\n' "$name"
printf 'table=%s\n' "$table"
if [ ! -f "$db" ]; then
    printf 'exists=false\n'
    exit 2
fi

if ! command -v sqlite3 >/dev/null 2>&1; then
    printf 'sqlite3Available=false\n'
    exit 2
fi

count=$(sqlite3 -readonly -batch -noheader "$db" "SELECT COUNT(*) FROM \"$table\";" 2>&1 < /dev/null)
code=$?
if [ "$code" -ne 0 ]; then
    printf 'error=%s\n' "$(printf '%s' "$count" | head -n 1 | cut -c1-200)"
    exit "$code"
fi

printf 'count=%s\n' "$count"
""";

    private const string DatabaseIntegrityScript = """
db="$1"
name="$2"

printf 'database=%s\n' "$name"
if [ ! -f "$db" ]; then
    printf 'exists=false\n'
    exit 2
fi

if ! command -v sqlite3 >/dev/null 2>&1; then
    printf 'sqlite3Available=false\n'
    exit 2
fi

result=$(timeout 570 sqlite3 -readonly -batch -noheader "$db" "PRAGMA integrity_check(20);" 2>&1 < /dev/null)
code=$?
if [ "$code" -ne 0 ]; then
    printf 'error=%s\n' "$(printf '%s' "$result" | head -n 1 | cut -c1-200)"
    exit "$code"
fi

if [ "$result" = "ok" ]; then
    printf 'integrity=ok\n'
    exit 0
fi

printf 'integrity=failed\n'
printf -- '--- problems (first 20) ---\n'
printf '%s\n' "$result" | head -n 20 | cut -c1-300
exit 3
""";

    private const string PhpFpmConfigCheckScript = """
executable="$1"
config="$2"
ini="$3"
name="$4"

# The binary runs as root and loads the extensions named in the ini file, so every part of these paths
# must be changeable by root only.
require_root_only() {
    current=$(readlink -f -- "$1")
    if [ -z "$current" ] || [ ! -f "$current" ]; then
        printf 'error=not a regular file: %s\n' "$1"
        exit 2
    fi
    while :; do
        owner=$(stat -c '%u' "$current")
        mode=$(stat -c '%a' "$current")
        if [ "$owner" != "0" ] || [ $(( 0$mode & 022 )) -ne 0 ]; then
            printf 'error=not owned by root or writable by others: %s\n' "$current"
            exit 4
        fi
        [ "$current" = "/" ] && break
        current=$(dirname "$current")
    done
}

printf 'check=%s\n' "$name"
printf 'executable=%s\n' "$executable"
printf 'configFile=%s\n' "$config"
printf 'iniFile=%s\n' "$ini"
require_root_only "$executable"
require_root_only "$config"
[ -z "$ini" ] || require_root_only "$ini"

umask 022
printf 'version=%s\n' "$(timeout 20 "$executable" -n -v < /dev/null 2>&1 | head -n 1 | cut -c1-160)"
if [ -n "$ini" ]; then
    output=$(timeout 60 "$executable" -t "--fpm-config=$config" "--php-ini=$ini" < /dev/null 2>&1)
else
    output=$(timeout 60 "$executable" -t "--fpm-config=$config" < /dev/null 2>&1)
fi
code=$?
printf 'testExitCode=%s\n' "$code"
printf 'configValid=%s\n' "$([ "$code" -eq 0 ] && printf true || printf false)"
printf -- '--- output (last 8000 bytes) ---\n'
printf '%s\n' "$output" | tail -c 8000
exit "$code"
""";

    private const string RpmCommonFunctions = """
src="$1"
expected="$2"
actor="${SUDO_USER:-unknown}"
# rpm messages are matched below, so they must not be localized.
LC_ALL=C
export LC_ALL

prepare_copy() {
    printf 'rpmPath=%s\n' "$src"
    if [ -L "$src" ] || [ ! -f "$src" ]; then
        printf 'exists=false\n'
        exit 2
    fi

    umask 077
    mkdir -p /var/lib/kelpie/rpm-staging
    chmod 0700 /var/lib/kelpie /var/lib/kelpie/rpm-staging 2>/dev/null
    work=$(mktemp -d /var/lib/kelpie/rpm-staging/work.XXXXXX) || exit 1
    trap 'rm -rf "$work"' EXIT
    pkg="$work/package.rpm"
    # Copy without following symbolic links, bounded in size and time; only a regular file is accepted.
    if ! ( ulimit -f 8388608; exec timeout 600 cp -P -- "$src" "$pkg" ) < /dev/null 2>/dev/null \
        || [ -L "$pkg" ] || [ ! -f "$pkg" ] || [ "$(stat -c '%s' "$pkg")" -gt 4294967296 ]; then
        printf 'exists=false\n'
        printf 'error=the file is not a regular file of at most 4 GiB\n'
        exit 2
    fi
    actual=$(sha256sum "$pkg" | cut -d ' ' -f 1)
    printf 'exists=true\n'
    printf 'sha256=%s\n' "$actual"
    if [ "$actual" != "$expected" ]; then
        printf 'sha256Matches=false\n'
        exit 3
    fi

    printf 'sha256Matches=true\n'
    name=$(rpm -qp --qf '%{NAME}' "$pkg" 2>/dev/null) || { printf 'error=not a readable RPM package\n'; exit 2; }
    nevra=$(rpm -qp --qf '%{NAME}-%{VERSION}-%{RELEASE}.%{ARCH}' "$pkg")
    new_evr=$(rpm -qp --qf '%{EPOCHNUM}:%{VERSION}-%{RELEASE}' "$pkg")
    installed_count=$(rpm -q "$name" >/dev/null 2>&1 && rpm -q "$name" | wc -l | tr -d ' ' || printf 0)
    printf 'name=%s\n' "$name"
    printf 'package=%s\n' "$nevra"
    if [ "$installed_count" -gt 1 ]; then
        printf 'error=more than one version of %s is installed\n' "$name"
        exit 4
    fi

    if [ "$installed_count" -eq 0 ]; then
        installed=""
        direction="install"
    else
        installed=$(rpm -q --qf '%{NAME}-%{VERSION}-%{RELEASE}.%{ARCH}' "$name")
        old_evr=$(rpm -q --qf '%{EPOCHNUM}:%{VERSION}-%{RELEASE}' "$name")
        if [ "$old_evr" = "$new_evr" ]; then
            direction="same"
        elif rpm -U --test "$pkg" 2>&1 | grep -q 'which is newer than'; then
            direction="downgrade"
        else
            direction="upgrade"
        fi
    fi

    printf 'installed=%s\n' "$installed"
    printf 'direction=%s\n' "$direction"
    if [ "$direction" = "same" ]; then
        printf 'error=the same version is already installed\n'
        exit 4
    fi

    rpm_options=""
    [ "$direction" = "downgrade" ] && rpm_options="--oldpackage"
}

""";

    private const string RpmInspectScript = """
prepare_copy
printf 'fileCount=%s\n' "$(rpm -qpl "$pkg" 2>/dev/null | wc -l | tr -d ' ')"
printf -- '--- files (first 40) ---\n'
rpm -qpl "$pkg" 2>/dev/null | head -n 40
printf -- '--- config files ---\n'
rpm -qpc "$pkg" 2>/dev/null | head -n 40
printf -- '--- requires (first 60) ---\n'
rpm -qpR "$pkg" 2>/dev/null | head -n 60
printf -- '--- scriptlets (first 8000 bytes) ---\n'
rpm -qp --scripts "$pkg" 2>/dev/null | head -c 8000
printf '\n--- end ---\n'
if [ -n "$installed" ]; then
    rpm -V "$name" > "$work/verify.log" 2>&1
    printf 'installedVerifyExitCode=%s\n' "$?"
    printf 'installedVerifyChanges=%s\n' "$(wc -l < "$work/verify.log" | tr -d ' ')"
fi

rpm -U --test $rpm_options "$pkg" > "$work/test.log" 2>&1
test_code=$?
printf 'testExitCode=%s\n' "$test_code"
printf 'testOutput=%s\n' "$(head -c 400 "$work/test.log" | tr '\n' ' ')"
if [ "$test_code" -ne 0 ]; then
    exit "$test_code"
fi

printf 'requiresConfirmation=true\n'
printf 'confirmation=rpm_local_install:%s:%s\n' "$expected" "$direction"
""";

    private const string RpmInstallScript = """
requested_direction="$3"
prepare_copy
if [ "$direction" != "$requested_direction" ]; then
    printf 'error=direction changed since the inspection (now %s)\n' "$direction"
    exit 4
fi

stamp=$(date -u +%Y%m%dT%H%M%SZ)
backup_dir="/var/backups/kelpie/rpm/$name/$stamp"
backup_failed() {
    printf 'backupCreated=false\n'
    printf 'error=backup failed: %s\n' "$1"
    logger -t kelpie-audit "rpm_local_install refused package=$nevra reason=backup-failed actor=$actor"
    exit 5
}

mkdir -p "$backup_dir" || backup_failed "cannot create $backup_dir"
chmod 0700 /var/backups/kelpie/rpm "/var/backups/kelpie/rpm/$name" "$backup_dir" || backup_failed "cannot restrict $backup_dir"
cp -- "$pkg" "$backup_dir/new-$nevra.rpm" || backup_failed "cannot copy the new package"
if [ -n "$installed" ]; then
    printf '%s\n' "$installed" > "$backup_dir/installed-before.txt" || backup_failed "cannot record the installed version"
    rpm -qi "$name" > "$backup_dir/installed-info.txt" 2>&1 || backup_failed "cannot record the installed package information"
    rpm -q --scripts "$name" > "$backup_dir/installed-scriptlets.txt" 2>&1 || backup_failed "cannot record the installed scriptlets"
    rpm -ql "$name" | while IFS= read -r file; do
        if [ -e "$file" ] || [ -L "$file" ]; then
            printf '%s\n' "$file"
        fi
    done > "$backup_dir/installed-files.list"
    tar --no-recursion --xattrs --acls --selinux -czpf "$backup_dir/installed-files.tar.gz" -T "$backup_dir/installed-files.list" > "$work/tar.log" 2>&1 \
        || tar --no-recursion -czpf "$backup_dir/installed-files.tar.gz" -T "$backup_dir/installed-files.list" > "$work/tar.log" 2>&1
    tar_code=$?
    printf 'backupFiles=%s\n' "$(wc -l < "$backup_dir/installed-files.list" | tr -d ' ')"
    if [ "$tar_code" -ne 0 ]; then
        backup_failed "$(head -n 1 "$work/tar.log" | cut -c1-200)"
    fi
fi

printf 'backupCreated=true\n'
printf 'backupDir=%s\n' "$backup_dir"
logger -t kelpie-audit "rpm_local_install start package=$nevra direction=$direction sha256=$expected installed=${installed:-none} backup=$backup_dir actor=$actor"
(umask 022; exec rpm -U $rpm_options "$pkg") < /dev/null > "$work/install.log" 2>&1
code=$?
printf 'installExitCode=%s\n' "$code"
printf -- '--- rpm output (last 8000 bytes) ---\n'
tail -c 8000 "$work/install.log"
printf '\n--- end ---\n'
after=$(rpm -q --qf '%{NAME}-%{VERSION}-%{RELEASE}.%{ARCH}\n' "$name" 2>/dev/null | tr '\n' ' ')
printf 'installedAfter=%s\n' "$after"
rpm -V "$name" > "$work/verify.log" 2>&1
verify_code=$?
printf 'verifyExitCode=%s\n' "$verify_code"
printf -- '--- rpm -V (first 40 lines) ---\n'
head -n 40 "$work/verify.log"
printf -- '--- end ---\n'
logger -t kelpie-audit "rpm_local_install end package=$nevra exit=$code verify=$verify_code after=$after actor=$actor"
exit "$code"
""";
}
