namespace KelpieSSH.Application.Ssh;

/// <summary>
/// Holds the fixed POSIX shell scripts behind the cron commands.
/// </summary>
/// <remarks>
/// A managed entry is one crontab line that ends with
/// <c># kelpie-managed:&lt;target&gt;:&lt;user&gt;</c>, followed by <c>:&lt;job&gt;</c> unless the job is <c>default</c>.
/// Scripts match that suffix exactly and leave every other line untouched.
/// </remarks>
internal static class CronCommandScripts
{
    /// <summary>
    /// Lists system and current-user cron entries, or one named user's crontab. Arguments: limit, and optionally that user.
    /// </summary>
    internal const string List = """
limit="$1"
list_user="${2:-}"
count=0

print_entry() {
    source_path="$1"
    line="$2"

    trimmed=$(printf '%s' "$line" | sed 's/^[[:space:]]*//;s/[[:space:]]*$//')
    case "$trimmed" in
        ''|\#*) return ;;
    esac

    if [ "$count" -lt "$limit" ]; then
        printf '%s:%s\n' "$source_path" "$trimmed"
        count=$((count + 1))
    fi
}

read_crontab() {
    if [ -n "$list_user" ]; then
        crontab -u "$list_user" -l 2>&1
    else
        crontab -l 2>&1
    fi
}

label="user-crontab"
if [ -n "$list_user" ]; then
    label="user-crontab($list_user)"
else
    for path in /etc/crontab /etc/cron.d/*; do
        [ -f "$path" ] || continue
        while IFS= read -r line || [ -n "$line" ]; do
            print_entry "$path" "$line"
            [ "$count" -lt "$limit" ] || exit 0
        done < "$path"
    done
fi

if command -v crontab >/dev/null 2>&1; then
    crontab_output=$(LC_ALL=C read_crontab)
    crontab_code=$?
    if [ "$crontab_code" -eq 0 ]; then
        printf '%s\n' "$crontab_output" | while IFS= read -r line || [ -n "$line" ]; do
            print_entry "$label" "$line"
            [ "$count" -lt "$limit" ] || exit 0
        done
    else
        case "$crontab_output" in
            *'no crontab for'*|*"can't open"*'No such file'*) ;;
            *)
                printf '%s\n' "$crontab_output" >&2
                [ -z "$list_user" ] || exit "$crontab_code"
                ;;
        esac
    fi
fi
""";

    /// <summary>
    /// Previews a write. Arguments: target, user, job, expression, command, log path.
    /// </summary>
    internal const string CheckWrite = Identity + """
expr="$4"
command_text="$5"
log_path="$6"

exists=false
if getent passwd "$run_user" >/dev/null 2>&1; then
    exists=true
fi

entry_exists=unknown
if [ "$target" = "system" ]; then
    if [ ! -e "$system_path" ]; then
        entry_exists=false
    elif [ -r "$system_path" ]; then
        entry_exists=$(entry_state < "$system_path")
    fi
elif [ "$run_user" = "$(id -un)" ]; then
    entry_exists=$(crontab -l 2>/dev/null | entry_state)
fi

print_identity
printf 'userExists=%s\n' "$exists"
printf 'entryExists=%s\n' "$entry_exists"
printf 'cronExpression=%s\n' "$expr"
printf 'logPath=%s\n' "$log_path"
printf 'requiresConfirmation=true\n'
printf 'confirmation=cron_write:%s\n' "$token"
printf 'rollbackSupported=true\n'

[ "$exists" = true ] || exit 2
""";

    /// <summary>
    /// Adds or replaces one entry. Arguments: target, user, job, expression, command, log path.
    /// </summary>
    internal const string Write = Identity + Mutation + """
expr="$4"
command_text="$5"
log_path="$6"

if ! getent passwd "$run_user" >/dev/null 2>&1; then
    printf 'run user does not exist\n' > "$errors"
    finish_change false 2
fi

read_current || finish_change false 1
previous=$(find_entry < "$current")
replaced=false
[ -z "$previous" ] || replaced=true

if [ "$target" = "user" ]; then
    new_line="$expr $command_text >> $log_path 2>&1$marker"
else
    new_line="$expr $run_user $command_text >> $log_path 2>&1$marker"
fi

save_previous || finish_change false 1
replace_entry "$new_line" || finish_change false 1
printf 'replaced=%s\n' "$replaced"
finish_change true 0
""";

    /// <summary>
    /// Removes one entry. Arguments: target, user, job.
    /// </summary>
    internal const string Remove = Identity + Mutation + """
read_current || finish_change false 1
previous=$(find_entry < "$current")
if [ -z "$previous" ]; then
    printf 'entryExists=false\n'
    finish_change false 2
fi

printf 'entryExists=true\n'
save_previous || finish_change false 1
replace_entry "" || finish_change false 1
finish_change true 0
""";

