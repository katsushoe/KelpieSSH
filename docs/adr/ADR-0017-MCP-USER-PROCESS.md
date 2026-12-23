# ADR-0017: Run KelpieMCPServer Only as a User Process

Status: accepted by the user on 2026-11-29.

## Context

KelpieMCPServer could run either as a process of the signed-in user or as the Windows Service `KelpieMCPServer` (LocalSystem). The service name is fixed for every installation, so `kelpiemcp start` from any installation started that one service, and a standard user was denied (exit code 5). The service also owned the MCP trust store key, so the signed-in user could not read it, and the update workflow restarted the server from an elevated process.

## Decision

KelpieMCPServer runs only as a process of the signed-in user, started by the management tray or `kelpiemcp start`. Startup at logon is provided by the tray's per-user logon registration ([ADR-0020](ADR-0020-TRAY-LOGON-TASK.md)).

- `kelpiemcp start` never starts a Windows Service. When a legacy `KelpieMCPServer` service is registered, it prints a notice and starts the user process.
- `kelpiemcp service register` is rejected. `kelpiemcp service status` remains, and `kelpiemcp service unregister` stops and removes a legacy service, then hands the MCP trust store key over to the current user. Run it once from an administrator terminal of the user who runs the server.
- The server refuses to run when started by the Service Control Manager and no longer hosts the Windows Service lifetime.
- The tray has no administrator menu. During an update, the original-user coordinator stops and restarts the server; only Windows Installer runs elevated. An unknown installer outcome leaves the server stopped.
- New trust store keys keep the protected ACL of ADR-0004 (LocalSystem, Administrators, and the creating user).

## Alternatives

- Keep the service and start it only when its binary path matches the installation: rejected because the trust store key and runtime directories would still belong to another identity.
- Name the service per installation: rejected because it still requires administrator rights for start and stop.

## Migration and compatibility

Existing service installations must run `kelpiemcp service unregister` once as an administrator of the user who runs the server, then start the server with the tray or `kelpiemcp start`. The control pipe, MCP port, configuration, profiles, and trust records are unchanged. Server processes of other Windows users are separate and are not managed by this tray.

## Validation

Tests cover the legacy-service notice, rejected registration, status output, trust store key handover, and the update workflow order. The packaged MSI is checked for the server, CLI, and tray.
