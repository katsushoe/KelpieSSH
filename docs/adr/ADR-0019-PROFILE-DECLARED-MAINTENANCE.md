# ADR-0019: Profile-Declared Privileged Maintenance Operations

Status: accepted by the user on 2026-12-18.

## Context

ADR-0018 moves sudo rights to an account whose profile cannot open a terminal. Work that operators used to type after `sudo` in a terminal then needs dedicated operations: running an uploaded deployment script as root, counting rows of a production database read-only as its service user, and installing a locally built RPM with a backup. These targets differ per server, so a fixed command catalog cannot name them, and accepting arbitrary paths, users or arguments from MCP callers would recreate the terminal's unrestricted root access.

## Decision

- The profile declares the targets in a `Maintenance` section: scripts (upload directory, anchored file-name pattern, allowed actions, timeout), sqlite databases (path, service user, optional table list) and local package staging roots.
- `MaintenanceCommandProvider` builds commands from that section. Directories, users and database paths are fixed in the command text; callers only supply values that match the declared patterns. The commands exist only for profiles that declare targets.
- Privileged runs copy the input into a root-only directory under `/var/lib/kelpie`, check the SHA-256 of the copy and use only the copy, so a file replaced after the check is never run or installed.
- Changing commands go through a check tool that returns a confirmation token bound to the target and SHA-256 (`maintenance_script_run:<script>:<file>:<action>:<sha256>`, `rpm_local_install:<sha256>:<direction>`), and the run tool accepts only that token.
- `ssh_rpm_local_install` backs up the installed package's files and the new RPM under `/var/backups/kelpie/rpm/<name>/<time>/` and refuses to install when the backup fails. It runs `rpm -V` afterwards and does not restart services.
- Added on 2026-12-19: `ssh_database_readonly_integrity_check` uses the declared databases, and `Maintenance.ConfigChecks` declares `php-fpm -t` runs. The caller chooses only the version segment of the binary path, and the run is refused unless the binary, its configuration and all parent directories can be changed by root only.
- Start and end of privileged runs are written to the system journal with the tag `kelpie-audit` and to `kelpiemcp.log`.
- Any change to `Maintenance` is a privilege expansion on `profile_reload`; removing it is a reduction.
- `ssh_backup_run` now archives symbolic links as links, so CLI links and unit aliases can be restored.

## Alternatives

- Accept script paths and arguments from callers: rejected, it is unrestricted root execution.
- A fixed, built-in list of scripts: rejected, deployment scripts are per server and per release.
- Run the uploaded file in place after checking its hash: rejected, the uploading account can replace it between the check and the run.

## Consequences

Scripts are run from a copy, so they must not locate files relative to `$0`. Database counts need sudo rights to run as the service user. Rolling back an RPM means inspecting and installing the previous RPM as a downgrade; the file archive is for manual recovery.

## Validation

Tests cover command generation per declared target, rejection of undeclared files, actions, tables and paths, the install policy, profile parsing, the authorization snapshot comparison, and POSIX shell syntax of every remote script.
