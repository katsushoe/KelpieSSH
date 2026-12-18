# KelpieSSH Configuration

Last updated: 2026-11-22

This file is the English reference for KelpieSSH configuration file locations and host-level settings.
For Japanese documentation, see [docs/ja/CONFIG.ja.md](docs/ja/CONFIG.ja.md).

SSH profile settings are documented separately in [PROFILE_GUIDE.md](PROFILE_GUIDE.md).
Japanese profile guidance is available in [docs/ja/PROFILE_GUIDE.ja.md](docs/ja/PROFILE_GUIDE.ja.md).

## Configuration Directory

KelpieSSH uses a local Kelpie home directory. With the default manual layout, the directory is:

```text
F:\Kelpie
```

The usual layout is:

```text
F:\Kelpie
├─ config
│  ├─ kelpie.json
│  └─ kelpiemcp.json
├─ profiles
│  └─ sample.json
├─ keys
├─ dat
├─ logs
└─ bin
```

Kelpie home is resolved from the parent directory of the command startup directory. A `--bin-dir <dir>` runtime path override resolves Kelpie home from the parent directory of `<dir>`.

KelpieSSH does not read `KELPIEPRO_HOME`.

## File Generation

`kelpie init` creates the local directory layout and sample files.
Existing files are not overwritten.

Public sample files are stored under `config_samples/` in this repository.
They are examples only and must not contain real hosts or secrets.

```text
config_samples/
├─ kelpie.json
├─ kelpiemcp.json
├─ tray.json
└─ servers/
   └─ vps01.json
```

For a safe validation workflow, copy `config_samples/servers/vps01.json` to `KelpieHome/profiles/vps01.json`, edit it for a disposable SSH target such as a local Docker SSH container, and run:

```powershell
kelpie config check
kelpie profile check vps01
```

The check commands validate local configuration and profile files before opening an SSH connection. Do not copy real host names, real user names, private keys, passwords, passphrases, or raw operational logs into sample files.

## Main Settings

### `config/kelpie.json`

Used by the `kelpie` command.

Important values:

| Setting | Required | Initial value | Purpose |
| :--- | :---: | :--- | :--- |
| `LogDirectory` | no | `KelpieHome\logs` | Directory for CLI logs. |
| `LogRotation:MaxFileBytes` | no | `10485760` | Maximum active CLI log size in bytes before rotation. |
| `LogRotation:RetainedFileCount` | no | `5` | Number of rotated CLI logs to retain. `0` discards the full log without retaining an archive. |
| `OpenProfile` | no | none | Last selected profile name for commands that use the open profile. Runtime state is normally stored in `dat/kelpie_client_state.json`. |
| `Server:ControlPipeName` | no | none | Local named pipe used by `kelpie` / `kelpiemcp` to control the server. Usually configured in `kelpiemcp.json`; commands that contact the server require an effective value. |
| `Commands:ExecutablePath` | no | none | Optional explicit `kelpie` command path. |
| `Commands:WorkingDirectory` | no | none | Optional command working directory. |
| `Editor` | no | empty string | Optional editor command used by `kelpie profile edit <profile>` editor mode. Arguments are allowed. |

Minimal example:

```json
{
  "LogDirectory": "D:\\Kelpie\\logs",
  "LogRotation": {
    "MaxFileBytes": 10485760,
    "RetainedFileCount": 5
  },
  "Editor": ""
}
```

`kelpie profile edit <profile>` resolves the editor in this order:

1. `config/kelpie.json` `Editor`
2. `KELPIE_EDITOR`
3. `VISUAL`
4. `EDITOR`
5. OS default: `notepad` on Windows, `vi` on Unix

Legacy lowercase `editor` is accepted for compatibility. When `kelpie.json` contains `editor`, every `kelpie` command prints a standard-output warning asking the user to rename it to `Editor`. The key is normalized to `Editor` when Kelpie updates the config file.

The editor process is started in blocking mode and Kelpie waits for it to exit before validating the profile.
Editors that normally return immediately must be configured with a wait option, for example:

```json
{
  "Editor": "code --wait"
}
```

Special values:

| Value | Meaning |
| :--- | :--- |
| `vscode` | Case-insensitive alias for the VS Code `code` CLI. On Windows, Kelpie resolves `code` from `PATH` / `PATHEXT` when available, so `"Editor": "vscode --wait"` can use the installed `code.cmd` path without hard-coding it. |
| `Notepad` | Case-insensitive. Starts Windows Notepad. |
| `default` | Case-insensitive. Opens the profile `.json` file with the application associated by the OS. |

