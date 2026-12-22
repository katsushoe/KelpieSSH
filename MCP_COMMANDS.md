# KelpieSSH MCP Commands

Last updated: 2026-10-28

This file is the English command reference for MCP callable tools exposed by `KelpieMCPServer`.
For Japanese documentation, see [docs/ja/MCP_COMMANDS.ja.md](docs/ja/MCP_COMMANDS.ja.md).
Terminal CLI commands are documented in [COMMANDS.md](COMMANDS.md).
Privileged helper update is intentionally unavailable as an MCP callable tool and through `ssh_run_allowed_command`; see [ADR-0002](docs/adr/ADR-0002-PRIVILEGED-HELPER-UPDATE.md).

`MCP_COMMANDS.md` follows the same command-reference standard as `COMMANDS.md`: MCP tools are grouped by operational area, and each MCP tool has its own subsection with purpose, input fields, input examples, execution behavior, return value specification and sample, execution result sample, and safety notes. Individual tool schemas are exposed by MCP `tools/list`; this document explains how those tools are intended to be used safely.

## How MCP Tools Are Called

KelpieSSH MCP tools are not REST resources. They are MCP JSON-RPC methods carried over the Streamable HTTP MCP transport.

In normal AI client usage, the user does not call these HTTP requests directly. Codex, Claude, or another MCP client connects to the local Streamable HTTP endpoint, discovers tools, and sends tool calls on the user's behalf.

The default endpoint is documented in [MCP_GUIDE.md](MCP_GUIDE.md). A typical configured endpoint is:

```text
http://127.0.0.1:45432/mcp
```

The usual flow is:

1. The MCP client sends `initialize` to establish protocol capabilities.
2. The MCP client sends `tools/list` to discover available tool names and JSON schemas.
3. The MCP client sends `tools/call` with the selected tool name and arguments.
4. `KelpieMCPServer` validates the request, resolves any saved profile or `SshRemoteOperation`, applies policy checks, runs the allowed operation, and returns the result to the MCP client.

The HTTP request body is JSON-RPC, not a REST-style resource request. For example, a direct diagnostic call has this shape:

```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "tools/call",
  "params": {
    "name": "get_target_inventory",
    "arguments": {
      "profileName": "vps01"
    }
  }
}
```

This document describes the `name` and `arguments` used inside `tools/call`. In each tool subsection, the call sample shows the `params` object that goes inside a JSON-RPC `tools/call` request. Return value samples show the `structuredContent` object or text content returned by the tool after execution. AI users normally only need the tool behavior and safety notes; MCP client implementers may also need the JSON-RPC flow above.

## Tool Groups