    /// <summary>
    /// Restores the entry as it was before its latest write or removal. Arguments: target, user, job.
    /// </summary>
    internal const string Rollback = Identity + Mutation + """
finish_rollback() {
    print_identity
    printf 'backupExists=%s\n' "$1"
    printf 'restored=%s\n' "$2"
    print_error_summary
    exit "$3"
}

# Backups written before job names existed hold the whole file; only this entry is taken from them.
legacy_path="$backup_dir/$target-$run_user-latest.cron"
if [ -f "$backup_path" ]; then
    previous=$(cat "$backup_path" 2> "$errors") || finish_rollback true false 1
elif [ "$job" = "default" ] && [ -f "$legacy_path" ]; then
    previous=$(find_entry < "$legacy_path") || finish_rollback true false 1
else
    finish_rollback false false 2
fi

read_current || finish_rollback true false 1
replace_entry "$previous" || finish_rollback true false 1
finish_rollback true true 0
""";

    private const string Identity = """
LC_ALL=C
export LC_ALL
target="$1"
run_user="$2"
job="$3"
system_path="/etc/cron.d/kelpie-managed"
marker=" # kelpie-managed:$target:$run_user"
token="$target:$run_user"
if [ "$job" != "default" ]; then
    marker="$marker:$job"
    token="$token:$job"
fi

target_path="$system_path"
if [ "$target" = "user" ]; then
    target_path="user-crontab"
fi

print_identity() {
    printf 'targetType=%s\n' "$target"
    printf 'target=%s\n' "$target_path"
    printf 'runUser=%s\n' "$run_user"
    printf 'jobName=%s\n' "$job"
}

find_entry() {
    awk -v marker="$marker" '{ n = length($0) - length(marker); if (n >= 0 && substr($0, n + 1) == marker) found = $0 } END { if (found != "") print found }'
}

entry_state() {
    [ -n "$(find_entry)" ] && printf true || printf false
}


""";

    private const string Mutation = """
umask 077
backup_dir="/var/backups/kelpie/cron"
backup_path="$backup_dir/$target.$run_user.$job.entry"
staged=""
work_dir=$(mktemp -d) || exit 1
trap 'rm -rf "$work_dir"; [ -z "$staged" ] || rm -f "$staged"' EXIT
current="$work_dir/current"
next="$work_dir/next"
errors="$work_dir/errors"
: > "$errors"

# Fails unless the whole current content was read, so a read error can never empty the crontab.
read_current() {
    if [ "$target" = "user" ]; then
        crontab -u "$run_user" -l > "$current" 2> "$errors" && return 0
        grep -q -e 'no crontab for' -e "can't open.*No such file" "$errors" || return 1
        : > "$errors"
        : > "$current"
    elif [ -e "$system_path" ]; then
        cat "$system_path" > "$current" 2> "$errors"
    else
        : > "$current"
    fi
}

save_previous() {
    mkdir -p "$backup_dir" 2> "$errors" || return 1
    { printf '%s\n' "$previous" > "$backup_path"; } 2> "$errors"
}

replace_entry() {
    awk -v marker="$marker" '{ n = length($0) - length(marker); if (n < 0 || substr($0, n + 1) != marker) print }' "$current" > "$next" 2> "$errors" || return 1
    if [ -n "$1" ]; then
        printf '%s\n' "$1" >> "$next" || return 1
    fi

    if ! grep -q '[^[:space:]]' "$next"; then
        if [ "$target" = "system" ]; then
            rm -f "$system_path" 2> "$errors"
        elif [ -s "$current" ]; then
            crontab -u "$run_user" -r 2> "$errors"
        fi
    elif [ "$target" = "user" ]; then
        crontab -u "$run_user" - < "$next" 2> "$errors"
    else
        # cron ignores names that start with a dot, so the staged file never runs.
        staged=$(mktemp "${system_path%/*}/.kelpie-managed.XXXXXX" 2> "$errors") || return 1
        cat "$next" > "$staged" 2> "$errors" || return 1
        chmod 0644 "$staged" 2> "$errors" || return 1
        mv -f "$staged" "$system_path" 2> "$errors" || return 1
        staged=""
    fi
}

print_error_summary() {
    printf 'standardErrorSummary=%s\n' "$(sed -n '1{s/[[:cntrl:]]//g;s/^\(.\{0,120\}\).*/\1/;p;}' "$errors")"
}

finish_change() {
    print_identity
    printf 'changed=%s\n' "$1"
    printf 'backupPath=%s\n' "$backup_path"
    printf 'rollbackConfirmation=cron_rollback:%s\n' "$token"
    print_error_summary
    exit "$2"
}


""";
}
