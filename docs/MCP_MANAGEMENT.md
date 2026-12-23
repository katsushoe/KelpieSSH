# MCP tray, settings and automatic updates

The Windows package includes KelpieMCPTray, the per-user notification-area manager for KelpieMCPServer. The server runs only as a process of the signed-in user, started by the tray or `kelpiemcp start`; headless startup with `kelpiemcp start --no-tray` remains available. Windows Service operation was removed; see [ADR-0017](adr/ADR-0017-MCP-USER-PROCESS.md) and the legacy-service removal in [MCP_GUIDE.md](../MCP_GUIDE.md#running-as-the-signed-in-user).

## Start and use

1. On the Windows PC where KelpieSSH is installed, open PowerShell as the normal Windows user. Run `kelpiemcp tray`, or `kelpiemcp settings` to open settings immediately. Interactive `kelpiemcp start` and direct interactive server startup also launch the installed tray. Use `--no-tray` to suppress automatic launch.
2. Find the KelpieMCPServer icon in the Windows notification area, including the hidden-icons menu. Double-click it, or right-click and select Settings. The current UI labels are Japanese; the settings command opens the form directly.
3. Select Windows logon startup, server startup, and startup automatic updates as needed. Save with the save button. Closing the settings window retains the tray; exiting the tray leaves the server running. Starting and stopping the server never requires administrator rights.
4. The tray menu follows the same layout as the Moyai tray. Labels are Japanese; English meanings are shown in parentheses:

   | Menu item | Action |
   | --- | --- |
   | MCPサーバーを再起動 (Restart MCP server) | Stops the server when it runs, waits until it has stopped, and starts it again. |
   | Windowsログオン時に自動起動 (Start at Windows logon) | Check mark shows the current state; selecting it registers or removes this installation's tray in the current user's logon startup and saves the preference. |
   | サーバーの状態を表示 (Show server status) | Opens a window with the server state and version, start time, installation, configuration file and `kelpiemcp status` output. |
   | 設定 (Settings) | Opens the settings window. |
   | Configuration line (disabled) | 設定はサーバーに反映済みです (configuration applied), 設定の変更はサーバーの再起動後に反映されます (`kelpiemcp.json` changed after the server started), 設定は次回のサーバー起動時に反映されます (server stopped), or 設定の反映状況は不明です (unknown). It compares the write time of `config/kelpiemcp.json` with the start time of this installation's server process. |
   | バージョン情報 (About) | Shows versions, publisher and license. |
   | MCPサーバー (MCP server) ▸ | Submenu: a disabled line with a status light and the state and version, for example `MCPサーバー: 稼働中 (0.4.3.0)`, then 状態を確認 (Check status), 起動 (Start) and 停止 (Stop). The state is refreshed each time the submenu opens and every 15 seconds. |
   | トレイを終了（サーバーは継続） (Exit tray; server keeps running) | Closes only the tray. |

   The status light and the tray icon dot are green while the server runs, gray while it is stopped and amber when the state is unknown. Every 15 seconds the tray requests the server's `/health` endpoint on port 45432, the port `kelpiemcp start` gives the server (`Server.Port` in `kelpiemcp.json` does not change it), and waits up to 2 seconds, as the Itoguruma and Moyai trays do. A response that names KelpieMCPServer means running. Otherwise the state is unknown while this installation's server process exists, and stopped when it does not. A failed check therefore lasts only until the next poll. A failing poll is written to the management log once until it succeeds again. Updates are checked at tray startup when enabled in Settings; the menu has no separate update command. Open logs from the settings window. Server profiles, secret values and trust permissions are not edited by the tray.

## Preferences

Non-secret preferences are stored atomically at `%LOCALAPPDATA%/Akatsukisoft/KelpieSSH/<installation-id>/tray.json`. Preferences are separate by installation path. One tray runs per Windows user and desktop session. A repeated settings request brings the existing window forward, including requests from another installation path. The management log and last installer result are in that directory. The normal server log folder remains unchanged.

| Key | Required | Initial value | Meaning |
| --- | --- | --- | --- |
| AutoStartServer | no | true | Start the server when the tray starts. |
| CheckUpdatesOnStartup | no | true | Check and automatically apply a verified newer MSI at tray startup. |
| StartAtLogon | no | false | Register only this installation as the current user's logon task in Task Scheduler when saved. |
| ReleaseApiUrl | no | https://api.github.com/repos/katsushoe/KelpieSSH/releases/latest | Public trusted GitHub-compatible latest-release API. |

The preference file is not the server's trusted kelpiemcp.json. No automatic profile/config baseline acceptance occurs. Changing these preferences does not change SSH mode, roots, credentials or permissions. A new MSI installation registers this installation's tray at logon by default; clear "Start the tray at Windows logon" in the installer dialog, or pass `AUTOSTART=0` to a silent `msiexec /i` (`AUTOSTART=1` registers it). An upgrade keeps the current state unless `AUTOSTART` is passed. If registering or removing the logon entry fails, the tray writes the reason to the management log and returns a non-zero exit code without showing a window; the installation continues. MSI uninstall removes this installation's owned logon task and any earlier Run key entry, and retains preferences. KelpieMCPTray 0.1.5.0 and earlier used the current user's Run key; the tray moves an active entry to Task Scheduler when it starts (see [ADR-0020](adr/ADR-0020-TRAY-LOGON-TASK.md)). The entry is therefore listed in Task Scheduler as `KelpieMCPTray-...`, not in the Windows startup apps. The tray requires .NET Desktop Runtime 8 x64 in addition to the existing server runtimes.

## Update contract

The user-approved source is GitHub Releases. The latest stable non-draft release must have a newer four-part numeric tag and exactly one `KelpieSSH-<version>-x64.msi` asset with a positive size up to 512 MiB and a `sha256:` digest. The bundle version comes from installed kelpie.exe. Metadata is limited to 1 MiB; HTTPS without URL credentials is required. A GitHub API source can only select downloads in the same GitHub repository. Custom API sources use the same schema and are trusted user settings; private feed authentication is not supported.

Downloads use unique cache files, declared-size bounds and SHA-256 verification. An updater host copied outside the installation closes the tray and, as the signed-in user, stops the server with the existing CLI. It then starts one elevated worker that only runs Windows Installer, and afterward restores the prior server state as the signed-in user, so the server never runs elevated. The worker rechecks the hash while keeping a read lock on the MSI. Windows Installer exit 0 and 3010 are accepted; no automatic PC reboot is requested. The original-user coordinator relaunches the tray with a one-time update skip. Existing configuration, profiles, keys and user data are retained.

Unavailable feeds or failed downloads do not prevent ordinary server startup. Known installation failure attempts server recovery. An unknown installer outcome does not restart the server or repeat installation automatically; inspect the management log and Windows Installer before retrying. Windows may require UAC consent to apply an update. A cancelled consent or failed update leaves a visible settings/error path. No release is published by enabling this feature.

See [ADR-0016](adr/ADR-0016-MCP-TRAY-UPDATE.md). GitHub's [release asset API](https://docs.github.com/en/rest/releases/assets) defines asset digests. MSI custom actions follow the [WiX schema](https://docs.firegiant.com/wix/schema/wxs/customaction/).

Right-click the tray icon and select **バージョン情報** (About) to see the tray, installed MCP server and bundle versions, publisher and license.