### `config/kelpiemcp.json`

Used by `kelpiemcp` and `KelpieMCPServer`.

Important values:

| Setting | Required | Initial value | Purpose |
| :--- | :---: | :--- | :--- |
| `AllowedHosts` | no | `localhost;127.0.0.1;[::1]` | HTTP Host allow-list for the local MCP server. |
| `Server:ControlPipeName` | yes | `KelpieMCPServer.Control` | Local named pipe used by `kelpiemcp` to control the server. |
| `LogDirectory` | no | `KelpieHome\logs` | Directory for MCP server logs. |
| `LogRotation:MaxFileBytes` | no | `10485760` | Maximum active MCP log size in bytes before rotation. |
| `LogRotation:RetainedFileCount` | no | `5` | Number of rotated MCP logs to retain. `0` discards the full log without retaining an archive. |
| `Commands:ExecutablePath` | no | `KelpieHome\bin\mcp\KelpieMCPServer.exe` on Windows | Optional explicit `KelpieMCPServer` executable path. |
| `Commands:WorkingDirectory` | no | `KelpieHome\bin` | Optional server working directory. |
| `ProfileOperations` | no | CLI `Allow`, MCP `Deny` | Allows or denies profile trust operations by caller channel. Defaults allow CLI operations and deny MCP operations. |

By default, the MCP endpoint is:

```text
http://127.0.0.1:45432/mcp
```

For browser-based health checks, use:

```text
http://127.0.0.1:45432/health
```

The public port is a runtime option, not a persistent `kelpiemcp.json` setting. Start `KelpieMCPServer` with `--port <port-number>`, where the allowed range is `1` through `65535`. When `--port` is omitted, the default is `45432`. A legacy `Server.Port` value is ignored and removed the next time `kelpie init` updates the configuration.

Minimal example:

```json
{
  "LogDirectory": "D:\\Kelpie\\logs",
  "LogRotation": {
    "MaxFileBytes": 10485760,
    "RetainedFileCount": 5
  },
  "Server": {
    "Port": 45432,
    "ControlPipeName": "KelpieMCPServer.Control"
  },
  "ProfileOperations": {
    "Add": {
      "CLI": "Allow",
      "MCP": "Deny"
    },
    "Reload": {
      "CLI": "Allow",
      "MCP": "Deny"
    },
    "Revoke": {
      "CLI": "Allow",
      "MCP": "Deny"
    }
  }
}
```

When the active log would exceed `MaxFileBytes`, Kelpie renames it to `<name>.log.1` before writing the new entry. Older archives move toward `.2`, `.3`, and so on, and files beyond `RetainedFileCount` are deleted. Rotation and writing use the same cross-process mutex. Invalid rotation values are reported by `kelpie config check`; runtime logging falls back to the defaults.

### `ProfileOperations`

`ProfileOperations` controls profile trust operations by caller channel.
Each operation has a `CLI` setting and an `MCP` setting.

Allowed values:

| Value | Meaning |
| :--- | :--- |
| `Allow` | The operation is allowed for the channel. |
| `Deny` | The operation is denied for the channel. |

The current implementation also accepts legacy values for compatibility: `Allowed` and boolean `true` are treated as `Allow`, and boolean `false` is treated as `Deny`.

Default policy:

| Setting | Required | Initial value | Purpose |
| :--- | :---: | :--- | :--- |
| `ProfileOperations:Add:CLI` | no | `Allow` | Allows `kelpiemcp profile add <profile>`. |
| `ProfileOperations:Reload:CLI` | no | `Allow` | Allows `kelpiemcp profile reload <profile>`. |
| `ProfileOperations:Revoke:CLI` | no | `Allow` | Allows `kelpiemcp profile revoke <profile>`. |
| `ProfileOperations:Add:MCP` | no | `Deny` | MCP profile add is not exposed. |
| `ProfileOperations:Reload:MCP` | no | `Deny` | Controls both `profile_reload` execution and the `ReloadAllowed` value returned by `ssh_profile_capabilities`. |
| `ProfileOperations:Revoke:MCP` | no | `Deny` | MCP profile revoke is not exposed. |

When a CLI operation is denied, the corresponding command returns a JSON result with `Success: false` and `Status: disabled-by-config`.
`kelpiemcp profile-capabilities [profile]` returns `AddAllowed`, `ReloadAllowed`, and `RevokeAllowed` after applying both the trust-store state and the `ProfileOperations:*:CLI` settings.