| Group | Tools | Purpose |
| :--- | :--- | :--- |
| [Isolated runtime information](#runtime-info) | `ssh_runtime_info` | Read isolated PHP/Node version and built-in features. |
| [Server health](#server-health) | `kelpie_ping` | Verify that the MCP server is reachable. |
| [Profile management](#profile-management) | `profile_reload`, `ssh_profile_capabilities` | Reload saved SSH profiles and inspect profile operation capabilities for an open SSH terminal connection. |
| [Local diagnostics](#local-diagnostics) | `get_system_info`, `get_disk_usage`, `get_memory_usage`, `get_listening_ports` | Inspect the local host running `KelpieMCPServer`. |
| [Capabilities and inventory](#capabilities-and-inventory) | `ssh_get_capabilities`, `get_target_inventory` | Inspect target command/tool support and installed helper/software inventory. |
| [Staged server deployment](#staged-server-deployment) | `provider_version`, `provider_capabilities`, `target_status`, `deploy_prepare`, `deploy_upload`, `deploy_activate`, `deploy_verify`, `deploy_rollback`, `deploy_cleanup` | Run an idempotent, hash-bound deployment through a configured target without disclosing credentials. |
| [SSH diagnostics](#ssh-diagnostics) | `ssh_get_system_info`, `ssh_get_os_release`, `ssh_get_uptime`, `ssh_get_disk_usage`, `ssh_get_memory_usage`, `ssh_get_process_summary`, `ssh_get_inode_usage`, `ssh_get_mounts`, `ssh_get_network_addresses`, `ssh_get_routes`, `ssh_get_dns_config`, `ssh_check_http_local`, `ssh_check_tcp_connect_local`, `ssh_get_listening_ports`, `ssh_get_failed_services`, `ssh_get_journal_recent`, `ssh_tail_log` | Run allow-listed read-oriented diagnostics over SSH. |
| [Cron, certificate, user, firewall, backup, and audit checks](#cron-certificate-user-firewall-backup-and-audit-checks) | `ssh_cron_list`, `ssh_cron_validate`, `ssh_cron_check_write`, `ssh_cron_write`, `ssh_cron_remove`, `ssh_cron_rollback`, `ssh_cert_inspect`, `ssh_cert_expiry_check`, `ssh_user_list`, `ssh_user_info`, `ssh_group_list`, `ssh_group_info`, `ssh_sudoers_check`, `ssh_user_usage_check`, `ssh_user_check_group_change`, `ssh_user_apply_group_change`, `ssh_user_rollback_group_change`, `ssh_user_check_permission_change`, `ssh_user_apply_permission_change`, `ssh_user_rollback_permission_change`, `ssh_user_file_ownership_check`, `ssh_user_service_usage_check`, `ssh_service_residual_config_check`, `ssh_support_report_collect`, `ssh_firewall_status`, `ssh_firewall_check_rule`, `ssh_firewall_apply_rule`, `ssh_backup_plan_check`, `ssh_backup_run`, `ssh_backup_verify`, `ssh_audit_verify`, `ssh_audit_export` | Inspect or change sensitive server-maintenance state through bounded checks and confirmation-gated operations. |
| [Environment](#environment) | `get_environment_keys`, `peek_environment_value`, `set_environment_value`, `list_persistent_environment_keys`, `persist_environment_value`, `remove_persistent_environment_value` | List, read, temporarily set, or persist remote environment variables under profile policy. |
| [Generic execution](#generic-execution) | `ssh_run_allowed_command`, `ssh_run_remote_operation` | Run an allow-listed managed operation through policy checks. |
| [Terminal and session cleanup](#terminal-and-session-cleanup) | `ssh_terminal_open`, `ssh_terminal_send`, `ssh_terminal_snapshot`, `ssh_terminal_close`, `ssh_connection_close`, `ssh_logout` | Manage an interactive SSH terminal session and clear MCP password sessions. |
| [Profile-declared maintenance](#profile-declared-maintenance) | `ssh_maintenance_script_check`, `ssh_maintenance_script_run`, `ssh_database_readonly_count`, `ssh_database_readonly_integrity_check`, `ssh_php_fpm_config_test`, `ssh_rpm_local_inspect`, `ssh_rpm_local_install` | Run uploaded scripts as root, count database rows read-only and install local RPMs, only for targets declared in the profile's `Maintenance` section. |
| [Packages](#packages) | `ssh_pkg_check_updates`, `ssh_pkg_info`, `ssh_pkg_search`, `ssh_pkg_list_installed`, `ssh_pkg_simulate_install`, `ssh_pkg_install`, `ssh_pkg_install_confirmed`, `ssh_pkg_simulate_remove`, `ssh_pkg_remove`, `ssh_certbot_check_install`, `ssh_certbot_install` | Inspect packages and run confirmation-gated package operations, including bounded Certbot installation. |
| [Services](#services) | `ssh_service_status`, `ssh_service_is_active`, `ssh_service_is_enabled`, `ssh_list_services`, `ssh_service_enable_now`, `ssh_service_reload`, `ssh_service_restart`, `ssh_service_stop`, `ssh_service_disable` | Inspect and safely manage systemd services. |
| [Service config/logs](#service-configlogs) | `service_config_paths`, `service_config_file_check_read`, `service_config_file_read`, `service_config_file_check_write`, `service_config_file_write`, `service_config_file_rollback`, `service_config_file_commit`, `service_config_test`, `ssh_service_config_nginx_enable_php`, `service_logfile_read` | Operate on provider-approved service configuration files and logs. |
| [Web files](#web-files) | `web_file_list`, `web_file_search_name`, `web_file_search_text`, `web_file_stat`, `web_file_hash`, `web_file_check_write`, `web_secret_file_check_write`, `web_file_check_permissions`, `web_file_read`, `web_file_head`, `web_file_tail`, `web_file_write`, `web_file_write_from_local`, `web_file_rollback`, `web_file_commit`, `web_secret_file_write`, `web_change_owner`, `web_change_owner_recursive`, `web_change_mode`, `web_change_mode_recursive` | Operate on provider-approved web roots. |

## Common Inputs

Most SSH target tools accept:

- `profileName`: Saved profile name under `KelpieHome/profiles`.
- Tool-specific arguments such as `service`, `path`, `lines`, `limit`, `packageName`, `siteKey`, or `confirmation`.

`ssh_run_remote_operation` accepts `operation` instead of `profileName`. The value is an `SshRemoteOperation` containing `endpoint`, `credential`, `policy`, `operation`, `options`, and optional `target` metadata.

Saved profiles are host-side persistence adapters. They are converted into `SshRemoteOperation` before execution. Product concepts such as profile count limits, edition limits, license state, ads, support, display order, notes, and customer data are not MCP tool inputs.

## Common Result Shapes

SSH command tools usually return `SshToolResult`:

- `Ok`: `true` when the SSH tool completed successfully with `ExitCode: 0` and no Kelpie-side error.
- `Data`: structured command data when `Ok` is `true`. Existing top-level command fields are kept for compatibility.
- `ErrorInfo`: structured error information when `Ok` is `false`. It contains `Code`, `Category`, `Message`, `Hint`, and `Retryable`.
- `Meta`: response metadata. It contains `SchemaVersion`, `GeneratedAt`, `ProfileName`, `CommandName`, output line counts, and `Truncated`.
- `ProfileName`: resolved SSH profile name.
- `Host`: target host from the resolved profile or operation.
- `Port`: target SSH port.
- `UserName`: target SSH user.
- `CommandName`: allowed Kelpie command name, such as `get_disk_usage`.
- `CommandText`: exact command text sent over SSH. Sensitive values are masked where the tool is designed to handle secrets.
- `ExitCode`: remote command exit code. `0` means the remote command completed successfully; non-zero values are command-specific failures from the remote tool or shell.
- `StandardOutput`: remote command stdout returned by the allowed Kelpie command.
- `StandardError`: remote command stderr returned by the allowed Kelpie command.
- `Stdout` / `Stderr`: structured or segmented stdout/stderr when the tool exposes AI-oriented segments.
- `StdoutPlain` / `StderrPlain`: plain-text stdout/stderr projection when segmented output is available.
- `StartedAt`: UTC command start timestamp.
- `CompletedAt`: UTC command completion timestamp.
- `TimedOut`: `true` when Kelpie stopped waiting because the command timeout elapsed.
- `Error`: legacy Kelpie-side validation, policy, connection, or execution error message when the tool could not produce a normal SSH command result.

Expected validation and policy failures are returned as `SshToolResult` with `Ok: false` instead of an MCP invocation exception. Remote non-zero exit codes also set `Ok: false` and return `ErrorInfo.Code: "KELPIE_REMOTE_COMMAND_FAILED"` while preserving the legacy stdout/stderr fields.

For successful core SSH diagnostics, `Data` also contains one command-specific projection while retaining all legacy fields:

- `get_disk_usage`: `DiskUsage.Filesystems[]` with `Filesystem`, `Size`, `Used`, `Available`, `UsePercent`, and `MountPoint`.
- `get_memory_usage`: `MemoryUsage.Rows[]` with `Kind`, `TotalMiB`, `UsedMiB`, `FreeMiB`, and optional shared/cache/available values.
- `get_listening_ports`: `ListeningPorts.Ports[]` with `Protocol`, `State`, `LocalEndpoint`, and `PeerEndpoint`.

The other command-specific properties are `null`. If an individual output row cannot be parsed, that row is omitted from the typed projection while the unchanged raw and line-oriented output remains available for compatibility and diagnosis.

SSH connection failures also return `SshToolResult` instead of an MCP invocation exception. The stable codes are `KELPIE_SSH_HOST_UNREACHABLE`, `KELPIE_SSH_CONNECTION_TIMEOUT`, `KELPIE_SSH_AUTHENTICATION_FAILED`, and `KELPIE_SSH_CONNECTION_FAILED`. Connection messages are sanitized and never include the underlying infrastructure exception text. `Retryable` is `true` for unreachable-host and timeout failures, and `false` for authentication and general connection failures.

`SshToolResult` return value sample:

```json
{
  "Ok": true,
  "ProfileName": "vps01",
  "Host": "example.invalid",
  "Port": 22,
  "UserName": "deploy",
  "CommandName": "get_disk_usage",
  "CommandText": "df -h",
  "ExitCode": 0,
  "StandardOutput": "Filesystem      Size  Used Avail Use% Mounted on\n/dev/sda1        40G   12G   26G  32% /\n",
  "StandardError": "",
  "StartedAt": "2026-06-17T12:00:00Z",
  "CompletedAt": "2026-06-17T12:00:01Z",
  "TimedOut": false,
  "Error": null,
  "ErrorInfo": null,
  "Meta": {
    "SchemaVersion": "1",
    "GeneratedAt": "2026-06-17T12:00:01Z",
    "ProfileName": "vps01",
    "CommandName": "get_disk_usage",
    "LineCount": 3,
    "ErrorLineCount": 0,
    "Truncated": false
  }
}
```

`SshToolResult` policy rejection sample:

```json
{
  "Ok": false,
  "ProfileName": "vps01",
  "CommandName": "pkg_install",
  "ExitCode": -1,
  "StandardOutput": "",
  "StandardError": "KelpiePolicyError: AllowSudo is required for command: pkg_install",
  "Error": "KelpiePolicyError: AllowSudo is required for command: pkg_install",
  "ErrorInfo": {
    "Code": "KELPIE_POLICY_COMMAND_DENIED",
    "Category": "PolicyDenied",
    "Message": "The requested SSH command is denied by the current profile policy.",
    "Hint": "Check the profile mode and policy settings before retrying.",
    "Retryable": false
  },
  "Data": null,
  "Meta": {
    "SchemaVersion": "1",
    "ProfileName": "vps01",
    "CommandName": "pkg_install",
    "Truncated": false
  }
}
```

Terminal snapshot tools return `SshTerminalSnapshotResult`:

- `Handle`: terminal session handle used by follow-up terminal tools.
- `ProfileName`: SSH profile name.
- `Columns` / `Rows`: rendered terminal size.
- `CursorRow` / `CursorColumn`: cursor location in the rendered screen buffer.
- `Lines`: rendered screen lines.
- `Text`: rendered screen as plain text.
- `RawOutput`: raw output read during the current operation.
- `Connected`: whether the terminal session is still connected.
- `StartedAtUtc`: UTC timestamp when the terminal session was opened.
- `CapturedAtUtc`: UTC timestamp when the snapshot was captured.

Terminal close tools return `SshTerminalCloseResult`:

- `Handle`: terminal session handle requested for close.
- `ProfileName`: profile name for the closed session, or an empty string when the handle was not found.
- `Closed`: `true` when a session was found and closed.
- `Error`: empty on success; `session-not-found` when the handle was not registered.

`ssh_logout` returns `SshLogoutResult`:

- `ProfileName`: SSH profile name.
- `LoggedOut`: `true` when a password session was removed.
- `Error`: empty on success; otherwise the reason logout could not be performed, such as a missing password secret name.

Tools that perform preflight checks usually return a result containing:

- the resolved target;
- whether the operation can proceed;
- a `confirmation` string if a later write/apply tool is required;
- `warnings` and `error` fields.

Tools that can change a remote target require an exact `confirmation` string. If the confirmation is missing or does not match, the tool returns a confirmation-required result and does not perform the change.

## Commands

MCP tools are grouped by operational area. Each group section states the scope, and each tool is documented in its own subsection.

### Server health

Verify that the MCP server is reachable.

Tools in this group:

- [`kelpie_ping`](#kelpie_ping)

#### `kelpie_ping`

Purpose:

Verifies that the KelpieSSH MCP server is running.

Input arguments:

- None.

`tools/call` params sample:

```json
{
  "name": "kelpie_ping",
  "arguments": {}
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `string`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```text
KelpieSSH MCP server is running.
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

### Profile management

Reload saved SSH profiles from disk on demand and inspect profile operation capabilities for an open SSH terminal connection.

Tools in this group:

- [`profile_reload`](#profile_reload)
- [`ssh_profile_capabilities`](#ssh_profile_capabilities)

#### `profile_reload`

Purpose:

Reloads SSH profile JSON files from the Kelpie profiles directory on demand.

Input arguments:

- None.

`tools/call` params sample:

```json
{
  "name": "profile_reload",
  "arguments": {}
}
```

Processing:

KelpieMCPServer uses the trusted `ProfileOperations` snapshot loaded at server startup. When `ProfileOperations:Reload:MCP` is `Deny`, the tool returns `Status: forbidden` without reading profile files or changing the in-memory catalog. When allowed, every profile is still checked against `mcp_trusted_store.dat`; an untrusted or hash-mismatched file is blocked and the last good catalog remains active.

Return value:

- Return type: `ProfileReloadToolResult`.
- `Status` is `ok`, `forbidden`, or `blocked`.
- `Reason` contains a stable policy or validation reason such as `disabled-by-config` or `profile-hash-mismatch`.
- `Source` is `tool_request` for policy decisions and `file_reload` for file validation failures.
- `CorrelationId` identifies the corresponding audit event without exposing profile contents or secrets.
- `AffectedProfiles` lists only profile names associated with validation failures; it is empty for policy denial and success.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.

Return value sample:

```json
{
  "Success": true,
  "Status": "ok",
  "Reason": "",
  "Source": "tool_request",
  "CorrelationId": "5fb58435c7f94b56a46f0f2e28883bcc",
  "ProfilesDirectory": "D:\\Kelpie\\profiles",
  "ProfileCount": 2,
  "ProfileNames": [
    "vps01",
    "vps02"
  ],
  "AffectedProfiles": [],
  "ErrorMessage": null
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool does not contact SSH targets. It updates only the MCP server's in-memory profile catalog, and existing terminal sessions keep their current connections.
- The default MCP reload policy is `Deny`. Profile changes must normally be approved through `kelpiemcp profile reload <profile>`.
- MCP clients cannot approve semantic permission expansion. An administrator must review the CLI diff and use `--approve-privilege-expansion` explicitly.

#### `ssh_profile_capabilities`

Purpose:

Returns profile operation capabilities for an open SSH terminal connection.

Input arguments:

- `handle`: SSH terminal handle returned by `ssh_terminal_open`.

`tools/call` params sample:

```json
{
  "name": "ssh_profile_capabilities",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6"
  }
}
```

Processing:

KelpieMCPServer resolves the terminal handle to the connected profile. It reads `ProfileOperations:Reload:MCP` from `kelpiemcp.json` and returns whether MCP-side profile reload capability is allowed for that connection. The tool does not contact the SSH target and does not read or print profile file contents.

Return value:

- Return type: `SshProfileCapabilitiesToolResult`.
- `Handle`: requested terminal handle.
- `ProfileName`: profile name associated with the terminal handle, or an empty string when the handle is not found.
- `ReloadAllowed`: `true` when `ProfileOperations:Reload:MCP` is `Allow`; otherwise `false`. Legacy `Allowed` and boolean `true` are also treated as allowed.
- `Reason`: stable reason string such as `allowed-by-config`, `disabled-by-config`, or `session-not-found`.

Return value sample:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "ReloadAllowed": false,
  "Reason": "disabled-by-config"
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-only tool. It exposes only the terminal handle, profile name, and reload capability flag.

### Local diagnostics

Inspect the local host running KelpieMCPServer.

Tools in this group:

- [`get_system_info`](#get_system_info)
- [`get_disk_usage`](#get_disk_usage)
- [`get_memory_usage`](#get_memory_usage)
- [`get_listening_ports`](#get_listening_ports)

#### `get_system_info`

Purpose:

Returns basic OS, runtime, machine, and process information for the local KelpieMCPServer host.

Input arguments:

- None.

`tools/call` params sample:

```json
{
  "name": "get_system_info",
  "arguments": {}
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SystemInfoResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "MachineName": "<value>",
  "UserName": "deploy",
  "OSDescription": "<value>",
  "OSArchitecture": "<value>",
  "ProcessArchitecture": "<value>",
  "FrameworkDescription": "<value>",
  "ProcessorCount": 0,
  "Is64BitOperatingSystem": true,
  "Is64BitProcess": true,
  "ProcessId": 0,
  "BaseDirectory": "<value>"
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `get_disk_usage`

Purpose:

Returns disk usage for ready local drives on the KelpieMCPServer host.

Input arguments:

- None.

`tools/call` params sample:

```json
{
  "name": "get_disk_usage",
  "arguments": {}
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `DiskUsageResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "Drives": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `get_memory_usage`

Purpose:

Returns process and managed runtime memory usage for KelpieMCPServer.

Input arguments:

- None.

`tools/call` params sample:

```json
{
  "name": "get_memory_usage",
  "arguments": {}
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `MemoryUsageResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "WorkingSetBytes": 0,
  "PrivateMemoryBytes": 0,
  "VirtualMemoryBytes": 0,
  "ManagedTotalBytes": 0,
  "HeapSizeBytes": 0,
  "HighMemoryLoadThresholdBytes": 0,
  "MemoryLoadBytes": 0,
  "TotalAvailableMemoryBytes": 0
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `get_listening_ports`

Purpose:

Returns local listening TCP/UDP ports from the KelpieMCPServer host.

Input arguments:

- None.

`tools/call` params sample:

```json
{
  "name": "get_listening_ports",
  "arguments": {}
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ListeningPortsResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "Command": "<value>",
  "Arguments": "<value>",
  "ExitCode": 0,
  "StandardError": "",
  "Ports": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

### Capabilities and inventory

Inspect target command/tool support and installed helper/software inventory.

Tools in this group:

- [`ssh_get_capabilities`](#ssh_get_capabilities)
- [`get_target_inventory`](#get_target_inventory)

#### `ssh_get_capabilities`

Purpose:

Checks profile-specific SSH command and MCP tool capabilities.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_capabilities",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshCapabilityResult`.
- `ssh_file_export` is reported as available when at least one `AllowedRoots` rule grants both `@Read` and `@Export`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ProfileName": "vps01",
  "OsFamily": "<value>",
  "PackageManager": "<value>",
  "Mode": "<value>",
  "ProbeSucceeded": true,
  "ProbeCommandName": "<command-name>",
  "ProbeCommandText": "<command text>",
  "ProbeExitCode": 0,
  "Commands": [],
  "Tools": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `get_target_inventory`

Purpose:

Returns read-only OS, helper, and software inventory for a configured SSH profile.
The inventory includes command-level availability probes for optional helpers and baseline OS tools such as `python3`, `php`, `node`, `systemctl`, `journalctl`, `findmnt`, `ss`, and `ip`.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "get_target_inventory",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.
For direct writes, the provider passes the Python program as a Base64 argument to a fixed loader and reserves standard input for content only. It writes to a same-directory temporary file, flushes the file, atomically replaces the target, and flushes the directory. A failed write does not truncate the existing target.
The detected inventory is an execution-time result. KelpieMCPServer does not persist the detected commands into the SSH profile file; clients should refresh this tool when they need current target state.

Successful inventory probes are cached in MCP server memory for 60 seconds. Connection failures, timeouts, cancellation, and invalid probe responses are not cached. `profile_reload` clears the cache. Authorization is evaluated on every call, including cache hits.

Return value:

- Return type: `TargetInventoryResult`.
- `Cached` is `true` when the result came from the process-local cache; `CheckedAt` is the UTC probe time.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "Profile": "vps01",
  "Os": "<value>",
  "Helpers": [],
  "Software": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

### SSH diagnostics

Run allow-listed read-oriented diagnostics over SSH.

Tools in this group:

- [`ssh_get_system_info`](#ssh_get_system_info)
- [`ssh_get_os_release`](#ssh_get_os_release)
- [`ssh_get_uptime`](#ssh_get_uptime)
- [`ssh_get_disk_usage`](#ssh_get_disk_usage)
- [`ssh_get_memory_usage`](#ssh_get_memory_usage)
- [`ssh_get_process_summary`](#ssh_get_process_summary)
- [`ssh_get_inode_usage`](#ssh_get_inode_usage)
- [`ssh_get_mounts`](#ssh_get_mounts)
- [`ssh_get_network_addresses`](#ssh_get_network_addresses)
- [`ssh_get_routes`](#ssh_get_routes)
- [`ssh_get_dns_config`](#ssh_get_dns_config)
- [`ssh_check_http_local`](#ssh_check_http_local)
- [`ssh_check_tcp_connect_local`](#ssh_check_tcp_connect_local)
- [`ssh_get_listening_ports`](#ssh_get_listening_ports)
- [`ssh_get_failed_services`](#ssh_get_failed_services)
- [`ssh_get_journal_recent`](#ssh_get_journal_recent)
- [`ssh_tail_log`](#ssh_tail_log)

#### `ssh_get_system_info`

Purpose:

Runs the allowed get_system_info command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_system_info",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_system_info",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_os_release`

Purpose:

Runs the allowed get_os_release command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_os_release",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_os_release",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_uptime`

Purpose:

Runs the allowed get_uptime command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_uptime",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_uptime",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_disk_usage`

Purpose:

Runs the allowed get_disk_usage command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_disk_usage",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_disk_usage",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_memory_usage`

Purpose:

Runs the allowed get_memory_usage command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_memory_usage",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_memory_usage",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_process_summary`

Purpose:

Runs the allowed get_process_summary command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.
- `sortBy`: Tool-specific argument of type `string` defined by the MCP schema.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_get_process_summary",
  "arguments": {
    "profileName": "vps01",
    "sortBy": "<value>",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_process_summary",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_inode_usage`

Purpose:

Runs the allowed get_inode_usage command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_inode_usage",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_inode_usage",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_mounts`

Purpose:

Runs the allowed get_mounts command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_mounts",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_mounts",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_network_addresses`

Purpose:

Runs the allowed get_network_addresses command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_network_addresses",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_network_addresses",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_routes`

Purpose:

Runs the allowed get_routes command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_routes",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_routes",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_dns_config`

Purpose:

Runs the allowed get_dns_config command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_dns_config",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_dns_config",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_check_http_local`

Purpose:

Checks an HTTP response from 127.0.0.1 on a configured SSH profile with a validated port.

Input arguments:

- `profileName`: SSH profile name.
- `port`: TCP or UDP port number.

`tools/call` params sample:

```json
{
  "name": "ssh_check_http_local",
  "arguments": {
    "profileName": "vps01",
    "port": 443
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_check_http_local",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_check_tcp_connect_local`

Purpose:

Checks TCP connectivity to 127.0.0.1 on a configured SSH profile with a validated port.

Input arguments:

- `profileName`: SSH profile name.
- `port`: TCP or UDP port number.

`tools/call` params sample:

```json
{
  "name": "ssh_check_tcp_connect_local",
  "arguments": {
    "profileName": "vps01",
    "port": 443
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_check_tcp_connect_local",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_listening_ports`

Purpose:

Runs the allowed get_listening_ports command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_listening_ports",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_listening_ports",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_failed_services`

Purpose:

Runs the allowed get_failed_services command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_get_failed_services",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_failed_services",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_get_journal_recent`

Purpose:

Runs the allowed get_journal_recent command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.
- `lines`: Maximum number of log or terminal lines to return.

`tools/call` params sample:

```json
{
  "name": "ssh_get_journal_recent",
  "arguments": {
    "profileName": "vps01",
    "lines": 120
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_get_journal_recent",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_tail_log`

Purpose:

Runs the allowed tail_log command against a configured SSH profile for one systemd service.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.
- `lines`: Maximum number of log or terminal lines to return.

`tools/call` params sample:

```json
{
  "name": "ssh_tail_log",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "lines": 120
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_tail_log",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

### Cron, certificate, user, firewall, backup, and audit checks

Inspect or change sensitive server-maintenance state through bounded checks and confirmation-gated operations.

Tools in this group:

- [`ssh_cron_list`](#ssh_cron_list)
- [`ssh_cron_validate`](#ssh_cron_validate)
- [`ssh_cron_check_write`](#ssh_cron_check_write)
- [`ssh_cron_write`](#ssh_cron_write)
- [`ssh_cron_remove`](#ssh_cron_remove)
- [`ssh_cron_rollback`](#ssh_cron_rollback)
- [`ssh_cert_inspect`](#ssh_cert_inspect)
- [`ssh_cert_expiry_check`](#ssh_cert_expiry_check)
- [`ssh_user_list`](#ssh_user_list)
- [`ssh_user_info`](#ssh_user_info)
- [`ssh_group_list`](#ssh_group_list)
- [`ssh_group_info`](#ssh_group_info)
- [`ssh_sudoers_check`](#ssh_sudoers_check)
- [`ssh_user_usage_check`](#ssh_user_usage_check)
- [`ssh_user_check_group_change`](#ssh_user_check_group_change)
- [`ssh_user_apply_group_change`](#ssh_user_apply_group_change)
- [`ssh_user_rollback_group_change`](#ssh_user_rollback_group_change)
- [`ssh_user_check_permission_change`](#ssh_user_check_permission_change)
- [`ssh_user_apply_permission_change`](#ssh_user_apply_permission_change)
- [`ssh_user_rollback_permission_change`](#ssh_user_rollback_permission_change)
- [`ssh_user_file_ownership_check`](#ssh_user_file_ownership_check)
- [`ssh_user_service_usage_check`](#ssh_user_service_usage_check)
- [`ssh_service_residual_config_check`](#ssh_service_residual_config_check)
- [`ssh_support_report_collect`](#ssh_support_report_collect)
- [`ssh_firewall_status`](#ssh_firewall_status)
- [`ssh_firewall_check_rule`](#ssh_firewall_check_rule)
- [`ssh_firewall_apply_rule`](#ssh_firewall_apply_rule)
- [`ssh_backup_plan_check`](#ssh_backup_plan_check)
- [`ssh_backup_run`](#ssh_backup_run)
- [`ssh_backup_verify`](#ssh_backup_verify)
- [`ssh_audit_verify`](#ssh_audit_verify)
- [`ssh_audit_export`](#ssh_audit_export)

#### `ssh_cron_list`

Purpose:

Lists system and current-user cron entries with a bounded result limit, or only the crontab of one named user.

Input arguments:

- `profileName`: SSH profile name.
- `limit`: Maximum number of rows to return.
- `runUser`: Lists only the crontab of this user. It runs through `sudo -n`, so the profile needs a mode that allows sudo. Initial value: none.

`tools/call` params sample:

```json
{
  "name": "ssh_cron_list",
  "arguments": {
    "profileName": "vps01",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- Each `StandardOutput` line is `<source>:<entry>`. An entry managed by Kelpie ends with `# kelpie-managed:<targetType>:<runUser>`, followed by `:<jobName>` unless the job is `default`.

Return value sample:

```json
{
  "CommandName": "ssh_cron_list",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_cron_validate`

Purpose:

Validates a cron expression, run user, command text, and /var/log path without changing cron files.

Input arguments:

- `profileName`: SSH profile name.
- `cronExpression`: Cron expression.
- `runUser`: User account used to run a scheduled task or command.
- `command`: Managed command text or command name accepted by policy.
- `logPath`: Tool-specific argument of type `string` defined by the MCP schema.

`tools/call` params sample:

```json
{
  "name": "ssh_cron_validate",
  "arguments": {
    "profileName": "vps01",
    "cronExpression": "*/15 * * * *",
    "runUser": "deploy",
    "command": "uptime",
    "logPath": "<value>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_cron_validate",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_cron_check_write`

Purpose:

Checks cron write inputs, target, confirmation token, and rollback support without changing cron files.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: `user` for the crontab of `runUser`, or `system` for `/etc/cron.d/kelpie-managed`.
- `runUser`: User that runs the entry.
- `cronExpression`: Cron expression.
- `command`: Managed command text or command name accepted by policy.
- `logPath`: Path under `/var/log` that receives the output of the command.
- `jobName`: Job name that separates entries of the same target and user. Up to 32 characters of `a-z`, `0-9`, `_` and `-`. Initial value: `default`, which is also the entry written before job names existed.

`tools/call` params sample:

```json
{
  "name": "ssh_cron_check_write",
  "arguments": {
    "profileName": "vps01",
    "targetType": "user",
    "runUser": "deploy",
    "cronExpression": "*/15 * * * *",
    "command": "uptime",
    "logPath": "/var/log/kelpie/job.log",
    "jobName": "backup"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- `StandardOutput` holds one `key=value` per line: `targetType`, `target`, `runUser`, `jobName`, `userExists`, `entryExists`, `cronExpression`, `logPath`, `requiresConfirmation`, `confirmation`, `rollbackSupported`. `entryExists=true` means the write would replace an entry; `unknown` means the crontab belongs to another user and was not read.

Return value sample:

```json
{
  "CommandName": "ssh_cron_check_write",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool does not change any crontab or cron file.

#### `ssh_cron_write`

Purpose:

Writes one managed cron entry after explicit confirmation and creates a rollback backup.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: `user` for the crontab of `runUser`, or `system` for `/etc/cron.d/kelpie-managed`.
- `runUser`: User that runs the entry.
- `cronExpression`: Cron expression.
- `command`: Managed command text or command name accepted by policy.
- `logPath`: Path under `/var/log` that receives the output of the command.
- `confirmation`: `cron_write:<targetType>:<runUser>`, followed by `:<jobName>` unless the job is `default`.
- `jobName`: Job name that separates entries of the same target and user. Up to 32 characters of `a-z`, `0-9`, `_` and `-`. Initial value: `default`, which is also the entry written before job names existed.

`tools/call` params sample:

```json
{
  "name": "ssh_cron_write",
  "arguments": {
    "profileName": "vps01",
    "targetType": "user",
    "runUser": "deploy",
    "cronExpression": "*/15 * * * *",
    "command": "uptime",
    "logPath": "/var/log/kelpie/job.log",
    "confirmation": "cron_write:user:deploy:backup",
    "jobName": "backup"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- `StandardOutput` holds one `key=value` per line: `replaced`, `targetType`, `target`, `runUser`, `jobName`, `changed`, `backupPath`, `rollbackConfirmation`, `standardErrorSummary`. A failed change returns `changed=false` and a nonzero `ExitCode`.

Return value sample:

```json
{
  "CommandName": "ssh_cron_write",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Only the entry with the same `targetType`, `runUser` and `jobName` is replaced. Other entries and comments stay as they are.
- When the current crontab cannot be read, nothing is written.
- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_cron_remove`

Purpose:

Removes one managed cron entry after explicit confirmation and creates a rollback backup.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: `user` for the crontab of `runUser`, or `system` for `/etc/cron.d/kelpie-managed`.
- `runUser`: User that runs the entry.
- `confirmation`: `cron_remove:<targetType>:<runUser>`, followed by `:<jobName>` unless the job is `default`.
- `jobName`: Job name that separates entries of the same target and user. Up to 32 characters of `a-z`, `0-9`, `_` and `-`. Initial value: `default`, which is also the entry written before job names existed.

`tools/call` params sample:

```json
{
  "name": "ssh_cron_remove",
  "arguments": {
    "profileName": "vps01",
    "targetType": "user",
    "runUser": "deploy",
    "confirmation": "cron_remove:user:deploy:backup",
    "jobName": "backup"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- `StandardOutput` holds one `key=value` per line: `targetType`, `target`, `runUser`, `jobName`, `entryExists`, `changed`, `backupPath`, `rollbackConfirmation`, `standardErrorSummary`. A missing entry returns `entryExists=false`, `changed=false` and `ExitCode` 2.

Return value sample:

```json
{
  "CommandName": "ssh_cron_remove",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Only this entry is removed. Use `ssh_cron_rollback` with the same `jobName` to restore it.
- To stop a job for a while, remove it and roll it back later.
- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_cron_rollback`

Purpose:

Restores one managed cron entry to its state before its latest write or removal, after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: `user` for the crontab of `runUser`, or `system` for `/etc/cron.d/kelpie-managed`.
- `runUser`: User that runs the entry.
- `confirmation`: `cron_rollback:<targetType>:<runUser>`, followed by `:<jobName>` unless the job is `default`.
- `jobName`: Job name that separates entries of the same target and user. Up to 32 characters of `a-z`, `0-9`, `_` and `-`. Initial value: `default`, which is also the entry written before job names existed.

`tools/call` params sample:

```json
{
  "name": "ssh_cron_rollback",
  "arguments": {
    "profileName": "vps01",
    "targetType": "user",
    "runUser": "deploy",
    "confirmation": "cron_rollback:user:deploy:backup",
    "jobName": "backup"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- `StandardOutput` holds one `key=value` per line: `targetType`, `target`, `runUser`, `jobName`, `backupExists`, `restored`, `standardErrorSummary`.

Return value sample:

```json
{
  "CommandName": "ssh_cron_rollback",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Only this entry changes. If the latest write added it, the rollback removes it. Changes made to other entries after that write are kept.
- One earlier state is kept per entry.
- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_cert_inspect`

Purpose:

Inspects issuer, subject, dates, and SAN for a certificate under approved certificate directories.

Input arguments:

- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.

`tools/call` params sample:

```json
{
  "name": "ssh_cert_inspect",
  "arguments": {
    "profileName": "vps01",
    "path": "/var/www/example/index.html"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_cert_inspect",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_cert_expiry_check`

Purpose:

Checks whether a certificate under approved certificate directories is valid for the requested number of days.

Input arguments:

- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.
- `days`: Tool-specific argument of type `string` defined by the MCP schema.

`tools/call` params sample:

```json
{
  "name": "ssh_cert_expiry_check",
  "arguments": {
    "profileName": "vps01",
    "path": "/var/www/example/index.html",
    "days": "<value>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_cert_expiry_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_user_list`

Purpose:

Lists local users with UID, GID, home directory, and shell using a bounded result limit.

Input arguments:

- `profileName`: SSH profile name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_user_list",
  "arguments": {
    "profileName": "vps01",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_list",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_user_info`

Purpose:

Returns UID, GID, primary group, supplementary groups, home, and shell for one local user.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.

`tools/call` params sample:

```json
{
  "name": "ssh_user_info",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_info",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_group_list`

Purpose:

Lists local groups with GID and member names using a bounded result limit.

Input arguments:

- `profileName`: SSH profile name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_group_list",
  "arguments": {
    "profileName": "vps01",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_group_list",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_group_info`

Purpose:

Returns GID and member names for one local group.

Input arguments:

- `profileName`: SSH profile name.
- `group`: Group name.

`tools/call` params sample:

```json
{
  "name": "ssh_group_info",
  "arguments": {
    "profileName": "vps01",
    "group": "www-data"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_group_info",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_sudoers_check`

Purpose:

Summarizes whether one user or group has sudoers evidence without returning sudoers file content.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: Target category used by the operation.
- `name`: Target name.

`tools/call` params sample:

```json
{
  "name": "ssh_sudoers_check",
  "arguments": {
    "profileName": "vps01",
    "targetType": "service",
    "name": "nginx"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_sudoers_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_user_usage_check`

Purpose:

Checks whether one user or group is referenced by services, cron owners, or common owned paths with bounded output.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: Target category used by the operation.
- `name`: Target name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_user_usage_check",
  "arguments": {
    "profileName": "vps01",
    "targetType": "service",
    "name": "nginx",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_usage_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_user_check_group_change`

Purpose:

Checks a user supplementary group change and returns the diff and confirmation token without applying it.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.
- `groups`: Comma-separated or tool-specific group list.
- `mode`: Three-digit octal mode for permission changes.

`tools/call` params sample:

```json
{
  "name": "ssh_user_check_group_change",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy",
    "groups": "www-data",
    "mode": "755"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_check_group_change",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_user_apply_group_change`

Purpose:

Applies a user supplementary group change after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.
- `groups`: Comma-separated or tool-specific group list.
- `mode`: Three-digit octal mode for permission changes.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_user_apply_group_change",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy",
    "groups": "www-data",
    "mode": "755",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_apply_group_change",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_user_rollback_group_change`

Purpose:

Restores the latest user supplementary group backup after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_user_rollback_group_change",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_rollback_group_change",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_user_check_permission_change`

Purpose:

Checks a user shell, login, or sudo permission change without applying it.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.
- `shell`: Requested login shell.
- `login`: Requested login state: enabled, disabled, or unchanged.
- `sudo`: Requested sudo state.

`tools/call` params sample:

```json
{
  "name": "ssh_user_check_permission_change",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy",
    "shell": "/usr/sbin/nologin",
    "login": "unchanged",
    "sudo": "unchanged"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_check_permission_change",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_user_apply_permission_change`

Purpose:

Applies a user shell, login, or sudo permission change after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.
- `shell`: Requested login shell.
- `login`: Requested login state: enabled, disabled, or unchanged.
- `sudo`: Requested sudo state.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_user_apply_permission_change",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy",
    "shell": "/usr/sbin/nologin",
    "login": "unchanged",
    "sudo": "unchanged",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_apply_permission_change",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_user_rollback_permission_change`

Purpose:

Restores the latest user shell, login, and managed sudo permission backup after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `user`: User account name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_user_rollback_permission_change",
  "arguments": {
    "profileName": "vps01",
    "user": "deploy",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_rollback_permission_change",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_user_file_ownership_check`

Purpose:

Checks whether one user or group owns files under an approved root using a bounded non-following scan.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: Target category used by the operation.
- `name`: Target name.
- `scanRoot`: Root path for a bounded scan.
- `depth`: Maximum scan depth.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_user_file_ownership_check",
  "arguments": {
    "profileName": "vps01",
    "targetType": "service",
    "name": "nginx",
    "scanRoot": "/var/www",
    "depth": 3,
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_file_ownership_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_user_service_usage_check`

Purpose:

Checks systemd User, Group, and SupplementaryGroups references for one user or group.

Input arguments:

- `profileName`: SSH profile name.
- `targetType`: Target category used by the operation.
- `name`: Target name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_user_service_usage_check",
  "arguments": {
    "profileName": "vps01",
    "targetType": "service",
    "name": "nginx",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_user_service_usage_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_service_residual_config_check`

Purpose:

Checks common service unit, config, log, data, and runtime residual paths without reading file contents.

Input arguments:

- `profileName`: SSH profile name.
- `service`: systemd service name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_service_residual_config_check",
  "arguments": {
    "profileName": "vps01",
    "service": "nginx.service",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_residual_config_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_support_report_collect`

Purpose:

Collects a sanitized read-only support report without host names, IP addresses, usernames, or file contents.

Input arguments:

- `profileName`: SSH profile name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_support_report_collect",
  "arguments": {
    "profileName": "vps01",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_support_report_collect",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_firewall_status`

Purpose:

Checks firewalld and ufw availability and status without returning rule bodies.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_firewall_status",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_firewall_status",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_firewall_check_rule`

Purpose:

Checks one firewalld rule change and returns state plus confirmation token without applying it.

Input arguments:

- `profileName`: SSH profile name.
- `action`: Requested action.
- `target`: Operation target.
- `value`: Environment variable value.
- `zone`: Firewall zone.
- `permanent`: Whether the firewall rule should be permanent.

`tools/call` params sample:

```json
{
  "name": "ssh_firewall_check_rule",
  "arguments": {
    "profileName": "vps01",
    "action": "allow",
    "target": "https://127.0.0.1/",
    "value": "production",
    "zone": "public",
    "permanent": false
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_firewall_check_rule",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_firewall_apply_rule`

Purpose:

Applies one firewalld rule change after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `action`: Requested action.
- `target`: Operation target.
- `value`: Environment variable value.
- `zone`: Firewall zone.
- `permanent`: Whether the firewall rule should be permanent.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_firewall_apply_rule",
  "arguments": {
    "profileName": "vps01",
    "action": "allow",
    "target": "https://127.0.0.1/",
    "value": "production",
    "zone": "public",
    "permanent": false,
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_firewall_apply_rule",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_backup_plan_check`

Purpose:

Checks backup scope, estimated file counts, and confirmation token without creating a backup.

Input arguments:

- `profileName`: SSH profile name.
- `scanRoot`: Root path for a bounded scan.
- `depth`: Maximum scan depth.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_backup_plan_check",
  "arguments": {
    "profileName": "vps01",
    "scanRoot": "/var/www",
    "depth": 3,
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_backup_plan_check",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_backup_run`

Purpose:

Creates a bounded provider-approved backup archive after explicit confirmation. `scanRoot` may also be a single file such as `/etc/php-fpm.conf`; a `scanRoot` that is itself a symbolic link is refused and its target is returned. `limitReached=true` means files beyond `limit` were not archived. Only root and the calling account's group can read the archive (`0640`).

Input arguments:

- `profileName`: SSH profile name.
- `scanRoot`: Root path for a bounded scan.
- `depth`: Maximum scan depth.
- `limit`: Maximum number of rows to return.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_backup_run",
  "arguments": {
    "profileName": "vps01",
    "scanRoot": "/var/www",
    "depth": 3,
    "limit": 40,
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_backup_run",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Symbolic links under the scan root are archived as links (not followed) and counted in `symlinksAdded`.
- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_backup_verify`

Purpose:

Verifies whether an approved backup archive exists and can be listed without returning archive entries.

Input arguments:

- `profileName`: SSH profile name.
- `backupPath`: Backup path returned by a previous write operation.

`tools/call` params sample:

```json
{
  "name": "ssh_backup_verify",
  "arguments": {
    "profileName": "vps01",
    "backupPath": "/var/backups/kelpie/example.bak"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_backup_verify",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_audit_verify`

Purpose:

Verifies a Kelpie audit log hash chain without returning log bodies.

Input arguments:

- `profileName`: SSH profile name.
- `logPath`: Tool-specific argument of type `string` defined by the MCP schema.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_audit_verify",
  "arguments": {
    "profileName": "vps01",
    "logPath": "<value>",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_audit_verify",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- KelpieSSH does not write a hash-chained log file itself, so `exists=false` is normal unless another tool creates one. Use `ssh_audit_export` for KelpieSSH records.
- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_audit_export`

Purpose:

Exports Kelpie audit records from the target.

Where audit records are:

- PC side: every tool call, SSH command start and end (exit code, duration) and masked terminal input is in `<install directory>/logs/kelpiemcp.log` on the MCP host.
- Target side: privileged maintenance runs, local RPM installs and helper updates write start and end records to the system journal (`kelpie-audit`, `kelpie-helper-update`). Other privileged commands appear in the journal only as `sudo` entries.

Input arguments:

- `profileName`: SSH profile name.
- `logPath`: `journal` (default) for the newest records in the system journal, or a `.log` file under `/var/log/kelpie` for a sanitized summary of that file. KelpieSSH does not write such a file itself.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_audit_export",
  "arguments": {
    "profileName": "vps01",
    "logPath": "journal",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_audit_export",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- `journal` needs sudo rights and a profile in `Maintenance` or `Expert` mode. Only entries written by root are returned, because any user can write to the journal with the same tag. Records include the operation, target, SHA-256, exit code and SSH user, but not the host name.
- stdout contains `journalAvailable`, `journalPersistent`, `readable`, `record` and `records`. `journalPersistent=false` means the records are lost at reboot.
- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

### Environment

List, read, temporarily set, or persist remote environment variables under profile policy.
If `kelpiemcp env put <profile> <key> <value>` has stored an in-memory MCP server override, KelpieMCPServer applies that override to later command executions for the same profile while the server process is running. Override values are not returned in MCP tool results.

Tools in this group:

- [`get_environment_keys`](#get_environment_keys)
- [`peek_environment_value`](#peek_environment_value)
- [`set_environment_value`](#set_environment_value)
- [`list_persistent_environment_keys`](#list_persistent_environment_keys)
- [`persist_environment_value`](#persist_environment_value)
- [`remove_persistent_environment_value`](#remove_persistent_environment_value)

#### `get_environment_keys`

Purpose:

Lists remote environment variable keys for a configured SSH profile when profile policy allows it.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "get_environment_keys",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "get_environment_keys",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Do not record secrets or raw sensitive values in public documents or logs.

#### `peek_environment_value`

Purpose:

Reads one remote environment variable value only when profile policy allows the key.

Input arguments:

- `profileName`: SSH profile name.
- `key`: Environment variable key.

`tools/call` params sample:

```json
{
  "name": "peek_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "APP_ENV"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "peek_environment_value",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Do not record secrets or raw sensitive values in public documents or logs.

#### `set_environment_value`

Purpose:

Runs one command with one remote environment variable set for that execution only. The value is not persisted.

Input arguments:

- `profileName`: SSH profile name.
- `key`: Environment variable key.
- `value`: Environment variable value.
- `command`: Managed command text or command name accepted by policy.

`tools/call` params sample:

```json
{
  "name": "set_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "APP_ENV",
    "value": "production",
    "command": "uptime"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "set_environment_value",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Do not record secrets or raw sensitive values in public documents or logs.

#### `list_persistent_environment_keys`

Purpose:

Lists environment variable keys persisted in ~/.kelpie/.env when profile policy allows key listing.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "list_persistent_environment_keys",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "list_persistent_environment_keys",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Do not record secrets or raw sensitive values in public documents or logs.

#### `persist_environment_value`

Purpose:

Persists one remote environment variable value in ~/.kelpie/.env when profile policy allows setting the key.

Input arguments:

- `profileName`: SSH profile name.
- `key`: Environment variable key.
- `value`: Environment variable value.

`tools/call` params sample:

```json
{
  "name": "persist_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "APP_ENV",
    "value": "production"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "persist_environment_value",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Do not record secrets or raw sensitive values in public documents or logs.

#### `remove_persistent_environment_value`

Purpose:

Removes one remote environment variable value from ~/.kelpie/.env when profile policy allows setting the key.

Input arguments:

- `profileName`: SSH profile name.
- `key`: Environment variable key.

`tools/call` params sample:

```json
{
  "name": "remove_persistent_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "APP_ENV"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "remove_persistent_environment_value",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

### Generic execution

Run an allow-listed managed operation through policy checks.

Tools in this group:

- [`ssh_run_allowed_command`](#ssh_run_allowed_command)
- [`ssh_run_remote_operation`](#ssh_run_remote_operation)

#### `ssh_run_allowed_command`

Purpose:

Runs one allowed read-only diagnostic command against a configured SSH profile.

Input arguments:

- `commandName`: Allow-listed command name.
- `profileName`: SSH profile name.
- `arguments`: Key-value command arguments.

`tools/call` params sample:

```json
{
  "name": "ssh_run_allowed_command",
  "arguments": {
    "commandName": "get_system_info",
    "profileName": "vps01",
    "arguments": {}
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_run_allowed_command",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_run_remote_operation`

Purpose:

Runs one SSH remote operation from endpoint, credential, policy, operation, and options inputs.

Input arguments:

- `operation`: SshRemoteOperation object containing endpoint, credential, policy, operation, and options.

`tools/call` params sample:

```json
{
  "name": "ssh_run_remote_operation",
  "arguments": {
    "operation": {
      "operation": {
        "commandName": "get_system_info",
        "arguments": {}
      },
      "credential": {
        "userName": "deploy",
        "method": "privateKey"
      },
      "endpoint": {
        "port": 22,
        "host": "example.invalid"
      }
    }
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshRemoteOperationToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "get_system_info",
  "StandardError": "",
  "StandardOutput": "<remote command stdout>",
  "Error": "",
  "ExitCode": 0
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

### Terminal and session cleanup

Manage an interactive SSH terminal session and clear MCP password sessions.

Tools in this group:

- [`ssh_terminal_open`](#ssh_terminal_open)
- [`ssh_terminal_send`](#ssh_terminal_send)
- [`ssh_terminal_snapshot`](#ssh_terminal_snapshot)
- [`ssh_terminal_close`](#ssh_terminal_close)
- [`ssh_connection_close`](#ssh_connection_close)
- [`ssh_logout`](#ssh_logout)

#### `ssh_terminal_open`

Purpose:

Opens an interactive SSH terminal session and returns the initial rendered screen snapshot.

Input arguments:

- `profileName`: SSH profile name.
- `columns`: Terminal width in columns.
- `rows`: Terminal height in rows.
- `pixelWidth`: Terminal render width in pixels.
- `pixelHeight`: Terminal render height in pixels.

`tools/call` params sample:

```json
{
  "name": "ssh_terminal_open",
  "arguments": {
    "profileName": "vps01",
    "columns": 120,
    "rows": 40,
    "pixelWidth": 960,
    "pixelHeight": 640
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshTerminalSnapshotResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ProfileName": "vps01",
  "Rows": 40,
  "Handle": "term-a1b2c3d4e5f6",
  "Text": "<terminal screen text>",
  "Error": "",
  "Connected": true,
  "Columns": 120,
  "Lines": [
    "<terminal screen line>"
  ]
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Persistent terminal sessions can carry remote state; close handles when they are no longer needed.
- A profile with `"Terminal": { "Enabled": false }` is refused. Use such a profile for an account that holds sudo rights.

#### `ssh_terminal_send`

Purpose:

Sends raw input to an interactive SSH terminal session and returns the updated rendered screen snapshot.

Input arguments:

- `handle`: Terminal connection handle returned by ssh_terminal_open.
- `input`: Text to send to the terminal session.

`tools/call` params sample:

```json
{
  "name": "ssh_terminal_send",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6",
    "input": "exit"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshTerminalSnapshotResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ProfileName": "vps01",
  "Rows": 40,
  "Handle": "term-a1b2c3d4e5f6",
  "Text": "<terminal screen text>",
  "Error": "",
  "Connected": true,
  "Columns": 120,
  "Lines": [
    "<terminal screen line>"
  ]
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Persistent terminal sessions can carry remote state; close handles when they are no longer needed.
- Input is checked before sending. Root shells, package install/update/removal, kernel and boot changes, reboot/shutdown and service stop/restart are refused with the error `Terminal input was refused`; use the dedicated operation instead. This is an accident guard, not a security boundary.
- Every input is written to `kelpiemcp.log` after masking secret assignments; input typed at a password or code prompt is recorded only as its length and a hash prefix.

#### `ssh_terminal_snapshot`

Purpose:

Returns the current rendered screen snapshot for an interactive SSH terminal session.

Input arguments:

- `handle`: Terminal connection handle returned by ssh_terminal_open.

`tools/call` params sample:

```json
{
  "name": "ssh_terminal_snapshot",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshTerminalSnapshotResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ProfileName": "vps01",
  "Rows": 40,
  "Handle": "term-a1b2c3d4e5f6",
  "Text": "<terminal screen text>",
  "Error": "",
  "Connected": true,
  "Columns": 120,
  "Lines": [
    "<terminal screen line>"
  ]
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Persistent terminal sessions can carry remote state; close handles when they are no longer needed.

#### `ssh_terminal_close`

Purpose:

Closes an interactive SSH terminal session.

Input arguments:

- `handle`: Terminal connection handle returned by ssh_terminal_open.

`tools/call` params sample:

```json
{
  "name": "ssh_terminal_close",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshTerminalCloseResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "Closed": true,
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Persistent terminal sessions can carry remote state; close handles when they are no longer needed.

#### `ssh_connection_close`

Purpose:

Closes a persistent SSH terminal connection opened by ssh_terminal_open.

Input arguments:

- `handle`: Terminal connection handle returned by ssh_terminal_open.

`tools/call` params sample:

```json
{
  "name": "ssh_connection_close",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshTerminalCloseResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "Closed": true,
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Persistent terminal sessions can carry remote state; close handles when they are no longer needed.

#### `ssh_logout`

Purpose:

Clears the in-memory SSH password session for a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_logout",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshLogoutResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ProfileName": "vps01",
  "LoggedOut": true,
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Clears only the in-memory password session for the specified profile; it does not close existing terminal connections.

### Profile-declared maintenance

Privileged operations whose targets are fixed by the profile's `Maintenance` section (see `PROFILE_GUIDE.md`). Callers only choose among declared names and values. They are meant for a profile whose account holds sudo rights and whose terminal is disabled (ADR-0018), so work that used to be typed after `sudo` in a terminal goes through a check, a confirmation token and an audit record instead.

Tools in this group:

- [`ssh_maintenance_script_check`](#ssh_maintenance_script_check)
- [`ssh_maintenance_script_run`](#ssh_maintenance_script_run)
- [`ssh_database_readonly_count`](#ssh_database_readonly_count)
- [`ssh_database_readonly_integrity_check`](#ssh_database_readonly_integrity_check)
- [`ssh_php_fpm_config_test`](#ssh_php_fpm_config_test)
- [`ssh_rpm_local_inspect`](#ssh_rpm_local_inspect)
- [`ssh_rpm_local_install`](#ssh_rpm_local_install)

Common behaviour:

- Every privileged run copies its input into a root-only directory under `/var/lib/kelpie`, checks the SHA-256 of that copy and uses only the copy, so a file replaced after the check is never run or installed.
- Start and end records are written to the system journal with the tag `kelpie-audit` (`journalctl -t kelpie-audit`) and to `kelpiemcp.log` on the MCP host.
- `ssh_run_allowed_command` refuses these commands.

#### `ssh_maintenance_script_check`

Purpose:

Checks an uploaded script declared in `Maintenance.Scripts` without running it: location, owner, mode, size, interpreter line and SHA-256. Returns the confirmation token for `ssh_maintenance_script_run`.

Input arguments:

- `profileName`: SSH profile name.
- `script`: Script name declared in `Maintenance.Scripts`.
- `file`: File name in the declared directory. Must match the declared `FilePattern`.
- `action`: First argument passed to the script. Must be one of the declared `Actions`.
- `sha256`: Expected lowercase SHA-256 of the uploaded file.

`tools/call` params sample:

```json
{
  "name": "ssh_maintenance_script_check",
  "arguments": {
    "profileName": "vps01-ops",
    "script": "wonderdungeon-prod",
    "file": "update-prod-ee17df7.sh",
    "action": "update",
    "sha256": "<64 lowercase hex characters>"
  }
}
```

Return value:

- `SshToolResult`. stdout contains `exists`, `owner`, `mode`, `size`, `interpreter`, `sha256`, `sha256Matches` and, when the hash matches, `confirmation=maintenance_script_run:<script>:<file>:<action>:<sha256>`.
- Exit code `2` when the file is missing or a symbolic link, `3` when the SHA-256 differs.

#### `ssh_maintenance_script_run`

Purpose:

Runs a declared uploaded script as root with one declared action after explicit confirmation.

Input arguments:

- The same as `ssh_maintenance_script_check`, plus `confirmation`: the exact token returned by the check.

Processing:

The file is copied into `/var/lib/kelpie/maintenance/run.*`, its SHA-256 is checked again, and the copy is run as `<copy> <action>` with the declared directory as the working directory and the declared `TimeoutSeconds` (exit code `124` on timeout, `137` when it had to be killed 30 seconds later), umask `022` and no standard input. The copy is deleted afterwards.

Return value:

- `SshToolResult`. stdout contains `sha256Matches`, `executed`, `exitCode`, `timedOut`, `elapsedSeconds`, `outputBytes`, then the last 60000 bytes of the script's output. The tool's exit code is the script's exit code.

Safety notes:

- The script runs as root. Review the script before uploading it and keep its SHA-256 from your own build.
- The script must not locate other files relative to its own path (`$0`), because the copy is run, not the uploaded file.

#### `ssh_database_readonly_count`

Purpose:

Counts the rows of one table in a database declared in `Maintenance.Databases`, opened with `sqlite3 -readonly` as the declared service user (`sudo -n -u <RunAs>`).

Input arguments:

- `profileName`: SSH profile name.
- `database`: Database name declared in `Maintenance.Databases`.
- `table`: Table name. Must be in the declared `Tables` when that list is set; otherwise any identifier (`^[A-Za-z_][A-Za-z0-9_]{0,63}$`).

Return value:

- `SshToolResult`. stdout contains `database`, `table` and `count`, or `exists=false`, `sqlite3Available=false` or `error`.

#### `ssh_database_readonly_integrity_check`

Purpose:

Runs `PRAGMA integrity_check` on a database declared in `Maintenance.Databases`, opened with `sqlite3 -readonly` as the declared service user. It can take minutes on a large database (limit: 570 seconds).

Input arguments:

- `profileName`: SSH profile name.
- `database`: Database name declared in `Maintenance.Databases`.

Return value:

- `SshToolResult`. stdout contains `database` and `integrity=ok`, or `integrity=failed` with up to 20 problems and exit code 3, or `exists=false`, `sqlite3Available=false` or `error`.

#### `ssh_php_fpm_config_test`

Purpose:

Runs `php-fpm -t` as root with the binary, configuration file and php.ini declared in `Maintenance.ConfigChecks`, to test an installed version before the service is restarted. It does not restart or reload the service. Like any `php-fpm -t`, it may create a missing log file.

Input arguments:

- `profileName`: SSH profile name.
- `check`: Check name declared in `Maintenance.ConfigChecks`.
- `version`: Version that replaces `{version}` in the declared `Executable`, for example `8.5.14`. Omit it when the path has no placeholder.

Return value:

- `SshToolResult`. stdout contains `version`, `testExitCode`, `configValid` and the last 8000 bytes of output. Exit code 4 means the binary, a configuration file or one of their parent directories can be changed by an account other than root; nothing is run then.

#### `ssh_rpm_local_inspect`

Purpose:

Inspects a local RPM file under `Maintenance.LocalPackages.StagingRoots` without changing anything, and returns the confirmation token for `ssh_rpm_local_install`. Available on dnf, yum and zypper profiles.

Input arguments:

- `profileName`: SSH profile name.
- `rpmPath`: Absolute path of the `.rpm` file under a declared staging root.
- `sha256`: Expected lowercase SHA-256 of the RPM file.

Return value:

- `SshToolResult`. stdout contains `sha256Matches`, `name`, `package`, `installed`, `direction` (`install`, `upgrade` or `downgrade`), `fileCount`, the first 40 files, config files, the first 60 requirements, the first 8000 bytes of scriptlets, `installedVerifyExitCode` (`rpm -V` of the installed package), `testExitCode` and `testOutput` (`rpm -U --test`, with `--oldpackage` for a downgrade) and `confirmation=rpm_local_install:<sha256>:<direction>`.
- Refused when the same version is installed, when more than one version of the package is installed, or when the test transaction fails.

#### `ssh_rpm_local_install`

Purpose:

Installs a local RPM after explicit confirmation.

Input arguments:

- `profileName`, `rpmPath`, `sha256`: The same as `ssh_rpm_local_inspect`.
- `direction`: The `direction` reported by the inspection.
- `confirmation`: `rpm_local_install:<sha256>:<direction>`.

Processing:

1. Copies the RPM into a root-only directory and checks its SHA-256 and the direction again.
2. Backs up to `/var/backups/kelpie/rpm/<name>/<UTC time>/` (mode `0700`): the new RPM, the installed package's version, information and scriptlets, and a tar of every file the installed package owns (symbolic links kept as links, with permissions, ACLs, extended attributes and SELinux labels when supported). The install is refused when the backup fails.
3. Runs `rpm -U` (`--oldpackage` for a downgrade) and `rpm -V`.

Return value:

- `SshToolResult`. stdout contains `backupCreated`, `backupDir`, `backupFiles`, `installExitCode`, the rpm output, `installedAfter`, `verifyExitCode` and the first 40 lines of `rpm -V`.

Safety notes:

- Services are not restarted. Restart them afterwards with `ssh_service_restart`.
- To roll back, inspect and install the previous RPM (direction `downgrade`); the file archive in the backup directory is for manual recovery.

### Packages

Inspect packages and run confirmation-gated package operations.

Tools in this group:

- [`ssh_pkg_check_updates`](#ssh_pkg_check_updates)
- [`ssh_pkg_info`](#ssh_pkg_info)
- [`ssh_pkg_search`](#ssh_pkg_search)
- [`ssh_pkg_list_installed`](#ssh_pkg_list_installed)
- [`ssh_pkg_simulate_install`](#ssh_pkg_simulate_install)
- [`ssh_pkg_install`](#ssh_pkg_install)
- [`ssh_pkg_install_confirmed`](#ssh_pkg_install_confirmed)
- [`ssh_pkg_simulate_remove`](#ssh_pkg_simulate_remove)
- [`ssh_pkg_remove`](#ssh_pkg_remove)
- [`ssh_certbot_check_install`](#ssh_certbot_check_install)
- [`ssh_certbot_install`](#ssh_certbot_install)

#### `ssh_pkg_check_updates`

Purpose:

Runs the allowed pkg_check_updates command against a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_check_updates",
  "arguments": {
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_check_updates",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_pkg_info`

Purpose:

Runs the allowed pkg_info command against a configured SSH profile.

Input arguments:

- `package`: Package name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_info",
  "arguments": {
    "package": "nginx",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_info",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_pkg_search`

Purpose:

Runs a limited package search against a configured SSH profile.

Input arguments:

- `query`: Text search query.
- `profileName`: SSH profile name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_search",
  "arguments": {
    "query": "server_name",
    "profileName": "vps01",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_search",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_pkg_list_installed`

Purpose:

Runs a limited installed-package listing against a configured SSH profile.

Input arguments:

- `filter`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_list_installed",
  "arguments": {
    "filter": "<value>",
    "profileName": "vps01",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_list_installed",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_pkg_simulate_install`

Purpose:

Runs the allowed pkg_simulate_install dry-run command against a configured SSH profile.

Input arguments:

- `package`: Package name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_simulate_install",
  "arguments": {
    "package": "nginx",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_simulate_install",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_pkg_install`

Purpose:

Returns a confirmation request for the pkg_install command without executing it.

Input arguments:

- `package`: Package name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_install",
  "arguments": {
    "package": "nginx",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshConfirmationResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_install",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_pkg_install_confirmed`

Purpose:

Runs the allowed pkg_install command after explicit confirmation. The confirmation argument must be pkg_install:<package>.

Input arguments:

- `package`: Package name.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_install_confirmed",
  "arguments": {
    "package": "nginx",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_install_confirmed",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_pkg_simulate_remove`

Purpose:

Runs the allowed pkg_simulate_remove dry-run command against a configured SSH profile.

Input arguments:

- `package`: Package name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_simulate_remove",
  "arguments": {
    "package": "nginx",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_simulate_remove",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_pkg_remove`

Purpose:

Returns a confirmation request for the pkg_remove command without executing it.

Input arguments:

- `package`: Package name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_pkg_remove",
  "arguments": {
    "package": "nginx",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshConfirmationResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_pkg_remove",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_certbot_check_install`

Purpose:

Checks whether Certbot for Let's Encrypt can be installed on the target through the configured package manager. It does not install packages.

Input arguments:

- `profileName`: SSH profile name.
- `refresh`: Optional. Defaults to `false`. When `true`, bypasses the current process-local inventory cache.
- `plugin`: Web server plugin package set. Allowed values are `nginx`, `apache`, and `none`. Defaults to `nginx`.

`tools/call` params sample:

```json
{
  "name": "ssh_certbot_check_install",
  "arguments": {
    "profileName": "vps01",
    "plugin": "nginx"
  }
}
```

Processing:

KelpieMCPServer resolves the SSH profile, validates `plugin`, runs the read-oriented Certbot install check for the profile package manager, and returns package-manager output plus the confirmation token for `ssh_certbot_install`.

Return value:

- Return type: `SshToolResult`.
- `StandardOutput` includes `packageManager`, `plugin`, detected Certbot/web server state, candidate package names, package-manager candidate details, and `confirmation=certbot_install:<plugin>`.
- Error fields contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "certbot_check_install",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "packageManager=apt\nplugin=nginx\ncertbotInstalled=false\nnginxInstalled=true\ncandidatePackages=certbot python3-certbot-nginx\nconfirmation=certbot_install:nginx\n",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Safety notes:

- Read-oriented tool. It does not install Certbot and does not edit web server configuration.
- Use `ssh_certbot_install` only with the exact confirmation token returned by this check.

#### `ssh_certbot_install`

Purpose:

Installs Certbot for Let's Encrypt after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by `ssh_certbot_check_install`.
- `plugin`: Web server plugin package set. Allowed values are `nginx`, `apache`, and `none`. Defaults to `nginx`.

`tools/call` params sample:

```json
{
  "name": "ssh_certbot_install",
  "arguments": {
    "profileName": "vps01",
    "plugin": "nginx",
    "confirmation": "certbot_install:nginx"
  }
}
```

Processing:

KelpieMCPServer validates the confirmation token and plugin, applies package-install and sudo policy checks, and installs only the fixed Certbot package set for the selected plugin.

Return value:

- Return type: `SshToolResult`.
- The returned command name is `certbot_install`.
- Error fields contain validation, policy, connection, or package-manager errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "certbot_install",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<package-manager output>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Safety notes:

- This tool changes package state on the SSH target.
- Empty or mismatched confirmation strings do not run package installation.
- This P1 tool only installs Certbot and the selected package plugin. Certificate issuance, web server editing, reloads, and renewal tests are intentionally separate future commands.

### Services

Inspect and safely manage systemd services.

Tools in this group:

- [`ssh_service_status`](#ssh_service_status)
- [`ssh_service_is_active`](#ssh_service_is_active)
- [`ssh_service_is_enabled`](#ssh_service_is_enabled)
- [`ssh_list_services`](#ssh_list_services)
- [`ssh_service_enable_now`](#ssh_service_enable_now)
- [`ssh_service_reload`](#ssh_service_reload)
- [`ssh_service_restart`](#ssh_service_restart)
- [`ssh_service_stop`](#ssh_service_stop)
- [`ssh_service_disable`](#ssh_service_disable)

#### `ssh_service_status`

Purpose:

Runs systemctl status for one service without changing service state.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_service_status",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "refresh": false
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_status",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_service_is_active`

Purpose:

Runs systemctl is-active for one service without changing service state.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_service_is_active",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_is_active",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_service_is_enabled`

Purpose:

Runs systemctl is-enabled for one service without changing service state.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "ssh_service_is_enabled",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_is_enabled",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_list_services`

Purpose:

Lists systemd service units with a validated state filter and line limit.

Input arguments:

- `profileName`: SSH profile name.
- `state`: Tool-specific argument of type `string` defined by the MCP schema.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "ssh_list_services",
  "arguments": {
    "profileName": "vps01",
    "state": "<value>",
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_list_services",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_service_enable_now`

Purpose:

Runs systemctl enable --now for one service after explicit confirmation.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_service_enable_now",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_enable_now",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_service_reload`

Purpose:

Runs systemctl reload for one service after explicit confirmation.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_service_reload",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_reload",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_service_restart`

Purpose:

Runs systemctl restart for one service after explicit confirmation.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_service_restart",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_restart",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_service_stop`

Purpose:

Runs systemctl stop for one service after explicit confirmation.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_service_stop",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_stop",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `ssh_service_disable`

Purpose:

Runs systemctl disable for one service after explicit confirmation.

Input arguments:

- `service`: systemd service name.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "ssh_service_disable",
  "arguments": {
    "service": "nginx.service",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `SshToolResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "CommandName": "ssh_service_disable",
  "Host": "example.invalid",
  "ExitCode": 0,
  "StandardOutput": "<remote command stdout>",
  "ProfileName": "vps01",
  "Port": 22,
  "CommandText": "<allow-listed command text>",
  "TimedOut": false,
  "StandardError": "",
  "UserName": "deploy",
  "Error": ""
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

### Service config/logs

Operate on provider-approved service configuration files and logs.

Tools in this group:

- [`service_config_paths`](#service_config_paths)
- [`service_config_file_check_read`](#service_config_file_check_read)
- [`service_config_file_read`](#service_config_file_read)
- [`service_config_file_check_write`](#service_config_file_check_write)
- [`service_config_file_write`](#service_config_file_write)
- [`service_config_file_rollback`](#service_config_file_rollback)
- [`service_config_file_commit`](#service_config_file_commit)
- [`service_config_test`](#service_config_test)
- [`ssh_service_config_nginx_enable_php`](#ssh_service_config_nginx_enable_php)
- [`service_logfile_read`](#service_logfile_read)

#### `service_config_paths`

Purpose:

Returns configuration file paths for a supported service on a configured SSH profile.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.

`tools/call` params sample:

```json
{
  "name": "service_config_paths",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigPathsResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "MainConfig": "/path/example",
  "ConfigFiles": [],
  "IncludePatterns": [],
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `service_config_file_check_read`

For nginx, this check uses a fixed Python-free bounded reader. See [Nginx configuration reading](docs/NGINX_CONFIG_READ.md) for required utilities, path checks, truncation and errors.

Purpose:

Checks whether one provider-approved configuration file can be read without returning its content.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.

`tools/call` params sample:

```json
{
  "name": "service_config_file_check_read",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "path": "/var/www/example/index.html"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileAccessCheckResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "CanRead": true,
  "CanWrite": true,
  "RequiresConfirmation": true,
  "Confirmation": "<value>",
  "Method": "<value>",
  "TargetKey": "<value>",
  "Encoding": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `service_config_file_read`

For nginx, this operation uses a fixed Python-free bounded reader. See [Nginx configuration reading](docs/NGINX_CONFIG_READ.md) for required utilities, path checks, truncation and errors.

Purpose:

Reads one provider-approved configuration file for a supported service on a configured SSH profile.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.

`tools/call` params sample:

```json
{
  "name": "service_config_file_read",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "path": "/var/www/example/index.html"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileReadResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "Content": "<output text>",
  "Encoding": "<value>",
  "Truncated": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `service_config_file_check_write`

Purpose:

Checks whether one provider-limited configuration edit can be written without applying changes.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.
- `targetKey`: Configured target key.
- `method`: HTTP method or operation method.
- `targetValue`: Tool-specific argument of type `string?` defined by the MCP schema.

`tools/call` params sample:

```json
{
  "name": "service_config_file_check_write",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "path": "/var/www/example/index.html",
    "targetKey": "main",
    "method": "GET",
    "targetValue": "<value>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileAccessCheckResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "CanRead": true,
  "CanWrite": true,
  "RequiresConfirmation": true,
  "Confirmation": "<value>",
  "Method": "<value>",
  "TargetKey": "<value>",
  "Encoding": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `service_config_file_write`

Purpose:

Applies one provider-limited configuration edit after explicit confirmation.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.
- `targetKey`: Configured target key.
- `method`: HTTP method or operation method.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.
- `targetValue`: Tool-specific argument of type `string?` defined by the MCP schema.

`tools/call` params sample:

```json
{
  "name": "service_config_file_write",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "path": "/var/www/example/index.html",
    "targetKey": "main",
    "method": "GET",
    "confirmation": "<confirmation-token-from-check-result>",
    "targetValue": "<value>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileWriteResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "Encoding": "<value>",
  "BytesWritten": 0,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `service_config_file_rollback`

Purpose:

Restores one provider-approved configuration file from its Kelpie backup after explicit confirmation.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "service_config_file_rollback",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "path": "/var/www/example/index.html",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileBackupActionResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "BackupPath": "/path/example",
  "Changed": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `service_config_file_commit`

Purpose:

Commits one provider-approved configuration file edit by removing its Kelpie backup after explicit confirmation.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `path`: Target path validated by the tool policy or provider.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "service_config_file_commit",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "path": "/var/www/example/index.html",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileBackupActionResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "BackupPath": "/path/example",
  "Changed": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `service_config_test`

Purpose:

Tests provider-managed configuration files for a supported service after explicit confirmation.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "service_config_test",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceConfigFileTestResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "TestCommand": "<command text>",
  "ExitCode": 0,
  "StandardOutput": "<output text>",
  "StandardError": "",
  "Stdout": null,
  "Stderr": null,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `ssh_service_config_nginx_enable_php`

Purpose:

Enables fixed-template Nginx PHP-FPM routing for one provider-approved site configuration.

Input arguments:

- `profileName`: SSH profile name.
- `socketPath`: PHP-FPM Unix socket path. Allowed pattern is a safe absolute socket path under `/run` or `/var/run`, such as `/run/php/php8.3-fpm.sock`.
- `confirmation`: `ssh_service_config_nginx_enable_php:<siteKey>:<socketPath>:<extension>`.
- `siteKey`: Provider-resolved site key. Default is `default`.
- `extension`: Dot-prefixed extension to route. Default is `.php`.

`tools/call` params sample:

```json
{
  "name": "ssh_service_config_nginx_enable_php",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "socketPath": "/run/php/php8.3-fpm.sock",
    "extension": ".php",
    "confirmation": "ssh_service_config_nginx_enable_php:default:/run/php/php8.3-fpm.sock:.php"
  }
}
```

Processing:

Kelpie resolves the Nginx site key to a provider-approved site include file such as `/etc/nginx/conf.d/<site>.conf` or `/etc/nginx/sites-enabled/<site>`. It does not choose module include files such as `/etc/nginx/modules-enabled/*.conf` as PHP site targets.

Provider requests use the six fixed commands and structured standard input described in [Nginx transaction helper](docs/NGINX_HELPER.md). The helper independently checks its root-owned policy, caller UID, precondition hashes and transaction identity.

Kelpie reads the target file and applies only the fixed PHP-FPM template. If the target site file does not exist, Kelpie creates a minimal fixed server block and then applies the same template:

```nginx
listen 80 default_server;
index index.php ...

location ~ \.php$ {
    include snippets/fastcgi-php.conf;
    fastcgi_pass unix:/run/php/php8.3-fpm.sock;
}
```

The tool does not accept arbitrary Nginx blocks, `proxy_pass`, `root`, or `alias` values. One durable helper transaction binds the configuration change and conflicting port-80 default-site symlink removals. Original link targets are recorded in the private transaction journal, outside the Nginx include directories. Only approved symlinks are removed; their target files are preserved. After applying, Kelpie runs `nginx -t`, then commits on success or restores both file and links on failure. Unrelated edits cause a conflict instead of being overwritten. Reloading remains a separate `ssh_service_reload` operation.

Return value:

- Return type: `NginxPhpEnableResult`.
- `Changed` is `false` only when neither the fixed template nor conflicting site links need a change. A complete no-op skips `nginx -t`.
- `Tested` is `true` only after `nginx -t` was executed.
- `RolledBack` is `true` when the tool wrote a change and then restored it after `nginx -t` failed.
- `Committed` is `true` when `nginx -t` passed and the generated backup was removed.
- `Warnings` can include a sanitized count of conflicting Nginx `default_server` site links disabled by the tool.
- Error fields are empty on success and contain validation, policy, connection, test, rollback, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "nginx",
  "DisplayName": "Nginx",
  "SiteKey": "default",
  "Path": "/etc/nginx/conf.d/default.conf",
  "SocketPath": "/run/php/php8.3-fpm.sock",
  "Extension": ".php",
  "Changed": true,
  "Tested": true,
  "RolledBack": false,
  "Committed": true,
  "BytesWritten": 512,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote service configuration files.
- It uses a fixed template and rejects arbitrary configuration blocks.
- It edits only provider-approved Nginx site configuration files and can create the resolved site file when it is absent.
- It may disable conflicting `/etc/nginx/sites-enabled` symlinks that would otherwise keep the stock `default_server` ahead of the generated PHP site. Disabled symlink targets are recorded outside the `sites-enabled/*` include glob for rollback.
- `nginx -t` must pass. On failure, Kelpie attempts rollback before returning.
- This tool does not reload Nginx. Call `ssh_service_reload` separately after reviewing the result.

#### `service_logfile_read`

Purpose:

Reads one provider-approved log file for a supported service on a configured SSH profile.

Input arguments:

- `serviceKey`: Tool-specific argument of type `string` defined by the MCP schema.
- `profileName`: SSH profile name.
- `logKey`: Configured log key.
- `sinceMinutes`: Tool-specific argument of type `int?` defined by the MCP schema.
- `lines`: Maximum number of log or terminal lines to return.

`tools/call` params sample:

```json
{
  "name": "service_logfile_read",
  "arguments": {
    "serviceKey": "<value>",
    "profileName": "vps01",
    "logKey": "access",
    "sinceMinutes": "<value>",
    "lines": 120
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `ServiceLogfileReadResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "ServiceKey": "default",
  "DisplayName": "<display name>",
  "LogKey": "default",
  "Path": "/path/example",
  "Content": "<output text>",
  "Encoding": "<value>",
  "Truncated": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

### Web files

Operate on provider-approved web roots.

Tools in this group:

- [`web_file_list`](#web_file_list)
- [`web_file_search_name`](#web_file_search_name)
- [`web_file_search_text`](#web_file_search_text)
- [`web_file_stat`](#web_file_stat)
- [`web_file_hash`](#web_file_hash)
- [`web_file_check_write`](#web_file_check_write)
- [`web_secret_file_check_write`](#web_secret_file_check_write)
- [`web_file_check_permissions`](#web_file_check_permissions)
- [`web_file_read`](#web_file_read)
- [`web_file_head`](#web_file_head)
- [`web_file_tail`](#web_file_tail)
- [`web_file_write`](#web_file_write)
- [`web_secret_file_write`](#web_secret_file_write)
- [`web_change_owner`](#web_change_owner)
- [`web_change_owner_recursive`](#web_change_owner_recursive)
- [`web_change_mode`](#web_change_mode)
- [`web_change_mode_recursive`](#web_change_mode_recursive)

#### `web_file_list`

Purpose:

Lists provider-approved web files and directories on a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `maxDepth`: Maximum traversal depth.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "web_file_list",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "maxDepth": 3,
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileListResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "Entries": [],
  "Truncated": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_search_name`

Purpose:

Searches provider-approved web file and directory names with a restricted glob pattern.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `pattern`: Search pattern or glob accepted by the tool.
- `path`: Target path validated by the tool policy or provider.
- `maxDepth`: Maximum traversal depth.
- `limit`: Maximum number of rows to return.

`tools/call` params sample:

```json
{
  "name": "web_file_search_name",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "pattern": "*.conf",
    "path": "/var/www/example/index.html",
    "maxDepth": 3,
    "limit": 40
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileListResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "Entries": [],
  "Truncated": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_search_text`

Purpose:

Searches readable provider-approved web text files with bounded file size and result limits.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `query`: Text search query.
- `path`: Target path validated by the tool policy or provider.
- `maxDepth`: Maximum traversal depth.
- `limit`: Maximum number of rows to return.
- `maxFileBytes`: Tool-specific argument of type `int` defined by the MCP schema.

`tools/call` params sample:

```json
{
  "name": "web_file_search_text",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "query": "server_name",
    "path": "/var/www/example/index.html",
    "maxDepth": 3,
    "limit": 40,
    "maxFileBytes": "<value>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicTextSearchResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Query": "<value>",
  "Exists": true,
  "Matches": [],
  "Truncated": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_stat`

Purpose:

Returns metadata for one provider-approved web public path on a configured SSH profile.

The fixed reader uses system utilities without Python; see [metadata requirements and behavior](docs/WEB_FILE_STAT.md).

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.

`tools/call` params sample:

```json
{
  "name": "web_file_stat",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileStatResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "Type": "<value>",
  "Size": 0,
  "Mode": "<value>",
  "Owner": "<value>",
  "Group": "<value>",
  "LastModified": "<value>",
  "IsSymlink": true,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_hash`

Purpose:

Returns a metadata-only SHA-256 for one readable provider-approved regular file. File content is never returned.

Input arguments:

- `profileName`: Trusted SSH profile name.
- `siteKey`: Configured `WebPublicSites` key.
- `path`: Site-relative path beginning with `/`.
- `algorithm`: Optional algorithm. The default and only supported value is `sha256`.

`tools/call` params sample:

```json
{
  "name": "web_file_hash",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/index.html",
    "algorithm": "sha256"
  }
}
```

Processing:

Kelpie verifies profile trust, site configuration, `AllowedFiles` read access, content-type read access, and `MaxReadBytes`. A dedicated provider command opens the target without following symlinks, hashes it as a bounded stream, and verifies device, inode, size, and modification time before and after reading. The MCP server validates the provider JSON, path, size, algorithm, and lowercase 64-character hash before returning success.
`MaxReadBytes` must be a positive Int32 value from `1` through `2147483647`; nine- and ten-digit values in that range are passed to the provider without truncation.

Return value:

- Return type: `WebPublicFileHashResult`.
- Success includes `profileName`, `siteKey`, normalized `path`, `resolvedPath`, `algorithm`, `hash`, `size`, `owner`, `group`, `mode`, `isSymlink=false`, `warnings`, and `error=null`.
- Stable errors include `profile-not-trusted`, `site-not-found`, `invalid-path`, `path-outside-root`, `file-not-allowed`, `file-not-found`, `file-type-not-supported`, `file-too-large`, `algorithm-not-supported`, `remote-timeout`, `remote-read-failed`, `file-changed-during-read`, and `invalid-provider-response`.
- SSH disconnects and connection failures are converted to `remote-read-failed`; timeout and cancellation are converted to `remote-timeout` without exposing exception text.

Return value sample:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/index.html",
  "resolvedPath": "/var/www/html/index.html",
  "algorithm": "sha256",
  "hash": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
  "size": 128,
  "owner": "nginx",
  "group": "nginx",
  "mode": "644",
  "isSymlink": false,
  "warnings": [],
  "error": null
}
```

Safety notes:

- Requires read permission; write-only rules do not grant hash access.
- Rejects traversal, paths outside the site root, symlinks, directories, devices, sockets, oversized files, and files changed during reading.
- File content, Base64 content, standard input, raw command text, and raw provider output are not returned or written to normal or audit logs.
- The internal provider command cannot be called through `ssh_run_allowed_command`.

#### `web_file_check_write`

Purpose:

Checks whether one provider-approved web file can be written without applying changes.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `contentType`: Content type metadata for written content.
- `usePrivilegedHelper`: When true, requires both the normal profile decision and approval from the root-owned managed helper policy. A missing site root, an unmatched exact or directory-glob entry, or insufficient `Create` access returns `canWrite: false`; the check never falls back to the normal write permission alone.

`tools/call` params sample:

```json
{
  "name": "web_file_check_write",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "contentType": "text/html"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileWriteCheckResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- When `CanWrite` is false, `ReasonCode` and `Guidance` describe the missing policy, extension, content-type, or remote filesystem permission so AI clients can explain the failure.
- Managed preflight reports `CreateAllowed`, `PrivilegedAtomicUpdate`, `PreservesPermissions`, `BackupAvailable`, `RollbackAvailable`, `ExpectedSha256Supported`, and `PostWriteSha256Supported`.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "CanWrite": true,
  "RequiresConfirmation": true,
  "Confirmation": "<value>",
  "ContentType": "<output text>",
  "Reason": "<value>",
  "ReasonCode": null,
  "Guidance": null,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `web_secret_file_check_write`

Purpose:

Checks whether one explicitly allowed web secret file can be written from a server-side secret reference without exposing the secret value.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Absolute site-relative secret file path such as `/.env`.
- `secretName`: Secret reference previously stored with `kelpiemcp secret put`.
- `contentType`: Optional content type metadata. Defaults to `text/plain`.
- `owner`: Optional owner or owner:group spec to apply during the write.
- `mode`: Optional three-digit octal mode to apply during the write.

`tools/call` params sample:

```json
{
  "name": "web_secret_file_check_write",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/.env",
    "secretName": "prod-web-env"
  }
}
```

Processing:

KelpieMCPServer verifies that the secret reference exists, resolves the SSH profile, requires an explicitly writable `AllowedFiles` rule for the target secret file, validates any requested owner or mode, runs the bounded write check, and returns a confirmation token for `web_secret_file_write`.

Return value:

- Return type: `WebPublicFileWriteCheckResult`.
- `Confirmation` has the form `web_secret_file_write:<siteKey>:<path>:<secretName>` when `CanWrite` is true.
- If `owner` or `mode` is specified, the confirmation token includes the same permission suffix as `web_file_write`: `:<owner>:<mode>`, with an empty field for omitted owner or mode.
- The secret value, preview, hash, and diff are never returned.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/.env",
  "ResolvedPath": "/var/www/html/.env",
  "Exists": false,
  "CanWrite": true,
  "RequiresConfirmation": true,
  "Confirmation": "web_secret_file_write:default:/.env:prod-web-env",
  "ContentType": "text/plain",
  "Reason": null,
  "Warnings": []
}
```

Safety notes:

- Call `kelpiemcp secret put` before this tool.
- Secret file writes require a writable `AllowedFiles` rule such as `.env*`.
- Do not pass secret content directly as an MCP argument.

#### `web_file_check_permissions`

Purpose:

Checks whether one provider-approved web public path is eligible for owner/group or mode changes without applying changes.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `owner`: Owner account name.
- `group`: Group name.
- `mode`: Three-digit octal mode for permission changes.
- `expectedSha256`: Optional lowercase SHA-256 precondition for the existing file.
- `createBackup`: Creates `<path>.kelpiebakup` before replacement when the target exists.
- `preservePermissions`: Preserves the existing uid, gid, and mode; an allowed missing file is created as root-owned mode `0644`.
- `recursive`: Tool-specific argument of type `bool` defined by the MCP schema.

`tools/call` params sample:

```json
{
  "name": "web_file_check_permissions",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "owner": "www-data",
    "group": "www-data",
    "mode": "755",
    "recursive": "<value>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicPermissionCheckResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "Type": "<value>",
  "CurrentOwner": "<value>",
  "CurrentGroup": "<value>",
  "CurrentMode": "<value>",
  "CanChangeOwner": true,
  "CanChangeMode": true,
  "OwnerConfirmation": "<value>",
  "ModeConfirmation": "<value>",
  "Reason": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_read`

The full-file reader uses compatible GNU utilities without Python; see [read requirements and behavior](docs/WEB_FILE_READ.md).

Purpose:

Reads one provider-approved web file on a configured SSH profile.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.

`tools/call` params sample:

```json
{
  "name": "web_file_read",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileReadResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "ContentBase64": "<output text>",
  "Encoding": "<value>",
  "ContentType": "<output text>",
  "Size": 0,
  "LastModified": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_head`

The fixed byte reader and host line selection do not require Python; see [slice behavior and requirements](docs/WEB_FILE_SLICE.md).

Purpose:

Reads the beginning of one provider-approved web file with bounded bytes and lines.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `maxBytes`: Maximum number of bytes to read.
- `maxLines`: Maximum number of lines to read.

`tools/call` params sample:

```json
{
  "name": "web_file_head",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "maxBytes": 4096,
    "maxLines": 80
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileReadResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "ContentBase64": "<output text>",
  "Encoding": "<value>",
  "ContentType": "<output text>",
  "Size": 0,
  "LastModified": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_tail`

The fixed byte reader and host line selection do not require Python; see [slice behavior and requirements](docs/WEB_FILE_SLICE.md).

Purpose:

Reads the end of one provider-approved web file with bounded bytes and lines.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `maxBytes`: Maximum number of bytes to read.
- `maxLines`: Maximum number of lines to read.

`tools/call` params sample:

```json
{
  "name": "web_file_tail",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "maxBytes": 4096,
    "maxLines": 80
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileReadResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Exists": true,
  "ContentBase64": "<output text>",
  "Encoding": "<value>",
  "ContentType": "<output text>",
  "Size": 0,
  "LastModified": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- Read-oriented tool. Do not include real host names, user names, secrets, or customer data in committed examples.

#### `web_file_write`

Purpose:

Writes one provider-approved web file after explicit confirmation, optionally applying owner[:group] and/or mode atomically through the sudo helper.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `contentBase64`: Base64-encoded replacement content.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.
- `encoding`: Text encoding label.
- `contentType`: Content type metadata for written content.
- `owner`: Owner account name.
- `mode`: Three-digit octal mode for permission changes.

`tools/call` params sample:

```json
{
  "name": "web_file_write",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "contentBase64": "PGgxPkhlbGxvIEtlbHBpZTwvaDE+Cg==",
    "confirmation": "<confirmation-token-from-check-result>",
    "encoding": "utf-8",
    "contentType": "text/html",
    "owner": "www-data",
    "mode": "755"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicFileWriteResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.
- When a write is rejected, `ReasonCode` and `Guidance` describe the missing policy, extension, content-type, or remote filesystem permission so AI clients can explain the failure.
- Provider failures use stable safe reason codes: `InvalidContentBase64`, `MaxWriteBytesExceeded`, `InvalidPath`, `PathOutsideRoot`, `ParentDirectoryNotFound`, `SymlinkRejected`, `FileTypeNotSupported`, `RemoteFileSystemPermissionDenied`, `RemoteWriteFailed`, or `InvalidProviderResponse`. Provider stderr and Python exception text are not returned.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Written": true,
  "Created": true,
  "Overwritten": true,
  "ContentType": "<output text>",
  "Size": 0,
  "ReasonCode": null,
  "Guidance": null,
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.
- Executable web extensions such as `.php` remain denied by default. They are writable only when the target profile site explicitly lists the extension in `WritableExecutableExtensions`.
- `WritableExecutableExtensions` bypasses the executable extension write block and the `AllowedExtensions` shortage for that write only. Traversal checks, dotfile and secret-file denial, size limits, and content type rules still apply.
- Managed writes, rollback, and commit require an exact entry in the root-owned `/etc/kelpie/web-permission-helper-policy.json`. `Update` permits existing-file replacement only; `Create` also permits creation at that exact path.
- Managed replacement and backup creation use temporary files in the target directory followed by same-filesystem atomic rename. Symlinks and paths outside the resolved site root are rejected.
- Backups preserve the original content, owner, group, and mode even when the replacement requests different permissions. `web_file_rollback` restores that original state only when the current file matches `expectedSha256`. `web_file_commit` removes the backup after deployment verification. Both require their exact confirmation token.

#### `web_file_write_from_local`

Purpose:

Reads a local regular file inside the KelpieMCPServer process, verifies its required SHA-256, and transfers it to a provider-approved web path without placing the file body or Base64 text in the MCP request or response.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `localPath`: Absolute or process-relative local source file path.
- `remotePath`: Absolute site-relative destination path.
- `expectedSha256`: Required 64-character hexadecimal SHA-256 of the local source bytes.
- `confirmation`: Exact token returned by an otherwise valid call with an empty or incorrect confirmation.
- `contentType`: Optional MIME content type.
- `owner`: Optional `owner[:group]`.
- `mode`: Optional three-digit octal mode.
- `atomic`: Must be `true`; the destination is replaced through the existing atomic web write provider.
- `preservePermissions`: Optional, default `false`. When `true`, the helper keeps the owner, group, and mode of the existing destination, including a root-owned file. It cannot be combined with `owner` or `mode`; such a call is rejected before SSH execution.

`tools/call` params sample:

```json
{
  "name": "web_file_write_from_local",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "localPath": "C:\\deploy\\packages\\example-package.bin",
    "remotePath": "/products/example-package.bin",
    "expectedSha256": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
    "contentType": "application/octet-stream",
    "owner": "deploy:deploy",
    "mode": "644",
    "atomic": true,
    "confirmation": "<token-returned-after-local-preflight>"
  }
}
```

Processing:

The tool rejects missing files, local reparse points, files larger than 256 MiB (268,435,456 bytes), invalid hashes, hash mismatches, and `atomic: false` before SSH execution. A preflight call streams and hashes the local file before returning the content-bound confirmation token. A confirmed call repeats those checks, then incrementally Base64-encodes the verified file into the bounded SSH standard-input channel. The remote permission helper incrementally decodes into a uniquely named temporary file in the destination directory, verifies the transferred SHA-256, applies the requested owner and mode, and atomically replaces the destination only after every check succeeds.

Return value:

- Return type: `WebPublicFileWriteResult`.
- The result contains destination metadata only. It does not include local bytes, Base64 content, a preview, or a diff.
- Remote path, content-type, executable-extension, secret-file, size, permission-helper, and site-root policies are the same as `web_file_write`.

Safety notes:

- The confirmation token binds the normalized local path, remote path, expected hash, owner, mode, and atomic mode. With `preservePermissions: true` the token ends with `:preserve:atomic`, so a token issued without it is not accepted.
- When the remote helper rejects the write, the error message includes the helper's first `ERROR:` line (at most 200 characters) after `The remote atomic write failed:`.
- This tool creates no backup: the result's `backupPath` is empty, `web_file_rollback` cannot restore the previous content, and `web_file_commit` is not needed. To revert, write the previous content again with this tool; the result's `previousSha256` identifies it.
- The result's `owner` and `group` are the destination's actual owner and group after the write (helper 0.2.4.1 or later; earlier helpers return the requested values, which are empty with `preservePermissions`).
- The MCP server process must already have operating-system read permission for `localPath`.
- `expectedSha256` verifies the local upload payload; unlike the argument of the same name on `web_file_write`, it is not a precondition for the existing remote file.
- The fixed 256 MiB local safety limit is independent of the site-specific `MaxWriteBytes`; both limits must allow the file. There is no additional configuration key for the local limit.
- Streaming uses bounded buffers and does not allocate a byte array or Base64 string proportional to the input size. Upload execution has a bounded 10-minute timeout.

#### `web_secret_file_write`

Purpose:

Writes one explicitly allowed web secret file from a server-side secret reference after explicit confirmation.
The secret value is never accepted as a direct MCP argument and is never returned.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Absolute site-relative secret file path such as `/.env`.
- `secretName`: Secret reference previously stored with `kelpiemcp secret put`.
- `confirmation`: Exact confirmation token returned by `web_secret_file_check_write`.
- `contentType`: Optional content type metadata. Defaults to `text/plain`.
- `owner`: Optional owner or owner:group spec.
- `mode`: Optional three-digit octal mode.
- `forgetOnSuccess`: Optional boolean. Defaults to true and removes the secret reference after a successful write.

`tools/call` params sample:

```json
{
  "name": "web_secret_file_write",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/.env",
    "secretName": "prod-web-env",
    "confirmation": "web_secret_file_write:default:/.env:prod-web-env"
  }
}
```

Processing:

KelpieMCPServer validates the confirmation token, resolves the secret payload from the server-side secret store, re-runs the secret path and provider checks, writes the file through the bounded web write command, and removes the secret reference on success when `forgetOnSuccess` is true. If `owner` or `mode` is specified, it must be the same request that was used to obtain the confirmation token.
The owner/mode-free path uses the same atomic direct-write provider as `web_file_write`; the permission-helper path remains atomic when owner or mode is requested.

Return value:

- Return type: `WebPublicFileWriteResult`.
- `Warnings` includes a note that secret content was not returned.
- The secret value, preview, hash, and diff are never returned.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/.env",
  "ResolvedPath": "/var/www/html/.env",
  "Written": true,
  "Created": true,
  "Overwritten": false,
  "ContentType": "text/plain",
  "Size": 128,
  "Warnings": [
    "Secret content was not returned."
  ]
}
```

Safety notes:

- Call `web_secret_file_check_write` first and pass only its exact confirmation token.
- Secret file writes require a writable `AllowedFiles` rule such as `.env*`.
- Use `kelpiemcp secret forget <name>` if you set `forgetOnSuccess` to false.

#### `web_change_owner`

Purpose:

Runs sudo chown for one provider-approved web public path after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `owner`: Owner account name.
- `group`: Group name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "web_change_owner",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "owner": "www-data",
    "group": "www-data",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicPermissionChangeResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Changed": true,
  "Owner": "<value>",
  "Group": "<value>",
  "Mode": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `web_change_owner_recursive`

Purpose:

Runs sudo chown recursively for one provider-approved web public directory tree after explicit confirmation. Symbolic links are skipped.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `owner`: Owner account name.
- `group`: Group name.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "web_change_owner_recursive",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "owner": "www-data",
    "group": "www-data",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicPermissionChangeResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Changed": true,
  "Owner": "<value>",
  "Group": "<value>",
  "Mode": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `web_change_mode`

Purpose:

Runs sudo chmod for one provider-approved web public path after explicit confirmation.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `mode`: Three-digit octal mode for permission changes.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "web_change_mode",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "mode": "755",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicPermissionChangeResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Changed": true,
  "Owner": "<value>",
  "Group": "<value>",
  "Mode": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

#### `web_change_mode_recursive`

Purpose:

Runs sudo chmod recursively for one provider-approved web public directory tree after explicit confirmation. Symbolic links are skipped.

Input arguments:

- `profileName`: SSH profile name.
- `siteKey`: Configured web site key.
- `path`: Target path validated by the tool policy or provider.
- `mode`: Three-digit octal mode for permission changes.
- `confirmation`: Exact confirmation token returned by a check or simulate tool.

`tools/call` params sample:

```json
{
  "name": "web_change_mode_recursive",
  "arguments": {
    "profileName": "vps01",
    "siteKey": "default",
    "path": "/var/www/example/index.html",
    "mode": "755",
    "confirmation": "<confirmation-token-from-check-result>"
  }
}
```

Processing:

KelpieMCPServer validates the MCP schema arguments, resolves any saved profile or supplied remote operation, applies the relevant policy/provider checks, runs the bounded operation, and returns the tool result to the MCP client.

Return value:

- Return type: `WebPublicPermissionChangeResult`.
- The returned object is serialized as MCP tool content, usually as `structuredContent` when the client supports structured tool results.
- Error fields are empty on success and contain validation, policy, connection, or execution errors when the tool cannot complete normally.

Return value sample:

```json
{
  "SiteKey": "default",
  "DisplayName": "<display name>",
  "Path": "/path/example",
  "ResolvedPath": "/path/example",
  "Changed": true,
  "Owner": "<value>",
  "Group": "<value>",
  "Mode": "<value>",
  "Warnings": []
}
```

Execution result sample:

The MCP execution result body is the return value sample above, wrapped by the client as the result of `tools/call`.

Safety notes:

- This tool can change remote or local state. Use the matching check or simulate tool first when available, and pass only the exact confirmation token returned by Kelpie.

## Safety Notes

- MCP callable tools are separate from terminal commands such as `kelpie` and `kelpiemcp`.
- MCP execution never displays passwords or private keys.
- Direct root SSH login is rejected.
- Managed commands must exist in the allow-listed command catalog.
- Raw operations must pass raw shell policy checks.
- Confirmation-gated tools do not change the target unless the confirmation string matches exactly.
- Service configuration and web file operations are limited to provider-approved paths.
- Real host names, real user names, secrets, raw log bodies containing secrets, and unpublished settings must not be recorded in committed documents.

### `ssh_file_export`

Exports one remote regular file directly into the Kelpie data directory's `exports` folder. The matching `AllowedRoots` rule must grant both `@Read` and `@Export`. Every remote path component is checked without requiring directory-list permission; symlinks, directories, special files, root escapes, oversized files, and files changed during transfer are rejected. A `SpecialPaths: Confirm` match additionally requires `confirmSpecialPath=true`.

Inputs are `profileName`, absolute `remotePath`, `localPath` (relative to the export folder, or absolute inside it), and optional `confirmSpecialPath`. The response is a structured `SshFileExportToolResult`: successful calls place metadata in `Data`; rejected or failed calls set `Ok=false`, `Error`, and `ErrorInfo` without creating a partial local file. File content and Base64 content are never returned.

Failures distinguish profile-policy rejection, SSH authentication failure, and SFTP operation failure. SFTP diagnostics include the selected profile user, absolute-path classification, and SFTP status, but never credentials or file content.

## Web bulk transfers

Kelpie exposes a draft-based workflow for deploying up to 100 local regular files through one SSH transfer. ZIP is an internal transport detail and is not accepted from or returned to callers.

| Tool | Purpose |
| :--- | :--- |
| `web_bulk_transfer_begin` | Create a server-memory draft for one trusted profile and configured site. |
| `web_bulk_transfer_add_file` | Register one local regular file, its absolute site-relative remote path, optional content type, owner, and mode. |
| `web_bulk_transfer_list` | Return transfer summaries without file details. |
| `web_bulk_transfer_get` | Return one transfer and its complete file list. |
| `web_bulk_transfer_preview` | Validate every remote path independently against the existing managed web policy and return the manifest-bound confirmation string. |
| `web_bulk_transfer_execute` | Recheck local files, create an internal ZIP, transfer it once, and stage and apply every file as one rollback-capable transaction. |
| `web_bulk_transfer_commit` | Remove rollback data for an applied transfer. |
| `web_bulk_transfer_rollback` | Restore all overwritten files and remove all newly created files from an applied transfer. |
| `web_bulk_transfer_cancel` | Remove a draft, validated, failed, committed, or rolled-back transfer from server memory. |

`web_bulk_transfer_add_file` rejects missing files, symbolic links/reparse points, duplicate remote paths, files larger than 256 MiB, and drafts with more than 100 files. It records the file size and SHA-256. `web_bulk_transfer_execute` rejects a file if its type, size, or SHA-256 changed after registration.

`web_bulk_transfer_preview` returns every file mapping, the canonical manifest SHA-256, and the exact confirmation value:

```text
web_bulk_transfer_execute:<transferId>:<manifestSha256>
```

Only `web_bulk_transfer_execute` requires confirmation. Commit and rollback are valid only while the transfer is `Applied`; cancel cannot remove an executing or applied transfer.

The remote helper rejects absolute archive entry names, traversal, backslashes, duplicate entries or remote paths, symbolic links, hard-link/non-regular ZIP entries, undeclared entries, missing entries, count or size excess, and content whose size or SHA-256 differs from the manifest. Every target is checked again against the managed web helper policy. Files are fully extracted and verified in a private transaction directory before placement. If any placement fails, already placed files are restored in reverse order so a partial deployment is not retained.

## Staged Server Deployment

The staged deployment contract exposes `provider_version`, `provider_capabilities`, `target_status`, `deploy_prepare`, `deploy_upload`, `deploy_activate`, `deploy_verify`, `deploy_rollback`, `deploy_cleanup`, and `deploy_status`. `deploymentId` is the durable correlation and idempotency key. `targetName` selects an administrator-registered profile/Project/Target mapping. Optional `targetId` must equal the registered immutable Target ID; omission resolves that ID from configuration. `siteKey` defaults to `default`.

`deploy_prepare` binds the deployment ID to the target, site, and destination. `deploy_upload` accepts a local regular `artifactPath` and required lowercase or uppercase SHA-256; it rejects changed or mismatching content. `deploy_activate` reuses the managed web policy, bounded ZIP transfer, atomic placement, and rollback data. `deploy_verify` obtains a metadata-only remote SHA-256. `deploy_cleanup` commits verified deployments, cancels unactivated drafts, or closes rolled-back deployments.

Successful HTTP stage responses contain `success` and `deployment` (camelCase JSON; enum states are strings such as `prepared`). The HTTP authorization boundary returns MCP `isError` with a stable code for rejected requests; failed stage diagnostics are normalized to `deployment_stage_failed` without raw exception messages. A stage reservation survives a crash as `deployment_result_unknown`. Repeating a completed stage with identical arguments returns its saved result; different arguments return `idempotency-conflict`. After any uncertain transport result, query status and do not automatically repeat a stage. Only `auth_assertion_expired` before dispatch allows the caller to re-evaluate authorization and issue one new assertion.

Authenticated stage responses also include `diagnostic`: `deploymentId`, `tool`, validated `operationId`, `startedAtUtc`, `completedAtUtc` (UTC), and `errorCode` (null on success). The classification allows only `target-not-found`, `invalid-request`, `invalid-state`, `idempotency-conflict`, `artifact-hash-mismatch`, `deployment-not-found`, `upload-failed`, `activate-failed`, `verify-failed`, `rollback-failed`, and `cleanup-failed`; other provider codes become `unclassified-stage-failure`. No message, credentials, paths, raw output or assertions appear in this object. Completed results retain the original diagnostic on cached replay, including after restart. Old cached results may omit it. Unexpected dispatch exceptions return `unexpected-stage-failure` in the diagnostic and leave the reservation result-unknown; they are not replayed or marked completed. Before-dispatch authentication rejections have no stage diagnostic. Logging failures use a fixed safe stderr fallback without changing the result.

| Tool | Required scope | Inputs | Output |
| :--- | :--- | :--- | :--- |
| `provider_version`, `provider_capabilities` | none | none | Version or operations and authentication capability. |
| `target_status` | `target.status` | `targetName`, optional `targetId` | Registered target availability. |
| `deploy_prepare` | `deploy.prepare` | `deploymentId`, `targetName`, `destination`, optional `targetId`, `siteKey` | Stage result. |
| `deploy_upload` | `deploy.upload` | `deploymentId`, `artifactPath`, `sha256`, optional `contentType` | Stage result. |
| `deploy_activate` | `deploy.activate` | `deploymentId` | Stage result. |
| `deploy_verify` | `deploy.verify` | `deploymentId` | Stage result. |
| `deploy_rollback` | `deploy.rollback` | `deploymentId` | Stage result. |
| `deploy_cleanup` | `deploy.cleanup` | `deploymentId` | Stage result. |
| `deploy_status` | `deploy.status` | `deploymentId` | `deploymentId`, `projectId`, `targetId`, `state`, `resultUnknown`. |

The eight protected tools require `Authorization: Bearer <assertion>` and `X-Moyai-Operation-Id` on the actual HTTP tool request. Initialization, discovery and provider bootstrap need no assertion. Credentials are never MCP arguments. Capability advertises ES256, protocol `2`, audience/provider `kelpiessh`, mandatory replay prevention and resource kind `kelpie_target`. `server`, Repository assertions, unregistered contexts and non-minimal scopes are rejected. See [CONFIG.md](CONFIG.md) for administrator setup. No legacy MCP Service Token is accepted.

`deploy_status` resolves context from the durable journal, including after restart. `state` is the saved enum name converted to lowercase: `prepared`, `uploaded`, `activated`, `verified`, `rolledback`, `cleaned`, or `failed`; the additional states are `not-started` and `result-unknown`. In particular, rollback status is `rolledback` without an underscore. An unresolved reservation makes `resultUnknown=true`; it does not imply rollback or permission to retry. Completed transfer snapshots can support later stages after restart. Property ordering does not change the argument hash; omitted optional arguments and explicit values are otherwise distinct. Journal retention and unknown-result investigation require an administrator.

Immediately before dispatch, status response, or cached-result return, the provider rechecks expiry, the latest Trust Bundle key state, and capability using the validated principal without reserving Replay again. Authentication rejection before dispatch releases only that stage reservation; the consumed assertion remains consumed. A newly authorized request can retry. Uncertain dispatch outcomes remain pending and cannot be replayed automatically.

The provider never returns SSH passwords, private keys, passphrases, secret references, artifact bytes, Base64 content, or raw provider output. The 256 MiB artifact limit and the target profile's managed web policy remain authoritative.

For a disposable SSH container bound to loopback port 2222, start from `config_samples/servers/moyai-deploy-loopback.json`. It restricts deployment to `/tmp/kelpie-deploy-test/artifacts/**`; replace only the disposable test key material. The architectural decision and intentional MCP-provider/CLI asymmetry are recorded in [ADR-0003](docs/adr/ADR-0003-STAGED-SERVER-DEPLOYMENT.md).


### Registered Target ID selection

targetName accepts either a registered profile name (case-insensitive) or immutable Target ID (case-sensitive). Ambiguous matches are rejected with auth_project_mismatch before dispatch; a supplied targetId must match. Authentication still checks the registered Project/Target, and dispatch uses the canonical profile. Rollback is allowed only before cleanup, while Activated or Verified. Cleanup commits a verified deployment and deletes its transaction/backup; Cleaned cannot be rolled back. Test normal deploy/cleanup and rollback-before-cleanup with separate deployment IDs.

## Normal Host Reboot Tools

| Tool | Required input | Optional input | Behavior |
| :--- | :--- | :--- | :--- |
| `ssh_host_reboot_preview` | `profileName` | none | Read current boot/kernel and return a stored preview. |
| `ssh_host_reboot_request` | `profileName`, `operationId`, `confirmation` | none | Dispatch once after explicit human approval. |
| `ssh_host_reboot_inspect` | `profileName`, `operationId` | `wait=false` | Observe the same host; never resend reboot. |

### `ssh_host_reboot_preview`

Example input: `{"profileName":"sample"}`. Returns the target, current boot/kernel, impact, configured checks, operation ID and confirmation token. No reboot occurs.

### `ssh_host_reboot_request`

Example input: `{"profileName":"sample","operationId":"<preview ID>","confirmation":"<exact preview token>"}`. Obtain human administrator approval of that exact target and outage first. Returns Accepted, Failed or Unknown. Duplicate IDs are never redispatched.

### `ssh_host_reboot_inspect`

Example input: `{"profileName":"sample","operationId":"<same ID>","wait":true}`. Returns changed boot ID, kernel and configured service/HTTP checks. `wait=false` performs one observation; waiting uses the original dispatch deadline.

All return `HostRebootOperation`; see [Normal Host Reboot](HOST_REBOOT.md) for complete fields, samples, configuration, states, errors and safety/approval rules. All three tools appear in `ssh_get_capabilities`. They accept configured profiles only; `ssh_run_allowed_command` cannot dispatch reboot.

### Nginx transaction outcomes

`ServiceConfigFileWriteResult`, `ServiceConfigFileBackupActionResult`, and `NginxPhpEnableResult` add `OutcomeKnown` (boolean, initially `true`). Existing tool names, arguments, confirmation tokens and positional result fields are preserved. After an ambiguous mutation reply, Kelpie makes one bounded status query and does not repeat the mutation. If the final effect cannot be established, `OutcomeKnown=false` and `Error` is non-empty; do not treat zero counts or false flags as proof of no change. Inspect the preserved helper transaction before recovery. Check-write does not create a target or backup. Standalone writes retain the owned `.kelpiebakup` until explicit commit/rollback; old or unrelated backups cause a conflict. See [Nginx transaction helper](docs/NGINX_HELPER.md) for state transitions and recovery.

## runtime-info

### `ssh_runtime_info`

Inputs: required profileName/runtime, optional refresh=false. runtime is exactly php or node. Resolve the current pinned non-root profile and normal read policy, then execute using the trusted isolated launcher. No cache, retry after dispatch, cross-runtime fallback, new setting or confirmation token is used.

Example input: `{"profileName":"synthetic-profile","runtime":"php","refresh":false}`. A successful result has `{"protocol":1,"operation":"runtime.info","runtime":"php","status":"ok","startupMode":"isolated","version":"8.2.35","features":{"json":true,"sha256":true},"cached":false,"warnings":[]}` plus host-generated requestId and checkedAt fields. Failed observations are null. CLI exits 0 for success and 1 otherwise; MCP returns the same typed statuses. See [all input/output/state/error/limit and safety details](docs/RUNTIME_INFO.md). D3 acceptance passed all 24 requirements using PHP 8 and Node 22/24, audited SSH fixtures and unit boundaries; actual AI desktop clients are outside this acceptance.

## Web listing backend

Directory listing, name search and text search use the [listing traversal contract](docs/WEB_FILE_LIST.md). Public tool identifiers and arguments remain unchanged; refer to each tool entry above for its exact callable name. The backend migration passed acceptance under [ADR-0012](docs/adr/ADR-0012-WEB-FILE-LIST.md).

## Nginx log backend compatibility

The Python-free bounded backend for service_logfile_read preserves remote clock/timezone interpretation and applies the row limit before time filtering. See the [log read contract](docs/NGINX_LOG_READ.md) for utility requirements, supported timezone evidence, error conditions and acceptance state. Public input and response fields remain unchanged.

## Web write-check backend

Public and secret write checks use the [advisory write-check contract](docs/WEB_WRITE_CHECK.md). Public tool inputs and response fields are unchanged. See its acceptance state and [ADR-0014](docs/adr/ADR-0014-WEB-WRITE-CHECK.md); canWrite does not guarantee a later atomic write succeeds.

## Void Linux package provider

The existing eight package operations support Platform.OsFamily=void or voidlinux and PackageManager=xbps (default when omitted). Public inputs/outputs and confirmation remain unchanged. Read/dry-run operations use cached indexes without refresh. See [the contract](docs/VOID_XBPS.md) and [sample](config_samples/servers/void.json); runit service lifecycle remains unsupported.

### Bounded SSH output and startup notices

Bounded SSH uses matching start and completion frames to isolate fixed-command output from session startup notices. The strict six-line write-check envelope, authorization, MIME selection and byte limits remain enforced. See the bounded SSH transport contract for details.

## Windows management tray and user preferences

`kelpiemcp tray` starts the notification-area manager; `kelpiemcp settings` opens settings. `--no-tray` suppresses automatic UI launch during interactive startup. The server runs as a process of the signed-in user; starting and stopping it does not require administrator rights. Non-secret startup/update/source preferences are stored separately per user and installation. SSH trust and MCP tool authorization are unchanged. See [management specifications](docs/MCP_MANAGEMENT.md) for keys, initial values and failure behavior.