When `ProfileOperations:Reload:MCP` is `Deny`, `profile_reload` returns `Status: forbidden` without changing the catalog, and `ssh_profile_capabilities` returns `ReloadAllowed: false` with `Reason: disabled-by-config`.
This is the recommended default because profile file changes should be accepted by explicit user-side commands:

```powershell
kelpiemcp profile add <profile>
kelpiemcp profile reload <profile>
kelpiemcp profile revoke <profile>
```

Set `ProfileOperations:Reload:MCP` to `Allow` only when the operator intentionally allows MCP clients to execute profile reload and see reload capability for the connected profile.
Even then, trusted profile hash validation still applies; editing a profile file is not accepted just because this flag is enabled.

The encrypted trust store also records a normalized authorization snapshot for each trusted profile. `kelpiemcp profile reload <profile>` rejects permission expansion until an administrator reviews the returned changed fields and repeats the command with `--approve-privilege-expansion`.

## Runtime State

### `dat/kelpie_client_state.json`

`kelpie_client_state.json` stores runtime state for the `kelpie` CLI.
It is not a user-edited configuration file.

When `kelpie_client_state.json` does not exist and the legacy `storm_state.dat` exists, Kelpie renames the legacy file once. If the canonical file already exists, Kelpie uses it and does not read or overwrite the legacy file.

Example:

```json
{
  "OpenProfile": "vps01"
}
```

| Setting | Required | Initial value | Purpose |
| :--- | :---: | :--- | :--- |
| `OpenProfile` | no | none | Last profile opened with `kelpie open <profile>`. `kelpie login` uses this value. |

## SSH Profiles

SSH profiles are JSON files under `profiles/`.
The file name is the profile name, so `profiles/vps01.json` is profile `vps01`.

Profile details are documented in [PROFILE_GUIDE.md](PROFILE_GUIDE.md).

Common commands:

```powershell
kelpie init vps01
kelpie config check
kelpie profile check vps01
kelpie profile show vps01
kelpie open vps01
kelpie login
```

## Log Directory Resolution

Log directories are resolved in this order:

1. `LogDirectory` in the configuration file read by the current command.
2. `KelpieHome/logs`.
3. `logs` under the startup directory.
4. The startup directory.

Relative `LogDirectory` values are resolved from the configuration file directory.

## Security Notes

### Managed web permission helper policy

Privileged managed web writes also require `/etc/kelpie/web-permission-helper-policy.json`. Install it as a regular, non-symlink file owned by root and not writable by group or others. `Sites` maps an absolute site root to `AllowedFiles`; every key is an exact site-relative absolute path. `Update` permits replacement of an existing regular file. `Create` additionally permits creating that exact missing file as root-owned mode `0644`. Wildcards are not supported. See `config_samples/web-permission-helper-policy.json`.

- Do not commit real profile files.
- Do not commit private keys, passwords, passphrases, real host names, or real user names.
- Keep production `profiles/`, `keys/`, `dat/`, and `logs/` outside this public repository.
- Do not store plain text passwords in JSON configuration files.
# Lifecycle Provider Authentication

Add `Lifecycle` to the trusted MCP configuration to enable the staged deployment provider. If absent, Lifecycle tools return `authentication_unavailable`; bootstrap remains available. Invalid configuration fails startup. Configuration edits require the existing administrator configuration-trust/reload workflow and a restart. This section cannot be changed by an MCP assertion.

| Key | Required | Initial value | Meaning |
| :--- | :--- | :--- | :--- |
| `Lifecycle.Issuer` | yes | none | Explicit trusted Moyai issuer, starting with `moyai:`. |
| `Lifecycle.TrustBundlePath` | yes | none | Absolute path to a provider-managed public Trust Bundle. Read on every request. |
| `Lifecycle.ReplayDatabasePath` | yes | none | Absolute SQLite replay DB path shared by all consumers of this provider. |
| `Lifecycle.DeploymentDatabasePath` | yes | none | Absolute private SQLite deployment journal path, distinct from the replay DB. |
| `Lifecycle.Targets` | no | empty | Administrator-registered target mappings; empty permits no targets. |
| `Lifecycle.Targets[].ProjectId` | yes | none | Non-empty Moyai Project UUID. |
| `Lifecycle.Targets[].TargetId` | yes | none | Unique immutable target identifier; case-sensitive. |
| `Lifecycle.Targets[].ProfileName` | yes | none | Unique registered SSH profile name; matched case-insensitively. |

Use `config_samples/lifecycle.example.json` as a template. Replace each path placeholder with an absolute provider-owned path; placeholders deliberately do not form a runnable configuration. Protect configuration, Trust Bundle, and both databases so only the service account and administrators can modify them. Parent directories are created when initializing the databases. This does not grant OS file permissions or install a service.

Trust Bundle JSON must use the shared package's `AssertionJson.Options` (snake_case property names). It contains public verification keys only, never SSH credentials or Moyai signing keys. Key revocation is effective on the next request. JWT and operation ID belong in HTTP headers, never this configuration or tool arguments. Static Service Token and dual-accept settings do not apply.

Deployment snapshots contain paths, hashes and transaction metadata, but no file contents or SSH credentials. Completed stages and unfinished reservations survive restart. Do not remove a pending reservation to retry an uncertain operation. See [ADR-0003](docs/adr/ADR-0003-STAGED-SERVER-DEPLOYMENT.md) for recovery and retention conditions.

## Host Reboot Policy

The optional profile root `HostReboot` object contains `Paths={}` (explicit remote paths required when enabled), `Enabled=false`, `ExpectedKernel=""`, `Services=[]`, `HttpUrls=[]`, `TimeoutSeconds=120` and `PollSeconds=3`. Enabling requires Maintenance/Expert, a non-root user, a pinned host key, exact sudo permission and trust privilege-expansion approval. See [Normal Host Reboot](HOST_REBOOT.md) for input validation, defaults, output/state/error contracts and administrator ownership. The policy is inherited by selected users but cannot enable reboot for Safe/ReadOnly users.

## Terminal and Maintenance

Two optional profile root objects control privileged work. Both belong to the trusted authorization snapshot.

| Key | Default | Behavior |
| :--- | :--- | :--- |
| `Terminal.Enabled` | `true` | `false` makes `ssh_terminal_open` refuse the profile. Enabling it again is a privilege expansion. |
| `Maintenance.Scripts` | `{}` | Uploaded scripts that may run as root: `Directory`, `FilePattern`, `Actions`, `TimeoutSeconds=600` (1 to 3600). |
| `Maintenance.Databases` | `{}` | SQLite databases that may be counted and integrity-checked read-only: `Engine="sqlite"`, `Path`, `RunAs` (not root), `Tables=[]`. |
| `Maintenance.ConfigChecks` | none | php-fpm configuration tests run as root: `Engine="php-fpm"`, `Executable` (one segment may be `{version}`), `ConfigFile`, `IniFile`. |
| `Maintenance.LocalPackages.StagingRoots` | `[]` | Directories local RPM files may be inspected and installed from. |

Invalid names, paths or patterns reject the profile. Adding or changing `Maintenance` is a privilege expansion that needs administrator confirmation on `profile_reload`. See [PROFILE_GUIDE.md](PROFILE_GUIDE.md#maintenance) for every field and an example.

### Nginx transaction helper policy

Nginx configuration mutations require helper 0.2.4.0 or later and protocol 1 on Linux x64. Configure the independent root-owned `/etc/kelpie/nginx-config-helper-policy.json` and a private root-owned transaction directory. The SSH profile cannot extend this policy. The sample `config_samples/nginx-config-helper-policy.json` denies all callers and targets until configured. See [Nginx transaction helper](docs/NGINX_HELPER.md) for every key, ownership, permissions, limits, recovery states and fixed sudo rules. The existing web permission policy remains a separate contract.

## Void Linux package provider

The existing eight package operations support Platform.OsFamily=void or voidlinux and PackageManager=xbps (default when omitted). Public inputs/outputs and confirmation remain unchanged. Read/dry-run operations use cached indexes without refresh. See [the contract](docs/VOID_XBPS.md) and [sample](config_samples/servers/void.json); runit service lifecycle remains unsupported.

## Windows management tray and user preferences

`kelpiemcp tray` starts the notification-area manager; `kelpiemcp settings` opens settings. `--no-tray` suppresses automatic UI launch during interactive startup. The server runs as a process of the signed-in user; starting and stopping it does not require administrator rights. Non-secret startup/update/source preferences are stored separately per user and installation. SSH trust and MCP tool authorization are unchanged. See [management specifications](docs/MCP_MANAGEMENT.md) for keys, initial values and failure behavior.
