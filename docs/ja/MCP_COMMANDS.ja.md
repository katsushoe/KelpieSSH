# KelpieSSH MCP コマンド

最終更新: 2026-10-28

このファイルは、KelpieSSH が MCP callable tool として公開するコマンドの正本です。
通常のターミナルで実行する `kelpie` / `kelpiemcp` CLI コマンドは `COMMANDS.ja.md` を正本とします。
特権helper更新はMCP callable toolおよび`ssh_run_allowed_command`から意図的に利用できません。正本は[ADR-0002](../adr/ADR-0002-PRIVILEGED-HELPER-UPDATE.md)です。

## MCPツールの呼び出し方式

KelpieSSH の MCP tool は REST resource ではありません。Streamable HTTP MCP transport 上で送受信される MCP JSON-RPC method です。

通常の AI クライアント利用では、利用者が HTTP request を直接組み立てる必要はありません。Codex、Claude、その他の MCP client が local Streamable HTTP endpoint に接続し、tool 一覧の取得と tool 呼び出しを代行します。

既定 endpoint は [MCP_GUIDE.ja.md](MCP_GUIDE.ja.md) を参照してください。典型的な endpoint は次の形式です。

```text
http://127.0.0.1:45432/mcp
```

通常の流れは次の通りです。

1. MCP client が `initialize` を送信し、protocol capability を確立します。
2. MCP client が `tools/list` を送信し、利用可能な tool 名と JSON schema を取得します。
3. MCP client が `tools/call` に tool 名と引数を入れて送信します。
4. `KelpieMCPServer` が request を検証し、必要に応じて保存済み profile または `SshRemoteOperation` を解決し、policy check 後に許可済み operation を実行して結果を返します。

HTTP request body は REST 形式ではなく JSON-RPC です。たとえば診断 tool を直接呼ぶ場合は次の形になります。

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

この文書では、`tools/call` の中で指定する `name` と `arguments` を説明します。各 tool の呼び出しサンプルは、JSON-RPC `tools/call` request の `params` に入る形を示します。AI 利用者は通常、内部の JSON-RPC 呼び出し方式までは意識せず、各 tool の動作と安全上の注意を確認すれば十分です。

## コマンド分類

| 分類 | MCP tool | 内容 |
| :--- | :--- | :--- |
| [隔離runtime情報](#runtime-info) | `ssh_runtime_info` | PHP/Nodeの隔離した版と組込み機能を取得します。 |
| サーバー疎通 | `kelpie_ping` | `KelpieMCPServer` の疎通確認。 |
| profile 管理 | `profile_reload`, `ssh_profile_capabilities` | 保存済み SSH profiles の再読み込みと、接続中 terminal の profile 操作可否確認を行う。 |
| ローカル診断 | `get_system_info`, `get_disk_usage`, `get_memory_usage`, `get_listening_ports` | `KelpieMCPServer` 実行ホストの診断。 |
| 機能可否確認 | `ssh_get_capabilities`, `get_target_inventory` | SSH 接続先 profile ごとの OS / command / tool 可否、helper / software inventory を確認する。 |
| 段階Server Deploy | `provider_version`, `provider_capabilities`, `target_status`, `deploy_prepare`, `deploy_upload`, `deploy_activate`, `deploy_verify`, `deploy_rollback`, `deploy_cleanup` | 資格情報を公開せず、設定済みtargetへ冪等かつhash拘束されたdeployを実行する。 |
| SSH 診断 | `ssh_get_system_info`, `ssh_get_os_release`, `ssh_get_uptime`, `ssh_get_disk_usage`, `ssh_get_memory_usage`, `ssh_get_process_summary`, `ssh_get_inode_usage`, `ssh_get_mounts`, `ssh_get_network_addresses`, `ssh_get_routes`, `ssh_get_dns_config`, `ssh_cron_list`, `ssh_cron_validate`, `ssh_cron_check_write`, `ssh_cron_write`, `ssh_cron_remove`, `ssh_cron_rollback`, `ssh_cert_inspect`, `ssh_cert_expiry_check`, `ssh_user_list`, `ssh_user_info`, `ssh_group_list`, `ssh_group_info`, `ssh_sudoers_check`, `ssh_user_usage_check`, `ssh_user_check_group_change`, `ssh_user_apply_group_change`, `ssh_user_rollback_group_change`, `ssh_user_check_permission_change`, `ssh_user_apply_permission_change`, `ssh_user_rollback_permission_change`, `ssh_user_file_ownership_check`, `ssh_user_service_usage_check`, `ssh_service_residual_config_check`, `ssh_support_report_collect`, `ssh_firewall_status`, `ssh_firewall_check_rule`, `ssh_firewall_apply_rule`, `ssh_backup_plan_check`, `ssh_backup_run`, `ssh_backup_verify`, `ssh_audit_verify`, `ssh_audit_export`, `ssh_check_http_local`, `ssh_check_tcp_connect_local`, `ssh_get_listening_ports`, `ssh_get_failed_services`, `ssh_get_journal_recent`, `ssh_tail_log`, `ssh_run_allowed_command`, `ssh_run_remote_operation` | 許可済み SSH 診断コマンドの実行。 |
| 環境変数 | `get_environment_keys`, `peek_environment_value`, `set_environment_value`, `list_persistent_environment_keys`, `persist_environment_value`, `remove_persistent_environment_value` | profile policy に従って remote 環境変数の key 表示、値参照、一時設定、永続化を行う。 |
| プロファイルで宣言した保守操作 | `ssh_maintenance_script_check`, `ssh_maintenance_script_run`, `ssh_database_readonly_count`, `ssh_database_readonly_integrity_check`, `ssh_php_fpm_config_test`, `ssh_rpm_local_inspect`, `ssh_rpm_local_install` | プロファイルの `Maintenance` に宣言した対象に限り、アップロードしたスクリプトのroot実行、DBの読み取り専用の件数確認、ローカルRPMの導入を行います。 |
| SSH ターミナル / session cleanup | `ssh_terminal_open`, `ssh_terminal_send`, `ssh_terminal_snapshot`, `ssh_terminal_close`, `ssh_connection_close`, `ssh_logout` | PTY 付き対話ターミナルの操作と MCP password session の破棄。 |
| パッケージ操作 | `ssh_pkg_check_updates`, `ssh_pkg_info`, `ssh_pkg_search`, `ssh_pkg_list_installed`, `ssh_pkg_simulate_install`, `ssh_pkg_install`, `ssh_pkg_install_confirmed`, `ssh_pkg_simulate_remove`, `ssh_pkg_remove`, `ssh_certbot_check_install`, `ssh_certbot_install` | package の確認、検索、dry-run、確認付き変更、Certbot 専用 install。 |
| サービス操作 | `ssh_service_status`, `ssh_service_is_active`, `ssh_service_is_enabled`, `ssh_list_services`, `ssh_service_enable_now`, `ssh_service_reload`, `ssh_service_restart`, `ssh_service_stop`, `ssh_service_disable` | systemd service の状態確認と確認付き変更。 |
| サービス設定 / ログ | `service_config_paths`, `service_config_file_check_read`, `service_config_file_read`, `service_config_file_check_write`, `service_config_file_write`, `service_config_file_rollback`, `service_config_file_commit`, `service_config_test`, `ssh_service_config_nginx_enable_php`, `service_logfile_read` | provider が許可したサービス設定ファイルとログの操作。 |
| Web ファイル | `web_file_list`, `web_file_search_name`, `web_file_search_text`, `web_file_stat`, `web_file_hash`, `web_file_check_write`, `web_secret_file_check_write`, `web_file_check_permissions`, `web_file_read`, `web_file_head`, `web_file_tail`, `web_file_write`, `web_file_write_from_local`, `web_file_rollback`, `web_file_commit`, `web_secret_file_write`, `web_change_owner`, `web_change_owner_recursive`, `web_change_mode`, `web_change_mode_recursive` | provider が許可した Web ルート配下のファイル操作、ローカルファイル直接転送、秘密ファイル転送、権限変更。 |
| SSH file export | `ssh_file_export` | directory一覧権限を要求せず、`@Read`と`@Export`で許可されたremote通常fileを、本文を応答へ含めずlocal Kelpie export directoryへ保存。policy拒否、SSH認証失敗、SFTP操作失敗は`Ok=false`、`Error`、`ErrorInfo`で返す。 |

## 共通オプション

SSH 先を操作する既存 tool は、互換性のため `profileName` に `KelpieHome/profiles/<profile>.json` の `<profile>` 部分を指定します。内部実行では host 側 loader が profile を `SshRemoteOperation` へ変換します。

`ssh_run_remote_operation` は profile を受け取らず、`endpoint` / `credential` / `policy` / `operation` / `options` を含む `SshRemoteOperation` を直接受け取ります。profile 登録数、edition、license、広告、サポート、表示順、顧客情報などの製品管理情報は含めません。

変更操作を伴う tool は `confirmation` を要求します。`confirmation` が空または不一致の場合、実変更せず `Confirmation is required: ...` を返します。

MCP tool の戻り値は JSON object または text です。SSH コマンド系の戻り値には、主に `Ok`, `Data`, `ErrorInfo`, `Meta`, `ProfileName`, `CommandName`, `CommandText`, `ExitCode`, `StandardOutput`, `StandardError`, `Stdout`, `Stderr`, `StdoutPlain`, `StderrPlain`, `StartedAt`, `CompletedAt`, `TimedOut`, `Error` が含まれます。

- `Ok`: SSH tool が `ExitCode: 0` かつ Kelpie 側エラーなしで完了した場合に `true`。
- `Data`: `Ok` が `true` の場合の構造化 command data。互換性のため既存の top-level fields も残します。
- `ErrorInfo`: `Ok` が `false` の場合の構造化エラー情報。`Code`, `Category`, `Message`, `Hint`, `Retryable` を含みます。
- `Meta`: `SchemaVersion`, `GeneratedAt`, `ProfileName`, `CommandName`, output line count, `Truncated` を含む metadata。
- `Error`: 互換性維持用の legacy error message。

SSH接続失敗はMCP呼び出し例外ではなく、`Ok: false`の`SshToolResult`として返します。安定したコードは`KELPIE_SSH_HOST_UNREACHABLE`、`KELPIE_SSH_CONNECTION_TIMEOUT`、`KELPIE_SSH_AUTHENTICATION_FAILED`、`KELPIE_SSH_CONNECTION_FAILED`です。接続メッセージに内部例外本文は含めません。到達不能とタイムアウトは`Retryable: true`、認証失敗とその他の接続失敗は`Retryable: false`です。

入力不備や policy 拒否のような想定内の失敗は、MCP invocation exception ではなく `Ok: false` の `SshToolResult` として返ります。remote command の非0終了も `Ok: false` になり、legacy stdout / stderr fields は保持されます。

主要SSH診断が成功した場合、`Data`には既存fieldに加えて、該当command専用の構造化projectionが1つ入ります。

- `get_disk_usage`: `DiskUsage.Filesystems[]`に`Filesystem`、`Size`、`Used`、`Available`、`UsePercent`、`MountPoint`を返します。
- `get_memory_usage`: `MemoryUsage.Rows[]`に`Kind`、`TotalMiB`、`UsedMiB`、`FreeMiB`と、任意のshared/cache/available値を返します。
- `get_listening_ports`: `ListeningPorts.Ports[]`に`Protocol`、`State`、`LocalEndpoint`、`PeerEndpoint`を返します。

該当しないcommand専用propertyは`null`です。個別行を解析できない場合、その行は型付きprojectionから除外しますが、互換性と診断用のraw出力および行単位出力は変更せず維持します。

## コマンド詳細

### `kelpie_ping`

目的:

`KelpieMCPServer` が起動していて MCP tool 呼び出しに応答できることを確認します。

入力引数:

- なし。

引数サンプル:

```json
{}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。
通常の書き込みでは、固定loaderへPythonコードをBase64引数として渡し、標準入力は本文専用にします。同一ディレクトリの一時ファイルへ書き込み、flush後に対象をatomic置換するため、途中失敗で既存ファイルを切り詰めません。

戻り値:

- text。

実行結果サンプル:

```text
KelpieSSH MCP server is running.
```

安全上の注意:

- 読み取り専用です。

### `profile_reload`

目的:

`KelpieMCPServer` を再起動せずに、Kelpie profiles directory の保存済み SSH profile JSON files を再読み込みします。

入力引数:

- なし。

呼び出しサンプル:

```json
{
  "name": "profile_reload",
  "arguments": {}
}
```

確認文字列:

- なし。

処理内容:

MCP server起動時に読み込んだ信頼済み `ProfileOperations` snapshotを使います。`ProfileOperations:Reload:MCP` が `Deny` の場合はprofile fileを読まず、in-memory catalogも変更せず `Status: forbidden` を返します。許可時も `mcp_trusted_store.dat` の信頼済みhashを検証し、未信頼またはhash不一致のprofileは拒否して最後の正常なcatalogを維持します。

戻り値:

- `ProfileReloadToolResult`
- `Status`: `ok` / `forbidden` / `blocked`
- `Reason`: `disabled-by-config` や `profile-hash-mismatch` などの安定した理由コード
- `Source`: policy判定は `tool_request`、file検証失敗は `file_reload`
- `CorrelationId`: profile内容や秘密情報を含まない監査相関ID
- `AffectedProfiles`: 検証失敗に関係するprofile名のみ。policy拒否時と成功時は空配列

実行結果サンプル:

```json
{
  "Success": true,
  "Status": "ok",
  "Reason": "",
  "Source": "tool_request",
  "CorrelationId": "5fb58435c7f94b56a46f0f2e28883bcc",
  "ProfilesDirectory": "D:\\Kelpie\\profiles",
  "ProfileCount": 2,
  "ProfileNames": ["vps01", "vps02"],
  "AffectedProfiles": [],
  "ErrorMessage": null
}
```

安全上の注意:

- SSH 接続先には接続しません。
- SSH 接続先の file、process、settings は変更しません。
- この tool が変更するのは MCP server の in-memory profile catalog だけです。
- 既存の SSH terminal session は現在の接続を維持します。新しい tool call は再読み込み後の profile を使います。
- `kelpiemcp.json` は再読み込みしません。server configuration を変更した場合は MCP server を再起動してください。
- MCP経由reloadの既定値は `Deny` です。profile変更は通常 `kelpiemcp profile reload <profile>` で明示承認します。
- MCP clientは意味上の権限拡張を承認できません。管理者がCLIの差分を確認し、`--approve-privilege-expansion`を明示指定する必要があります。

### `ssh_profile_capabilities`

目的:

開いている SSH terminal connection について、profile 操作可否を返します。

入力引数:

- `handle`: `ssh_terminal_open` が返した SSH terminal handle。

呼び出しサンプル:

```json
{
  "name": "ssh_profile_capabilities",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6"
  }
}
```

確認文字列:

- なし。

処理内容:

MCP server は terminal handle から接続中 profile を解決します。`kelpiemcp.json` の `ProfileOperations:Reload:MCP` を読み、MCP経由の reload capability が許可されているか返します。SSH target には接続せず、profile file 本文も返しません。

戻り値:

- `SshProfileCapabilitiesToolResult`
- `Handle`: 要求された terminal handle。
- `ProfileName`: handle に紐づく profile 名。handle が見つからない場合は空文字。
- `ReloadAllowed`: `ProfileOperations:Reload:MCP` が `Allow` なら `true`、それ以外は `false`。互換のため旧 `Allowed` と boolean `true` も許可として扱います。
- `Reason`: `allowed-by-config`、`disabled-by-config`、`session-not-found` などの理由。

実行結果サンプル:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "ReloadAllowed": false,
  "Reason": "disabled-by-config"
}
```

安全上の注意:

- 読み取り専用です。
- terminal handle、profile 名、reload 可否だけを返します。

### `get_system_info`

目的:

`KelpieMCPServer` 実行ホストの OS、runtime、process 情報を取得します。

入力引数:

- なし。

引数サンプル:

```json
{}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `MachineName`
- `UserName`
- `OSDescription`
- `OSArchitecture`
- `ProcessArchitecture`
- `FrameworkDescription`
- `ProcessorCount`
- `ProcessId`
- `BaseDirectory`

実行結果サンプル:

```json
{
  "MachineName": "HOST",
  "UserName": "user",
  "OSDescription": "Microsoft Windows ...",
  "ProcessId": 1234,
  "BaseDirectory": "D:\\Kelpie\\bin\\mcp\\"
}
```

安全上の注意:

- 読み取り専用です。

### `get_disk_usage`

目的:

`KelpieMCPServer` 実行ホストの ready drive の disk usage を取得します。

入力引数:

- なし。

引数サンプル:

```json
{}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `Drives[]`

実行結果サンプル:

```json
{
  "Drives": [
    {
      "Name": "C:\\",
      "DriveType": "Fixed",
      "TotalBytes": 100000000000,
      "AvailableFreeBytes": 50000000000
    }
  ]
}
```

安全上の注意:

- 読み取り専用です。

### `get_memory_usage`

目的:

`KelpieMCPServer` process と managed runtime の memory usage を取得します。

入力引数:

- なし。

引数サンプル:

```json
{}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `WorkingSetBytes`
- `PrivateMemoryBytes`
- `VirtualMemoryBytes`
- `ManagedTotalBytes`
- `HeapSizeBytes`

実行結果サンプル:

```json
{
  "WorkingSetBytes": 123456789,
  "PrivateMemoryBytes": 123456789,
  "ManagedTotalBytes": 12345678
}
```

安全上の注意:

- 読み取り専用です。

### `get_listening_ports`

目的:

`KelpieMCPServer` 実行ホストの listening TCP/UDP port を取得します。

入力引数:

- なし。

引数サンプル:

```json
{}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `Command`
- `Arguments`
- `ExitCode`
- `StandardError`
- `Ports[]`

実行結果サンプル:

```json
{
  "Command": "netstat.exe",
  "Arguments": "-ano",
  "ExitCode": 0,
  "Ports": [
    {
      "Protocol": "TCP",
      "LocalAddress": "127.0.0.1:45432",
      "State": "LISTENING",
      "ProcessId": "1234"
    }
  ]
}
```

安全上の注意:

- 読み取り専用です。

### 環境変数ツール

対象 tool:

- `get_environment_keys`
- `peek_environment_value`
- `set_environment_value`
- `list_persistent_environment_keys`
- `persist_environment_value`
- `remove_persistent_environment_value`

目的:

profile の `Capabilities` と `EnvironmentValues` policy に従って、remote 環境変数の key 表示、値参照、1回だけの一時設定、Kelpie env file への永続化を行います。
`kelpiemcp env put <profile> <key> <value>` で MCP server process のメモリに保存した override がある場合、同じ profile の以後の command 実行時に適用されます。override の値は MCP tool の戻り値には出しません。

入力引数:

- `profileName`: SSH プロファイル名。
- `key`: key 指定が必要な環境変数 tool で使う環境変数名。
- `value`: `set_environment_value` / `persist_environment_value` で使う環境変数値。
- `command`: `set_environment_value` で実行する command。

`get_environment_keys` 呼び出しサンプル:

```json
{
  "name": "get_environment_keys",
  "arguments": {
    "profileName": "vps01"
  }
}
```

`peek_environment_value` 呼び出しサンプル:

```json
{
  "name": "peek_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "PATH"
  }
}
```

`set_environment_value` 呼び出しサンプル:

```json
{
  "name": "set_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "APP_ENV",
    "value": "production",
    "command": "printenv APP_ENV"
  }
}
```

`list_persistent_environment_keys` 呼び出しサンプル:

```json
{
  "name": "list_persistent_environment_keys",
  "arguments": {
    "profileName": "vps01"
  }
}
```

`persist_environment_value` 呼び出しサンプル:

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

`remove_persistent_environment_value` 呼び出しサンプル:

```json
{
  "name": "remove_persistent_environment_value",
  "arguments": {
    "profileName": "vps01",
    "key": "APP_ENV"
  }
}
```

確認文字列:

- なし。

処理内容:

`get_environment_keys` は `AllowPeekEnvironmentKeys` がある場合だけ実行できます。`EnvironmentValues` で `Hidden` にした key は出力から除外します。
`peek_environment_value` は `AllowPeekEnvironmentValues` と、対象 key の `PeekCommon` / `PeekSecret` / `Masked` rule が必要です。
`set_environment_value` は `AllowSetEnvironmentValues` と、対象 key の `SetCommon` / `SetSecret` rule が必要です。`~/.kelpie/.env` が存在する場合は source してから、指定 command の1回の実行にだけ値を付与します。
`list_persistent_environment_keys` は `~/.kelpie/.env` から key 名だけを読み取ります。
`persist_environment_value` は `~/.kelpie/.env` に1つの key/value を保存します。書き込み前に timestamp 付き `.kelpie` backup を作成します。
`remove_persistent_environment_value` は `~/.kelpie/.env` から1つの key を削除します。書き込み前に timestamp 付き `.kelpie` backup を作成します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "set_environment_value",
  "CommandText": "env APP_ENV=(hidden) printenv APP_ENV",
  "ExitCode": 0,
  "StandardOutput": "production\n"
}
```

安全上の注意:

- 環境変数値は secret の可能性があります。raw value を公開文書、公開 issue、公開ログに貼り付けないでください。
- `set_environment_value` は戻り値の `CommandText` で value を `(hidden)` としてマスクします。
- `persist_environment_value` は戻り値の `CommandText` で value を `(hidden)` としてマスクします。
- `Hidden` key は存在しないものとして扱います。`Masked` key は masked output と長さだけを返します。
- `EnvironmentValues` に未定義の key は、key 一覧に表示されることはありますが、値の参照と設定はできません。
- 永続化した値は、shell、cron、service、Kelpie command が次回 `~/.kelpie/.env` を source した時点で反映されます。既存プロセスには自動反映されません。

### `ssh_run_allowed_command`

目的:

指定プロファイルに対し、許可リストに存在する読み取り中心の SSH コマンドを実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `commandName`: 許可済みコマンド名。例: `get_system_info`。
- `arguments`: コマンド引数。省略可。

引数サンプル:

```json
{
  "profileName": "vps01",
  "commandName": "get_system_info",
  "arguments": {}
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_system_info",
  "ExitCode": 0,
  "StandardOutput": "Linux example ...\n"
}
```

未許可 `commandName` の場合:

```json
{
  "ProfileName": "vps01",
  "CommandName": "not_allowed",
  "ExitCode": -1,
  "StandardError": "SSH command is not allowed: not_allowed",
  "Stderr": [
    "SSH command is not allowed: not_allowed"
  ],
  "StderrPlain": [
    "SSH command is not allowed: not_allowed"
  ],
  "Error": "SSH command is not allowed: not_allowed"
}
```

### `ssh_run_remote_operation`

目的:

保存済み profile 名を使わず、1回の SSH 操作入力である `SshRemoteOperation` を直接実行します。

入力引数:

- `operation`: `endpoint` / `credential` / `policy` / `operation` / `options` / 任意の `target` を持つ SSH remote operation。

引数サンプル:

```json
{
  "operation": {
    "endpoint": {
      "host": "203.0.113.10",
      "port": 22
    },
    "credential": {
      "user_name": "deploy",
      "kind": "private_key",
      "private_key_path": "id_ed25519"
    },
    "policy": {
      "mode": "maintenance",
      "roles": ["web_admin"],
      "allowed_roots": [
        {
          "path": "/var/www/example",
          "access": ["read", "list", "write", "cd"]
        }
      ],
      "special_paths": [
        {
          "pattern": "**/.env",
          "action": "deny"
        }
      ]
    },
    "operation": {
      "kind": "managed",
      "name": "service_status",
      "arguments": {
        "service": "nginx"
      }
    },
    "options": {
      "timeout_seconds": 30,
      "correlation_id": "op-example"
    },
    "target": {
      "os_family": "debian",
      "package_manager": "apt"
    }
  }
}
```

確認文字列:

- operation が呼び出す managed command の risk level に従います。

戻り値:

- `SshRemoteOperationToolResult`

安全上の注意:

- `operation.kind` が `managed` の場合も、既存の許可コマンド catalog と policy 評価を通過したコマンドだけを実行します。
- `operation.kind` が `raw` の場合は raw shell policy を通過した command text だけを実行します。

安全上の注意:

- `service_config_*`, `service_logfile_*`, `web_file_*`, `web_change_*` は専用 tool から呼び出します。
- `support_report_collect`, `audit_*`, 確認必須の maintenance command は専用 tool から呼び出します。
- 実行可能な `commandName` はプロファイルと provider の許可リストに制限されます。

### `ssh_get_capabilities`

目的:

指定プロファイルへ接続した後、対象 profile の OS family、許可済み command、Kelpie MCP tool の実行可否を読み取り専用で確認します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`get_os_release` を固定 probe として実行し、profile 設定と provider の許可リストから、利用可能な command と MCP tool を返します。

戻り値:

- `SshCapabilityResult`
- `ssh_file_export` は、少なくとも1つの `AllowedRoots` rule が `@Read` と `@Export` の両方を許可する場合に利用可能として返します。

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "OsFamily": "alma",
  "PackageManager": "dnf",
  "ProbeSucceeded": true,
  "ProbeCommandName": "get_os_release",
  "ProbeCommandText": "cat /etc/os-release",
  "Commands": [
    { "CommandName": "pkg_search", "RiskLevel": "ReadOnly", "RequiresConfirmation": false }
  ],
  "Tools": [
    { "ToolName": "ssh_pkg_search", "CommandName": "pkg_search", "Available": true }
  ]
}
```

安全上の注意:

- 読み取り専用です。package install、service 変更、sudo、raw shell fallback は行いません。
- MCP の `tools/list` は静的な製品機能一覧であり、この tool は profile ごとの動的可否確認として使います。
- capability は実行時点の診断結果であり、実行 tool 側でも同じ前提を再検証します。
- `available: false` の tool を呼び出した場合は、KelpieMCPServer が構造化エラーまたは失敗結果を返します。MCP クライアントは勝手に代替コマンドや install を実行せず、ユーザーへ理由と選択肢を説明します。

### `get_target_inventory`

目的:

指定プロファイルの OS 基本情報、helper、software の availability と version を読み取り専用で一括取得します。
`python3`、`php`、`node`、`systemctl`、`journalctl`、`findmnt`、`ss`、`ip` などの optional helper / OS 標準 command の有無も確認します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps02"
}
```

確認文字列:

- なし。

処理内容:

成功結果はMCP serverのmemoryに60秒間cacheします。接続失敗、timeout、cancellation、probe response不正はcacheしません。`profile_reload`成功時はcacheを破棄します。cache hitでも認可を毎回評価し、結果をSSH profile fileやtrust storeへ書き戻しません。

対象 SSH profile で `target_inventory` を実行し、`/etc/os-release` と固定コマンドの version 出力を読み取ります。各 helper / software command は約8秒で打ち切り、コマンド単位の失敗は `Not Available` として返します。検出結果は実行時点の結果として扱い、SSH profile file へ書き戻しません。SSH 接続または OS probe に失敗した場合のみ tool 全体を失敗扱いにします。

戻り値:

- `TargetInventoryResult`
- `Cached`はprocess内cacheから返した場合に`true`、`CheckedAt`はUTCのprobe実施時刻です。

実行結果サンプル:

```json
{
  "Profile": "vps02",
  "Os": {
    "Family": "alma",
    "Name": "AlmaLinux",
    "Version": "9.6",
    "PackageManager": "dnf"
  },
  "Helpers": [
    {
      "Name": "Python",
      "Executable": "python3",
      "Status": "Available",
      "Version": "3.9.21",
      "Detail": "Python 3.9.21",
      "ExitCode": 0
    },
    {
      "Name": "PHP",
      "Executable": "php",
      "Status": "Not Available",
      "Version": "",
      "Detail": "command not found",
      "ExitCode": 127
    }
  ],
  "Software": [
    {
      "Name": "nginx",
      "Executable": "nginx",
      "Status": "Available",
      "Version": "1.24.0",
      "Detail": "nginx version: nginx/1.24.0",
      "ExitCode": 0
    }
  ]
}
```

安全上の注意:

- 読み取り専用です。package install、service 変更、sudo、raw shell fallback は行いません。
- `Detail` は stdout / stderr の最初の有効行だけです。file 本文、秘密鍵、パスワード、raw log body は返しません。

### `ssh_get_system_info`

目的:

指定プロファイルで `get_system_info` を実行します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_system_info",
  "ExitCode": 0,
  "StandardOutput": "Linux example ...\n"
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_os_release`

目的:

指定プロファイルで `get_os_release` を実行し、`/etc/os-release` を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`cat /etc/os-release` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_os_release",
  "ExitCode": 0,
  "StandardOutput": "NAME=\"AlmaLinux\"\\nVERSION_ID=\"9.6\"\\n..."
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_uptime`

目的:

指定プロファイルで `get_uptime` を実行し、稼働時間と load average を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`uptime` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_uptime",
  "ExitCode": 0,
  "StandardOutput": " 12:34:56 up 10 days,  1 user,  load average: 0.00, 0.01, 0.05\\n"
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_disk_usage`

目的:

指定プロファイルで `get_disk_usage` を実行します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_disk_usage",
  "ExitCode": 0,
  "StandardOutput": "Filesystem      Size  Used Avail Use% Mounted on\n..."
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_memory_usage`

目的:

指定プロファイルで `get_memory_usage` を実行します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_memory_usage",
  "ExitCode": 0,
  "StandardOutput": "               total        used        free\nMem:            1780         420         190\n"
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_process_summary`

目的:

指定プロファイルで `get_process_summary` を実行し、CPU またはメモリ使用量順のプロセス概要を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `sortBy`: 並び順。`cpu` または `memory`。省略時は `cpu`。
- `limit`: 最大取得プロセス行数。省略時は `10`、最大3桁。

引数サンプル:

```json
{
  "profileName": "vps01",
  "sortBy": "cpu",
  "limit": "10"
}
```

確認文字列:

- なし。

処理内容:

固定の shell wrapper から `ps -eo pid,ppid,user,comm,%cpu,%mem --sort=<sort>` を実行し、ヘッダーと先頭 `limit` 件を返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_process_summary",
  "ExitCode": 0,
  "StandardOutput": "PID PPID USER COMMAND %CPU %MEM\\n..."
}
```

安全上の注意:

- 読み取り専用です。
- `sortBy` と `limit` は provider の引数検証を通過する必要があります。
- 任意の `ps` オプションは受け付けません。

### `ssh_get_inode_usage`

目的:

指定プロファイルで `get_inode_usage` を実行し、inode 使用量を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`df -ih` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_mounts`

目的:

指定プロファイルで `get_mounts` を実行し、mount 状態を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`findmnt -rno TARGET,SOURCE,FSTYPE,OPTIONS` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_network_addresses`

目的:

指定プロファイルで `get_network_addresses` を実行し、network interface と address 情報を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`ip addr show` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。
- IP address や interface 名には環境情報が含まれるため、公開ログへ転記する場合は注意します。

### `ssh_get_routes`

目的:

指定プロファイルで `get_routes` を実行し、routing table を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`ip route show` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。
- gateway や private address などの環境情報を含む可能性があります。

### `ssh_get_listening_ports`

目的:

指定プロファイルで `get_listening_ports` を実行します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_listening_ports",
  "ExitCode": 0,
  "StandardOutput": "Netid State  Recv-Q Send-Q Local Address:Port Peer Address:Port\n..."
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_dns_config`

目的:

指定プロファイルで `get_dns_config` を実行し、DNS resolver 設定を取得します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

`cat /etc/resolv.conf` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。
- DNS server や search domain などの環境情報を含む可能性があります。

### `ssh_cron_list`

目的:

指定プロファイルで `cron_list` を実行し、system cron と現在の SSH user の crontab を読み取り専用で一覧化します。`runUser` を指定した場合は、その user の crontab だけを一覧化します。

入力引数:

- `profileName`: SSH プロファイル名。
- `limit`: 最大取得行数。省略時は `100`、最大 `200`。
- `runUser`: crontab を読む user。初期値はなし。指定時は `sudo -n` で実行するため、sudo を許可する Mode が必要です。

引数サンプル:

```json
{
  "profileName": "vps01",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `/etc/crontab`、`/etc/cron.d/*` の通常ファイル、現在 user の `crontab -l` を読み取り、コメント行と空行を除いて `limit` 件まで返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`
- stdout の各行は `<読み取り元>:<cron の行>` です。Kelpie が管理する行は `# kelpie-managed:<targetType>:<runUser>` で終わり、`jobName` が `default` 以外の場合は `:<jobName>` が続きます。

安全上の注意:

- 読み取り専用です。
- 任意 path は指定できません。
- 指定した user の crontab を読めない場合は失敗を返します。crontab がない場合は空の結果を返します。

### `ssh_cron_validate`

目的:

指定プロファイルで `cron_validate` を実行し、cron 式、実行 user、command、log path の妥当性を実変更なしで検証します。

入力引数:

- `profileName`: SSH プロファイル名。
- `cronExpression`: 5 field cron expression。
- `runUser`: 実行 user 名。
- `command`: 検証対象 command text。
- `logPath`: `/var/log/` 配下の log path。

引数サンプル:

```json
{
  "profileName": "vps01",
  "cronExpression": "*/5 * * * *",
  "runUser": "deploy",
  "command": "/usr/local/bin/job --once",
  "logPath": "/var/log/kelpie/job.log"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper で引数形式を検証し、`valid=true` または `valid=false` を返します。cron file への書き込みは行いません。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- `command` は検証対象文字列として扱い、実行しません。
- 危険文字を含む引数は SSH 実行前に拒否します。

### `ssh_cron_check_write`

目的:

cron 変更前に、対象、実行 user、cron 式、command、log path、確認文字列、rollback 可否を実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `system`。
- `runUser`: cron 実行 user。
- `cronExpression`: 5 field cron 式。
- `command`: 実行 command。危険文字は拒否。
- `logPath`: `/var/log/` 配下の log path。
- `jobName`: 同じ対象・同じ user の cron を区別するジョブ名。`a-z`、`0-9`、`_`、`-` で32文字まで。初期値は `default` で、ジョブ名に対応する前に書いた cron も `default` として扱います。

確認文字列:

- なし。この tool は実変更しません。

戻り値:

- `SshToolResult`
- stdout に `targetType`, `target`, `runUser`, `jobName`, `userExists`, `entryExists`, `requiresConfirmation`, `confirmation`, `rollbackSupported` を含みます。
- `entryExists=true` は、書き込むと既存の cron を置き換えることを示します。他の user の crontab は読まないため `unknown` になります。

安全上の注意:

- cron file や user crontab は変更しません。
- cron 本文や既存 crontab 本文は返しません。

### `ssh_cron_write`

目的:

確認済みの cron 変更を適用し、rollback 用 backup を作成します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `system`。
- `runUser`: cron 実行 user。
- `cronExpression`: 5 field cron 式。
- `command`: 実行 command。危険文字は拒否。
- `logPath`: `/var/log/` 配下の log path。
- `confirmation`: 下記の確認文字列。
- `jobName`: 同じ対象・同じ user の cron を区別するジョブ名。`a-z`、`0-9`、`_`、`-` で32文字まで。初期値は `default` で、ジョブ名に対応する前に書いた cron も `default` として扱います。

確認文字列:

- `jobName` が `default` の場合: `cron_write:<targetType>:<runUser>`
- それ以外の場合: `cron_write:<targetType>:<runUser>:<jobName>`

戻り値:

- `SshToolResult`
- stdout に `targetType`, `target`, `runUser`, `jobName`, `replaced`, `changed`, `backupPath`, `rollbackConfirmation`, `standardErrorSummary` を含みます。
- 変更に失敗した場合は `changed=false` と 0 以外の `ExitCode` を返します。

安全上の注意:

- `targetType`、`runUser`、`jobName` がすべて同じ cron だけを置き換えます。ほかの行とコメントは変更しません。
- 現在の crontab を読めない場合は書き込みません。
- `sudo -n` で実行します。sudo 権限がない場合は失敗します。
- 既存 crontab / cron file 本文は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_cron_remove`

目的:

Kelpie が管理する cron 1件を削除し、rollback 用 backup を作成します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `system`。
- `runUser`: cron 実行 user。
- `confirmation`: 下記の確認文字列。
- `jobName`: 同じ対象・同じ user の cron を区別するジョブ名。`a-z`、`0-9`、`_`、`-` で32文字まで。初期値は `default` で、ジョブ名に対応する前に書いた cron も `default` として扱います。

確認文字列:

- `jobName` が `default` の場合: `cron_remove:<targetType>:<runUser>`
- それ以外の場合: `cron_remove:<targetType>:<runUser>:<jobName>`

戻り値:

- `SshToolResult`
- stdout に `targetType`, `target`, `runUser`, `jobName`, `entryExists`, `changed`, `backupPath`, `rollbackConfirmation`, `standardErrorSummary` を含みます。
- 対象の cron がない場合は `entryExists=false`、`changed=false`、`ExitCode` 2 を返します。

安全上の注意:

- 指定した cron だけを削除します。元に戻すには、同じ `jobName` で `ssh_cron_rollback` を実行します。
- 一時的に止める場合は、削除してから後で rollback します。
- `sudo -n` で実行します。sudo 権限がない場合は失敗します。
- backup 本文や cron 本文は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_cron_rollback`

目的:

指定した cron 1件を、最後に書き込みまたは削除をする前の状態へ戻します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `system`。
- `runUser`: cron 実行 user。
- `confirmation`: 下記の確認文字列。
- `jobName`: 同じ対象・同じ user の cron を区別するジョブ名。`a-z`、`0-9`、`_`、`-` で32文字まで。初期値は `default` で、ジョブ名に対応する前に書いた cron も `default` として扱います。

確認文字列:

- `jobName` が `default` の場合: `cron_rollback:<targetType>:<runUser>`
- それ以外の場合: `cron_rollback:<targetType>:<runUser>:<jobName>`

戻り値:

- `SshToolResult`
- stdout に `targetType`, `target`, `runUser`, `jobName`, `backupExists`, `restored`, `standardErrorSummary` を含みます。

安全上の注意:

- 指定した cron だけを戻します。最後の書き込みで追加した cron の場合は削除します。その後に変更したほかの行は残ります。
- 戻せるのは cron ごとに直前の1回分です。
- `sudo -n` で実行します。sudo 権限がない場合は失敗します。
- backup 本文や cron 本文は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_cert_inspect`

目的:

指定プロファイルで `cert_inspect` を実行し、証明書の issuer、subject、有効期限、SAN を確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `path`: 証明書 file path。`/etc/letsencrypt/live/`、`/etc/letsencrypt/archive/`、`/etc/ssl/`、`/etc/pki/` 配下の `.pem` / `.crt` / `.cer` のみ。

引数サンプル:

```json
{
  "profileName": "vps01",
  "path": "/etc/letsencrypt/live/example.invalid/fullchain.pem"
}
```

確認文字列:

- なし。

処理内容:

`openssl x509 -noout` で公開証明書情報だけを出力します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- 任意 path は受け付けません。
- file 本文をそのまま `cat` しません。

### `ssh_cert_expiry_check`

目的:

指定プロファイルで `cert_expiry_check` を実行し、証明書が指定日数後も有効か確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `path`: 証明書 file path。`ssh_cert_inspect` と同じ制限。
- `days`: 確認する残存日数。省略時は `30`、最大 `3650`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "path": "/etc/pki/tls/certs/example.crt",
  "days": "30"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `openssl x509 -checkend` を実行し、openssl の仕様どおり有効なら `ExitCode: 0`、期限不足なら非0を返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- 任意 path は受け付けません。

### `ssh_user_list`

目的:

指定プロファイルで `user_list` を実行し、ローカル user の UID、GID、home directory、login shell を一覧化します。

入力引数:

- `profileName`: SSH プロファイル名。
- `limit`: 最大取得 user 数。省略時は `100`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `getent passwd` を読み取り、ローカル user 情報を `limit` 件まで返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- パスワード hash や shadow 情報は読み取りません。

### `ssh_user_info`

目的:

指定プロファイルで `user_info` を実行し、1 user の UID、GID、primary group、supplementary groups、home directory、login shell を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: user 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "user": "deploy"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `getent passwd` / `getent group` を使い、指定 user の公開アカウント情報だけを返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- パスワード hash や shadow 情報は読み取りません。
- user 名は provider の安全な名前 pattern に制限されます。

### `ssh_group_list`

目的:

指定プロファイルで `group_list` を実行し、ローカル group の GID と member 名を bounded list で取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `limit`: 最大取得 group 数。省略時は `100`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `getent group` を読み取り、group 情報を `limit` 件まで返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- group 名、GID、member 名だけを返します。

### `ssh_group_info`

目的:

指定プロファイルで `group_info` を実行し、1 group の GID と member 名を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `group`: group 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "group": "wheel"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `getent group` で指定 group を検索し、GID と member 名を返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- group 名は provider の安全な名前 pattern に制限されます。

### `ssh_sudoers_check`

目的:

指定プロファイルで `sudoers_check` を実行し、1 user または group の sudoers 関連 evidence を本文なしで要約します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `group`。
- `name`: user 名または group 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "targetType": "user",
  "name": "deploy"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `getent` / `id` と、読み取り可能な `/etc/sudoers` / `/etc/sudoers.d/*` の非コメント行を確認し、存在有無、admin group 該当、sudoers match 件数、match source path だけを返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- sudoers file の本文や rule 内容は返しません。
- sudoers file が現在 user から読めない場合、読める範囲だけで要約します。

### `ssh_user_usage_check`

目的:

指定 user または group が service、cron owner、主要 path の owner として使われている可能性を要約します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `group`。
- `name`: user 名または group 名。
- `limit`: 最大確認件数。省略時は `50`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "targetType": "user",
  "name": "deploy",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `getent` / `systemctl` / `find` / `stat` を使い、user / group の存在、systemd service の `User` / `Group` / `SupplementaryGroups`、主要 root 配下の owner/group 該当件数を bounded scan で確認します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- file 内容、cron 本文、service unit 本文は返しません。
- scan は固定 root と `limit` により制限され、symlink を追跡しません。

### `ssh_user_check_group_change`

目的:

既存 user の supplementary groups 変更前に、追加・削除される group、存在しない group、確認文字列、rollback 可否を実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: 対象 user。
- `groups`: comma 区切りの group 名。
- `mode`: `append` または `replace`。省略時は `append`。

確認文字列:

- なし。この tool は実変更しません。

戻り値:

- `SshToolResult`
- stdout に `exists`, `requestedGroups`, `missingGroups`, `groupsToAdd`, `groupsToRemove`, `confirmation`, `rollbackSupported` を含みます。

安全上の注意:

- user group は変更しません。
- user 追加、削除、password 変更は対象外です。

### `ssh_user_apply_group_change`

目的:

既存 user の supplementary groups を確認付きで変更し、rollback 用 backup を作成します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: 対象 user。
- `groups`: comma 区切りの group 名。
- `mode`: `append` または `replace`。
- `confirmation`: `user_apply_group_change:<user>:<mode>:<groups>`。

確認文字列:

- `user_apply_group_change:<user>:<mode>:<groups>`

戻り値:

- `SshToolResult`
- stdout に `user`, `mode`, `currentGroupCount`, `requestedGroupCount`, `missingGroups`, `changed`, `backupPath`, `rollbackConfirmation`, `standardErrorSummary` を含みます。

安全上の注意:

- `sudo -n usermod` 相当の変更を行います。
- group 名や既存 group 本文は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_user_rollback_group_change`

目的:

`ssh_user_apply_group_change` が作成した最新 backup から user の supplementary groups を rollback します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: 対象 user。
- `confirmation`: `user_rollback_group_change:<user>`。

確認文字列:

- `user_rollback_group_change:<user>`

戻り値:

- `SshToolResult`
- stdout に `user`, `backupExists`, `restoredGroupCount`, `restored`, `standardErrorSummary` を含みます。

安全上の注意:

- `sudo -n usermod` 相当の変更を行います。
- backup 本文や group 一覧本文は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_user_check_permission_change`

目的:

既存 user の shell / login 可否 / sudo evidence 変更前に、現在 shell、変更候補、sudoers evidence 件数、確認文字列を実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: 対象 user。
- `shell`: `/bin`, `/sbin`, `/usr/bin`, `/usr/sbin` 配下の shell path。
- `login`: `enabled`, `disabled`, `unchanged`。省略時は `unchanged`。
- `sudo`: `present`, `absent`, `unchanged`。省略時は `unchanged`。

確認文字列:

- なし。この tool は実変更しません。

戻り値:

- `SshToolResult`
- stdout に `exists`, `currentShell`, `requestedShell`, `shellExists`, `loginTarget`, `sudoTarget`, `sudoersMatches`, `confirmation`, `rollbackSupported` を含みます。

安全上の注意:

- shell、login、sudoers は変更しません。
- sudoers 本文や rule 内容は返しません。

### `ssh_user_apply_permission_change`

目的:

既存 user の login shell、login lock 状態、Kelpie 管理 sudoers entry を確認付きで変更し、rollback 用 backup を作成します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: 対象 user。
- `shell`: `/bin`, `/sbin`, `/usr/bin`, `/usr/sbin` 配下の shell path。
- `login`: `enabled`, `disabled`, `unchanged`。
- `sudo`: `present`, `absent`, `unchanged`。
- `confirmation`: `user_apply_permission_change:<user>:<shell>:<login>:<sudo>`。

確認文字列:

- `user_apply_permission_change:<user>:<shell>:<login>:<sudo>`

戻り値:

- `SshToolResult`
- stdout に `user`, `shellChanged`, `loginChanged`, `sudoChanged`, `backupPath`, `rollbackConfirmation`, `standardErrorSummary` を含みます。

安全上の注意:

- `sudo -n usermod` と `/etc/sudoers.d/kelpie-<user>` への変更を行います。
- `sudo=present` は Kelpie 管理 sudoers entry を作成し、`visudo -cf` で検証してから反映します。
- sudoers 本文、backup 本文、既存 sudoers rule 内容は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_user_rollback_permission_change`

目的:

`ssh_user_apply_permission_change` が作成した最新 backup から user の shell、login lock 状態、Kelpie 管理 sudoers entry を rollback します。

入力引数:

- `profileName`: SSH プロファイル名。
- `user`: 対象 user。
- `confirmation`: `user_rollback_permission_change:<user>`。

確認文字列:

- `user_rollback_permission_change:<user>`

戻り値:

- `SshToolResult`
- stdout に `user`, `backupExists`, `shellRestored`, `loginRestored`, `sudoRestored`, `restored`, `standardErrorSummary` を含みます。

安全上の注意:

- `sudo -n usermod` と `/etc/sudoers.d/kelpie-<user>` への変更を行います。
- backup 本文、sudoers 本文、既存 sudoers rule 内容は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_user_file_ownership_check`

目的:

指定 user または group が、許可された root 配下の file / directory owner として使われているか bounded scan で確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `group`。
- `name`: user 名または group 名。
- `scanRoot`: scan root。`/etc`、`/home`、`/opt`、`/srv`、`/var`、`/var/log`、`/var/www` 配下の安全な path のみ。
- `depth`: 最大深さ。省略時は `2`、最大 `5`。
- `limit`: 最大一致件数。省略時は `50`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "targetType": "group",
  "name": "www-data",
  "scanRoot": "/var/www",
  "depth": "2",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `find` / `stat` / `getent` を使い、`scanRoot` 配下を `depth` と `limit` の範囲で確認し、owner / group が一致した path と owner/group 名を返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- file 本文は読みません。
- symlink は追跡せず、任意 root や `/root` は受け付けません。

### `ssh_user_service_usage_check`

目的:

指定 user または group が systemd service の実行 user / group として参照されているか確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `targetType`: `user` または `group`。
- `name`: user 名または group 名。
- `limit`: 最大確認 service 数。省略時は `50`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "targetType": "user",
  "name": "deploy",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

`systemctl list-units --type=service` で得た service を `limit` 件まで確認し、`systemctl show` の `User` / `Group` / `SupplementaryGroups` の一致だけを返します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- unit file 本文は返しません。
- service 数は `limit` で制限されます。

### `ssh_service_residual_config_check`

目的:

service uninstall 前後に、関連しやすい unit file、設定 path、log path、data directory、runtime directory の存在を確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。
- `limit`: 最大確認 path 数。省略時は `50`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "limit": "50"
}
```

確認文字列:

- なし。

処理内容:

service 名から base name を作り、`/etc/systemd/system`、`/usr/lib/systemd/system`、`/lib/systemd/system`、`/etc/<base>`、`/etc/<base>.conf`、`/etc/<base>.d/*`、`/var/lib/<base>`、`/var/log/<base>`、`/run/<base>` の存在と種別だけを返します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- file 本文や設定本文は返しません。
- service 名は provider の安全な service name pattern に制限されます。

### `ssh_support_report_collect`

目的:

秘密情報を除外したサポート用状態レポートを読み取り専用で収集します。

入力引数:

- `profileName`: SSH プロファイル名。
- `limit`: 各 bounded section の最大行数。省略時は `20`、最大 `200`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "limit": "20"
}
```

確認文字列:

- なし。

処理内容:

kernel、OS release の公開フィールド、uptime、memory summary、disk summary、failed service 名の要約を収集します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- host 名、IP address、SSH user 名、DNS server、file 本文、設定本文、log 本文は収集対象にしません。
- disk summary は filesystem 種別、容量、使用量、mount target に限定し、source device 名は返しません。
- sanitized result を維持するため、`ssh_run_allowed_command` 経由では実行できません。

### `ssh_firewall_status`

目的:

firewalld / ufw の有無と有効状態を、rule 本文なしの要約として確認します。

入力引数:

- `profileName`: SSH プロファイル名。

確認文字列:

- なし。

戻り値:

- `SshToolResult`
- stdout に `firewalldAvailable`, `ufwAvailable`, `firewalldState`, `firewalldDefaultZone`, `firewalldServiceCount`, `ufwStatusLineCount` を含みます。

安全上の注意:

- 読み取り専用です。
- firewall rule 本文、送信元 IP、port rule の詳細は返しません。

### `ssh_firewall_check_rule`

目的:

firewalld rule 変更前に、対象 rule の存在状態と確認文字列を実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `action`: `add` または `remove`。
- `target`: `service` または `port`。
- `value`: service 名、または `443/tcp` のような port/protocol。
- `zone`: firewalld zone。省略時は `public`。
- `permanent`: `true` または `false`。省略時は `false`。

確認文字列:

- なし。この tool は実変更しません。

戻り値:

- `SshToolResult`
- stdout に `firewalldAvailable`, `firewalldState`, `rulePresent`, `confirmation` を含みます。

安全上の注意:

- firewalld rule は変更しません。
- `target` と `value` は固定形式に制限されます。

### `ssh_firewall_apply_rule`

目的:

`ssh_firewall_check_rule` で確認した firewalld rule 変更を、確認文字列一致時のみ適用します。

入力引数:

- `profileName`: SSH プロファイル名。
- `action`: `add` または `remove`。
- `target`: `service` または `port`。
- `value`: service 名、または `443/tcp` のような port/protocol。
- `zone`: firewalld zone。
- `permanent`: `true` または `false`。
- `confirmation`: `firewall_apply_rule:<action>:<target>:<value>:<zone>:<permanent>`。

確認文字列:

- `firewall_apply_rule:<action>:<target>:<value>:<zone>:<permanent>`

戻り値:

- `SshToolResult`
- stdout に `firewalldAvailable`, `applyExitCode`, `changed`, `standardErrorSummary` を含みます。

安全上の注意:

- `sudo -n firewall-cmd` 相当の変更を行います。
- firewalld がない場合は `ExitCode: 127` の妥当な失敗になります。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_backup_plan_check`

目的:

provider-approved root の backup 対象範囲を bounded scan し、件数、推定 byte 数、確認文字列を実 backup なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `scanRoot`: `/etc`, `/home`, `/opt`, `/srv`, `/var`, `/var/log`, `/var/www` 配下の許可 root。
- `depth`: scan depth。省略時は `2`、最大 `5`。
- `limit`: 最大確認 entry 数。省略時は `100`、最大 `200`。

確認文字列:

- なし。この tool は実 backup を作成しません。

戻り値:

- `SshToolResult`
- stdout に `scanRoot`, `exists`, `entriesScanned`, `files`, `directories`, `symlinks`, `estimatedBytes`, `confirmation` を含みます。

安全上の注意:

- file 本文と file 名一覧は返しません。
- symlink は追跡しません。

### `ssh_backup_run`

目的:

provider-approved root を bounded scan し、確認文字列一致時のみ `/var/backups/kelpie/run` 配下へ backup archive を作成します。

入力引数:

- `profileName`: SSH プロファイル名。
- `scanRoot`: `/etc`, `/home`, `/opt`, `/srv`, `/var`, `/var/log`, `/var/www` 配下の許可 root。
- `depth`: scan depth。最大 `5`。
- `limit`: 最大 archive 対象 file 数。最大 `200`。
- `confirmation`: `backup_run:<scanRoot>`。

確認文字列:

- `backup_run:<scanRoot>`

戻り値:

- `SshToolResult`
- stdout に `backupCreated`, `backupPath`, `entriesAdded`, `bytesAdded`, `archiveReadable` を含みます。

安全上の注意:

- `sudo -n` で実行し、archive path は `/var/backups/kelpie/run` に固定します。
- symlink は追跡せず、リンクのまま保存して `symlinksAdded` に数えます。
- `scanRoot` には `/etc/php-fpm.conf` のような単独ファイルも指定できます。`scanRoot` 自体が symlink の場合は拒否し、リンク先を返します。
- `limit` に達して残りを保存しなかった場合は `limitReached=true` を返します。
- archive を読めるのは root と、実行したアカウントのグループだけです（`0640`）。
- file 本文、file 名一覧、archive entry 名は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_backup_verify`

目的:

`/var/backups/kelpie` 配下の許可 archive path について、存在、size、archive として読み取れるかを確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `backupPath`: `/var/backups/kelpie` 配下の `.tar`, `.tgz`, `.tar.gz` archive path。

確認文字列:

- なし。

戻り値:

- `SshToolResult`
- stdout に `exists`, `size`, `archiveReadable`, `verifyExitCode`, `standardErrorSummary` を含みます。

安全上の注意:

- archive entry 名や file 本文は返しません。
- backup archive は変更しません。

### `ssh_audit_verify`

目的:

Kelpie audit log の hash chain を、log 本文なしで検証します。

入力引数:

- `profileName`: SSH プロファイル名。
- `logPath`: `/var/log/kelpie` 配下の `.log` file。省略時は `/var/log/kelpie/audit.log`。
- `limit`: 最大確認 record 数。省略時は `100`、最大 `200`。

確認文字列:

- なし。

戻り値:

- `SshToolResult`
- stdout に `exists`, `linesScanned`, `jsonLines`, `missingHashFields`, `chainBreaks` を含みます。

安全上の注意:

- KelpieSSH自身はhash chain付きのlog fileを書きません。別のツールが作成していなければ `exists=false` が正常です。KelpieSSHの記録は `ssh_audit_export` で読みます。
- 読み取り専用です。
- log 本文、実ホスト名、IP、ユーザー名、秘密情報は返しません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_audit_export`

目的:

対象サーバーの Kelpie 監査記録を出力します。

監査記録の所在:

- PC側: すべてのツール呼び出し、SSHコマンドの開始と終了（終了コード、所要時間）、秘密値を伏せたターミナル入力は、MCPを動かすPCの `<導入先>/logs/kelpiemcp.log` に残ります。
- サーバー側: 特権の保守操作、ローカルRPMの導入、helperの更新は、開始と終了を system journal（`kelpie-audit`、`kelpie-helper-update`）に記録します。その他の特権コマンドは、journalに `sudo` の記録としてだけ残ります。

入力引数:

- `profileName`: SSH プロファイル名。
- `logPath`: `journal`（既定）はsystem journalの新しい記録、`/var/log/kelpie` 配下の `.log` file はそのfileの sanitized summary。KelpieSSH自身はこのfileを書きません。
- `limit`: 最大 export record 数。省略時は `100`、最大 `200`。

確認文字列:

- なし。

戻り値:

- `SshToolResult`
- `journal` の場合、stdout に `journalAvailable`, `journalPersistent`, `readable`, `record`, `records` を含みます。`journalPersistent=false` は、再起動で記録が消えることを示します。
- file の場合、stdout に `exportVersion`, `exists`, `record`, `records` を含みます。

安全上の注意:

- 読み取り専用です。
- `journal` にはsudo権限と、`Maintenance` または `Expert` modeのプロファイルが必要です。同じタグは誰でも書けるため、rootが書いた記録だけを返します。記録には操作、対象、SHA-256、終了コード、SSHユーザー名が含まれ、host名は含みません。
- file の場合、allowlist された `timestamp`, `eventType`, `toolName`, `commandName`, `exitCode`, `result`, `riskLevel` だけを出力します。
- file の場合、raw log body、秘密情報、host 名、IP、SSH user 名は出力対象にしません。
- `ssh_run_allowed_command` 経由では実行できません。

### `ssh_check_http_local`

目的:

指定プロファイルで `check_http_local` を実行し、SSH 先自身の `127.0.0.1:<port>` の HTTP 応答を確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `port`: local TCP port。数字のみ、最大5桁。

引数サンプル:

```json
{
  "profileName": "vps01",
  "port": "80"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `curl` または `wget` を使い、`http://127.0.0.1:<port>/` だけを確認します。任意 host や任意 URL は受け付けません。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の local HTTP probe です。
- 応答本文は読み取らず、HTTP status と content type だけを返します。

### `ssh_check_tcp_connect_local`

目的:

指定プロファイルで `check_tcp_connect_local` を実行し、SSH 先自身の `127.0.0.1:<port>` へ TCP connect できるか確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `port`: local TCP port。数字のみ、最大5桁。

引数サンプル:

```json
{
  "profileName": "vps01",
  "port": "22"
}
```

確認文字列:

- なし。

処理内容:

固定 shell wrapper から `nc` または `bash` の `/dev/tcp` を使い、`127.0.0.1:<port>` だけへ接続確認します。任意 host は受け付けません。`python3` は必要ありません。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用の local TCP probe です。
- 外部 host への接続確認には使いません。

### `ssh_get_failed_services`

目的:

指定プロファイルで `get_failed_services` を実行します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "get_failed_services",
  "ExitCode": 0,
  "StandardOutput": "0 loaded units listed.\n"
}
```

安全上の注意:

- 読み取り専用の許可済み SSH 診断です。

### `ssh_get_journal_recent`

目的:

指定プロファイルで `get_journal_recent` を実行し、service を限定しない直近 journal を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `lines`: 取得行数。省略時は `50`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "lines": "50"
}
```

確認文字列:

- なし。

処理内容:

`journalctl -n {lines} --no-pager` を許可済み SSH 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- service を限定しない journal には環境情報が含まれる可能性があるため、既定行数は小さめにしています。
- `lines` は provider の引数検証を通過する必要があります。

### `ssh_service_status`

目的:

指定 systemd service の status を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。例: `nginx.service`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service"
}
```

確認文字列:

- なし。

処理内容:

`systemctl status {service} --no-pager` を許可済み SSH command として実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "service_status",
  "ExitCode": 0,
  "StandardOutput": "nginx.service - The nginx HTTP and reverse proxy server\\n..."
}
```

安全上の注意:

- 読み取り専用です。
- `service` は systemd service 名として安全な文字種に制限されます。

### `ssh_service_is_active`

目的:

指定 systemd service の active 状態を簡易確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。例: `nginx.service`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service"
}
```

確認文字列:

- なし。

処理内容:

`systemctl is-active {service}` を許可済み SSH command として実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "service_is_active",
  "ExitCode": 0,
  "StandardOutput": "active\\n"
}
```

安全上の注意:

- 読み取り専用です。
- inactive / failed / unknown の場合、systemctl の仕様に従って非0終了コードが返ることがあります。
- `service` は systemd service 名として安全な文字種に制限されます。

### `ssh_service_is_enabled`

目的:

指定 systemd service の enable 状態を簡易確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。例: `nginx.service`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service"
}
```

確認文字列:

- なし。

処理内容:

`systemctl is-enabled {service}` を許可済み SSH command として実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "service_is_enabled",
  "ExitCode": 0,
  "StandardOutput": "enabled\\n"
}
```

安全上の注意:

- 読み取り専用です。
- disabled / static / masked / unknown の場合、systemctl の仕様に従って非0終了コードが返ることがあります。
- `service` は systemd service 名として安全な文字種に制限されます。

### `ssh_list_services`

目的:

systemd service unit 一覧を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `state`: systemd state filter。省略時は `running`。
- `limit`: 最大取得行数。省略時は `100`、最大3桁。

引数サンプル:

```json
{
  "profileName": "vps01",
  "state": "running",
  "limit": "100"
}
```

確認文字列:

- なし。

処理内容:

固定の shell wrapper から `systemctl list-units --type=service --state=<state> --no-pager --plain --all --no-legend` を実行し、先頭 `limit` 行だけを返します。`python3` は必要ありません。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "list_services",
  "ExitCode": 0,
  "StandardOutput": "nginx.service loaded active running The nginx HTTP and reverse proxy server\\n..."
}
```

安全上の注意:

- 読み取り専用です。
- `state` と `limit` は provider の引数検証を通過する必要があります。

### `ssh_tail_log`

目的:

指定プロファイルで systemd service の recent log を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。例: `nginx.service`。
- `lines`: 取得行数。省略時は `100`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "lines": "100"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "tail_log",
  "ExitCode": 0,
  "StandardOutput": "Jun 14 10:00:00 example nginx[123]: started\n"
}
```

安全上の注意:

- `service` と `lines` は provider の引数検証を通過する必要があります。

### `ssh_terminal_open`

目的:

指定プロファイルで PTY 付き SSH 対話ターミナルを開き、初期画面スナップショットを返します。

入力引数:

- `profileName`: SSH プロファイル名。
- `columns`: PTY の桁数。省略時は既定値。
- `rows`: PTY の行数。省略時は既定値。
- `pixelWidth`: PTY のピクセル幅。省略可。
- `pixelHeight`: PTY のピクセル高さ。省略可。

引数サンプル:

```json
{
  "profileName": "vps01",
  "columns": 120,
  "rows": 40,
  "pixelWidth": 1200,
  "pixelHeight": 800
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- terminal snapshot。

実行結果サンプル:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "Columns": 120,
  "Rows": 40,
  "Text": "deploy@example:~$ ",
  "Connected": true
}
```

安全上の注意:

- 対話ターミナルは raw input を送れるため、利用者操作として扱います。
- `"Terminal": { "Enabled": false }` のプロファイルは拒否します。sudo権限を持つアカウントのプロファイルに使います。

### `ssh_terminal_send`

目的:

既存の SSH 対話ターミナルへ raw input を送り、更新後の画面スナップショットを返します。

入力引数:

- `handle`: `ssh_terminal_open` が返した handle。
- `input`: ターミナルへ送信する raw input。

引数サンプル:

```json
{
  "handle": "term-a1b2c3d4e5f6",
  "input": "pwd\r"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- terminal snapshot。

実行結果サンプル:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "Text": "deploy@example:~$ pwd\r\n/home/deploy\r\ndeploy@example:~$ ",
  "Connected": true
}
```

安全上の注意:

- `input` は対話シェルへ直接送信されます。危険操作の扱いは対話セッションの安全設計に従います。
- 送信前に入力を検査し、rootシェル、パッケージの導入・更新・削除、カーネル・ブート設定の変更、再起動・停止、サービスの停止・再起動は `Terminal input was refused` で拒否します。代わりに専用操作を使ってください。誤操作防止の補助で、セキュリティ境界ではありません。
- 入力はすべて、秘密値の代入を伏せたうえで `kelpiemcp.log` に記録します。パスワード・確認コードの入力欄で打った入力は、長さとハッシュの先頭だけを記録します。

### `ssh_terminal_snapshot`

目的:

既存の SSH 対話ターミナルの現在画面スナップショットを返します。

入力引数:

- `handle`: `ssh_terminal_open` が返した handle。

引数サンプル:

```json
{
  "handle": "term-a1b2c3d4e5f6"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- terminal snapshot。

実行結果サンプル:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "Text": "deploy@example:~$ ",
  "Connected": true
}
```

安全上の注意:

- 読み取り専用です。

### `ssh_terminal_close`

目的:

既存の SSH 対話ターミナルを閉じます。

入力引数:

- `handle`: `ssh_terminal_open` が返した handle。

引数サンプル:

```json
{
  "handle": "term-a1b2c3d4e5f6"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- close result。

実行結果サンプル:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "Closed": true
}
```

安全上の注意:

- 対話セッションを終了します。

### `ssh_connection_close`

目的:

`ssh_terminal_open` で開いた永続 SSH terminal connection を handle 指定で閉じます。`ssh_terminal_close` と同じ接続を閉じますが、利用者の「コネクションを閉じる」という意図に対応する名前です。

入力引数:

- `handle`: `ssh_terminal_open` が返した handle。

呼び出しサンプル:

```json
{
  "name": "ssh_connection_close",
  "arguments": {
    "handle": "term-a1b2c3d4e5f6"
  }
}
```

確認文字列:

- なし。

処理内容:

指定された terminal connection を閉じ、サーバー内の terminal session 管理から削除します。通常の診断 MCP tool は呼び出しごとに SSH 接続を閉じるため、この tool の対象は主に `ssh_terminal_open` で作成した永続 terminal connection です。

戻り値:

- close result。

実行結果サンプル:

```json
{
  "Handle": "term-a1b2c3d4e5f6",
  "ProfileName": "vps01",
  "Closed": true,
  "Error": ""
}
```

安全上の注意:

- SSH 接続先の file、process、settings は変更しません。
- password session は削除しません。password session を削除する場合は `ssh_logout` を使います。

### `ssh_logout`

目的:

指定 profile の MCP server process 内 password session を削除します。`kelpiemcp forget <profile>` / `kelpiemcp logout <profile>` に相当します。

入力引数:

- `profileName`: SSH プロファイル名。

呼び出しサンプル:

```json
{
  "name": "ssh_logout",
  "arguments": {
    "profileName": "vps01"
  }
}
```

確認文字列:

- なし。

処理内容:

Profile の `PasswordSecretName` に対応する in-memory password session を削除します。秘密鍵認証 profile や password secret が未設定の profile では password session cleanup 対象がないため、失敗結果を返します。

戻り値:

- logout result。

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "LoggedOut": true,
  "Error": ""
}
```

安全上の注意:

- SSH 接続先には接続しません。
- SSH 接続先の file、process、settings は変更しません。
- 既存の terminal connection は自動では閉じません。接続も閉じたい場合は `ssh_connection_close` を併用してください。

### プロファイルで宣言した保守操作（共通）

次の5つのツールは、対象をプロファイルの `Maintenance`（`PROFILE_GUIDE.ja.md` 参照）で固定した特権操作です。呼び出し側は宣言済みの名前と値から選ぶだけです。sudo権限を持ち、ターミナルを無効にしたプロファイル（ADR-0018）で使い、これまでターミナルで `sudo` を付けて打っていた作業を、事前検査・確認トークン・監査記録付きで行います。

- 特権で実行する操作は、入力ファイルを `/var/lib/kelpie` 配下のroot専用ディレクトリへコピーし、そのコピーのSHA-256を照合して、コピーだけを使います。検査後にファイルを差し替えても、差し替えたものは実行・導入されません。
- 開始と終了をsystem journalへタグ `kelpie-audit`（`journalctl -t kelpie-audit`）で、MCPホストの `kelpiemcp.log` にも記録します。
- `ssh_run_allowed_command` からは実行できません。

### `ssh_maintenance_script_check`

目的:

`Maintenance.Scripts` に宣言したアップロード済みスクリプトを、実行せずに検査します（場所、所有者、モード、サイズ、インタープリター行、SHA-256）。`ssh_maintenance_script_run` 用の確認トークンを返します。

入力引数:

- `profileName`: SSH プロファイル名。
- `script`: `Maintenance.Scripts` に宣言したスクリプト名。
- `file`: 宣言したディレクトリ内のファイル名。宣言した `FilePattern` に一致すること。
- `action`: スクリプトへ渡す第1引数。宣言した `Actions` のいずれか。
- `sha256`: アップロードしたファイルの期待SHA-256（小文字16進）。

戻り値:

- `SshToolResult`。stdout に `exists`, `owner`, `mode`, `size`, `interpreter`, `sha256`, `sha256Matches` と、一致時は `confirmation=maintenance_script_run:<script>:<file>:<action>:<sha256>` を含みます。
- ファイルがない・シンボリックリンクの場合は終了コード `2`、SHA-256不一致は `3`。

### `ssh_maintenance_script_run`

目的:

宣言したスクリプトを、宣言したactionを1つ付けて、確認のうえrootで実行します。

入力引数:

- `ssh_maintenance_script_check` と同じ引数に加え、`confirmation`: 検査が返したトークンそのもの。

処理:

ファイルを `/var/lib/kelpie/maintenance/run.*` へコピーしてSHA-256を再照合し、宣言したディレクトリを作業ディレクトリとして `<コピー> <action>` を宣言した `TimeoutSeconds` で実行します（時間切れは終了コード `124`、30秒後に強制終了した場合は `137`）。umaskは `022` で、標準入力は渡しません。コピーは実行後に削除します。

戻り値:

- `SshToolResult`。stdout に `sha256Matches`, `executed`, `exitCode`, `timedOut`, `elapsedSeconds`, `outputBytes` と、スクリプト出力の末尾60000バイトを含みます。ツールの終了コードはスクリプトの終了コードです。

安全上の注意:

- スクリプトはrootで動きます。アップロード前に内容を確認し、SHA-256は自分のビルドで得た値を使ってください。
- 実行するのはコピーなので、スクリプト自身の場所（`$0`）を基準に他のファイルを探す作りにはしないでください。

### `ssh_database_readonly_count`

目的:

`Maintenance.Databases` に宣言したDBの1テーブルの件数を、宣言したサービスユーザーで（`sudo -n -u <RunAs>`）`sqlite3 -readonly` で開いて数えます。

入力引数:

- `profileName`: SSH プロファイル名。
- `database`: `Maintenance.Databases` に宣言したDB名。
- `table`: テーブル名。`Tables` を宣言した場合はその中から、未宣言なら識別子（`^[A-Za-z_][A-Za-z0-9_]{0,63}$`）。

戻り値:

- `SshToolResult`。stdout に `database`, `table`, `count`、または `exists=false`, `sqlite3Available=false`, `error` を含みます。

### `ssh_database_readonly_integrity_check`

目的:

`Maintenance.Databases` に宣言したDBで、宣言したサービスユーザーとして `sqlite3 -readonly` で開き、`PRAGMA integrity_check` を実行します。大きなDBでは数分かかることがあります（上限570秒）。

入力引数:

- `profileName`: SSH プロファイル名。
- `database`: `Maintenance.Databases` に宣言したDB名。

戻り値:

- `SshToolResult`。stdout に `database` と `integrity=ok`、問題があれば `integrity=failed` と最大20件の内容（終了コード3）、または `exists=false`, `sqlite3Available=false`, `error` を含みます。

### `ssh_php_fpm_config_test`

目的:

`Maintenance.ConfigChecks` に宣言したバイナリ・設定ファイル・php.iniで `php-fpm -t` をrootとして実行し、導入済みの版をサービス再起動の前に検査します。サービスの再起動・再読み込みは行いません。通常の `php-fpm -t` と同じく、ログファイルがなければ作成することがあります。

入力引数:

- `profileName`: SSH プロファイル名。
- `check`: `Maintenance.ConfigChecks` に宣言した検査名。
- `version`: 宣言した `Executable` の `{version}` に入れる版（例: `8.5.14`）。`{version}` のないパスでは省略します。

戻り値:

- `SshToolResult`。stdout に `version`, `testExitCode`, `configValid` と出力の末尾8000バイトを含みます。終了コード4は、バイナリ・設定ファイル・その親ディレクトリのいずれかをroot以外が変更できる状態を表し、この場合は何も実行しません。

### `ssh_rpm_local_inspect`

目的:

`Maintenance.LocalPackages.StagingRoots` 配下のローカルRPMを、何も変更せずに検査し、`ssh_rpm_local_install` 用の確認トークンを返します。dnf・yum・zypperのプロファイルで使えます。

入力引数:

- `profileName`: SSH プロファイル名。
- `rpmPath`: 宣言した置き場配下の `.rpm` ファイルの絶対パス。
- `sha256`: RPMファイルの期待SHA-256（小文字16進）。

戻り値:

- `SshToolResult`。stdout に `sha256Matches`, `name`, `package`, `installed`, `direction`（`install`, `upgrade`, `downgrade`）, `fileCount`、ファイル先頭40件、設定ファイル、依存の先頭60件、スクリプトレットの先頭8000バイト、`installedVerifyExitCode`（導入済みパッケージの `rpm -V`）、`testExitCode` と `testOutput`（`rpm -U --test`、downgradeでは `--oldpackage` 付き）、`confirmation=rpm_local_install:<sha256>:<direction>` を含みます。
- 同じ版が導入済み、同じパッケージが複数版導入済み、テスト導入が失敗、のいずれかでは拒否します。

### `ssh_rpm_local_install`

目的:

確認のうえローカルRPMを導入します。

入力引数:

- `profileName`, `rpmPath`, `sha256`: `ssh_rpm_local_inspect` と同じ。
- `direction`: 検査が返した `direction`。
- `confirmation`: `rpm_local_install:<sha256>:<direction>`。

処理:

1. RPMをroot専用ディレクトリへコピーし、SHA-256と方向を再確認します。
2. `/var/backups/kelpie/rpm/<name>/<UTC時刻>/`（モード `0700`）へ、新しいRPM、導入済みパッケージの版・情報・スクリプトレット、導入済みパッケージが持つ全ファイルのtar（シンボリックリンクはリンクのまま、権限・ACL・拡張属性・SELinuxラベルは対応環境で保持）を保存します。バックアップに失敗した場合は導入しません。
3. `rpm -U`（downgradeでは `--oldpackage`）と `rpm -V` を実行します。

戻り値:

- `SshToolResult`。stdout に `backupCreated`, `backupDir`, `backupFiles`, `installExitCode`、rpmの出力、`installedAfter`, `verifyExitCode`、`rpm -V` の先頭40行を含みます。

安全上の注意:

- サービスは再起動しません。導入後に `ssh_service_restart` で再起動してください。
- 切り戻しは、以前のRPMを検査して導入（方向 `downgrade`）します。バックアップのファイルアーカイブは手作業での復旧用です。

### `ssh_pkg_check_updates`

目的:

指定プロファイルで package update 候補を確認します。

入力引数:

- `profileName`: SSH プロファイル名。

引数サンプル:

```json
{
  "profileName": "vps01"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "pkg_check_updates",
  "ExitCode": 0,
  "StandardOutput": "nginx/..."
}
```

安全上の注意:

- 読み取り専用です。

### `ssh_pkg_info`

目的:

指定 package の installed 状態、候補 version、repository 情報を確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `package`: package 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "package": "nginx"
}
```

確認文字列:

- なし。

処理内容:

Debian / Ubuntu 系では `apt-cache policy <package>`、RHEL 系では `dnf info <package>` を許可済み package 診断として実行します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- package 名は既存 package provider と同じ規則で検証します。

### `ssh_pkg_search`

目的:

指定プロファイルで package 候補を検索します。

入力引数:

- `profileName`: SSH プロファイル名。
- `query`: package 検索語。
- `limit`: 最大出力行数。省略時は `50`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "query": "nginx",
  "limit": "20"
}
```

確認文字列:

- なし。

処理内容:

Debian / Ubuntu 系では `apt-cache search`、RHEL 系では `dnf search` を固定 wrapper 経由で実行し、先頭 `limit` 行だけ返します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- 実 install、update、remove は行いません。
- query は文字種と長さを制限し、任意オプションや空白区切りの複合検索は受け付けません。

### `ssh_pkg_list_installed`

目的:

指定プロファイルで、filter に一致する installed package を確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `filter`: installed package 一覧の絞り込み文字列。
- `limit`: 最大出力行数。省略時は `50`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "filter": "nginx",
  "limit": "20"
}
```

確認文字列:

- なし。

処理内容:

Debian / Ubuntu 系では `apt list --installed`、RHEL 系では `dnf list installed` を固定 wrapper 経由で実行し、filter に一致する行だけ最大 `limit` 行返します。

戻り値:

- `SshToolResult`

安全上の注意:

- 読み取り専用です。
- 無制限の全件取得を避けるため、filter と limit を使います。
- 実 install、update、remove は行いません。

### `ssh_pkg_simulate_install`

目的:

指定 package の install dry-run を実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `package`: package 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "package": "nginx"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "pkg_simulate_install",
  "ExitCode": 0,
  "StandardOutput": "Inst nginx ..."
}
```

安全上の注意:

- dry-run です。実 install は行いません。

### `ssh_pkg_install`

目的:

指定 package の install 確認要求だけを返します。SSH 先へ install は実行しません。

入力引数:

- `profileName`: SSH プロファイル名。
- `package`: package 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "package": "nginx"
}
```

確認文字列:

- なし。この tool は確認要求を返すだけです。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- confirmation request。

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "pkg_install",
  "RequiresConfirmation": true,
  "Message": "Command requires confirmation and has not been executed."
}
```

安全上の注意:

- 実 install には `ssh_pkg_install_confirmed` を使います。

### `ssh_pkg_install_confirmed`

目的:

指定 package を確認付きで install します。

入力引数:

- `profileName`: SSH プロファイル名。
- `package`: package 名。
- `confirmation`: `pkg_install:<package>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "package": "nginx",
  "confirmation": "pkg_install:nginx"
}
```

確認文字列:

- `pkg_install:<package>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "pkg_install",
  "ExitCode": 0,
  "StandardOutput": "Setting up nginx ...\n"
}
```

確認文字列が不一致の場合:

```text
Confirmation is required: pkg_install:nginx
```

安全上の注意:

- SSH 先の package 状態を変更します。

### `ssh_pkg_simulate_remove`

目的:

指定 package の remove dry-run を実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `package`: package 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "package": "nginx"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "pkg_simulate_remove",
  "ExitCode": 0,
  "StandardOutput": "Remv nginx ..."
}
```

安全上の注意:

- dry-run です。実 remove は行いません。

### `ssh_pkg_remove`

目的:

指定 package の remove 確認要求だけを返します。SSH 先へ remove は実行しません。

入力引数:

- `profileName`: SSH プロファイル名。
- `package`: package 名。

引数サンプル:

```json
{
  "profileName": "vps01",
  "package": "nginx"
}
```

確認文字列:

- なし。この tool は確認要求を返すだけです。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- confirmation request。

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "pkg_remove",
  "RequiresConfirmation": true,
  "Message": "Command requires confirmation and has not been executed."
}
```

安全上の注意:

- 現時点では確認要求のみです。確認済み remove tool を追加する場合は別途定義します。

### `ssh_certbot_check_install`

目的:

Let's Encrypt 用 Certbot を対象 profile に install できるか、実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `refresh`: 任意。初期値は`false`。`true`の場合はprocess内inventory cacheを使わず再probeします。
- `plugin`: install 対象 plugin。`nginx` / `apache` / `none` のいずれか。省略時は `nginx`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "plugin": "nginx"
}
```

確認文字列:

- 戻り値の `StandardOutput` に `confirmation=certbot_install:<plugin>` を含みます。

処理内容:

Certbot の有無、Web server command の有無、選択 plugin に対応する候補 package を確認し、package manager の候補情報と確認文字列を返します。package install、証明書発行、Web server 設定変更、reload は行いません。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "certbot_check_install",
  "ExitCode": 0,
  "StandardOutput": "packageManager=apt\nplugin=nginx\ncertbotInstalled=false\nnginxInstalled=true\ncandidatePackages=certbot python3-certbot-nginx\nconfirmation=certbot_install:nginx\n"
}
```

安全上の注意:

- 読み取り専用です。
- 実 install には `ssh_certbot_install` を使い、ここで返った確認文字列をそのまま渡します。

### `ssh_certbot_install`

目的:

Let's Encrypt 用 Certbot と選択 plugin の package を確認付きで install します。

入力引数:

- `profileName`: SSH プロファイル名。
- `plugin`: install 対象 plugin。`nginx` / `apache` / `none` のいずれか。省略時は `nginx`。
- `confirmation`: `certbot_install:<plugin>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "plugin": "nginx",
  "confirmation": "certbot_install:nginx"
}
```

確認文字列:

- `certbot_install:<plugin>`

処理内容:

確認文字列と `plugin` を検証し、package install と sudo policy を確認してから、固定 package set だけを install します。`nginx` の場合は `certbot` と nginx plugin、`apache` の場合は `certbot` と apache plugin、`none` の場合は `certbot` のみを対象にします。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "certbot_install",
  "ExitCode": 0,
  "StandardOutput": "<package-manager output>"
}
```

確認文字列が不一致の場合:

```text
Confirmation is required: certbot_install:nginx
```

安全上の注意:

- SSH 先の package 状態を変更します。
- この P1 tool は Certbot と選択 plugin の install のみを行います。証明書発行、Web server 設定変更、reload、renew dry-run は別 tool として扱います。

### `ssh_service_enable_now`

目的:

指定 systemd service に対して `enable --now` 相当の操作を確認付きで実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。
- `confirmation`: `service_enable_now:<service>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "confirmation": "service_enable_now:nginx.service"
}
```

確認文字列:

- `service_enable_now:<service>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "service_enable_now",
  "ExitCode": 0,
  "StandardOutput": ""
}
```

安全上の注意:

- SSH 先の service 状態を変更します。

### `ssh_service_reload`

目的:

指定 systemd service に対して `reload` 相当の操作を確認付きで実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。
- `confirmation`: `service_reload:<service>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "confirmation": "service_reload:nginx.service"
}
```

確認文字列:

- `service_reload:<service>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- `SshToolResult`

実行結果サンプル:

```json
{
  "ProfileName": "vps01",
  "CommandName": "service_reload",
  "ExitCode": 0,
  "StandardOutput": ""
}
```

安全上の注意:

- SSH 先の service 状態を変更します。

### `ssh_service_restart`

目的:

指定 systemd service に対して `restart` 相当の操作を確認付きで実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。
- `confirmation`: `service_restart:<service>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "confirmation": "service_restart:nginx.service"
}
```

確認文字列:

- `service_restart:<service>`

戻り値:

- `SshToolResult`

安全上の注意:

- SSH 先の service 状態を変更します。
- 空または不一致の `confirmation` では実行されません。

### `ssh_service_stop`

目的:

指定 systemd service に対して `stop` 相当の操作を確認付きで実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。
- `confirmation`: `service_stop:<service>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "confirmation": "service_stop:nginx.service"
}
```

確認文字列:

- `service_stop:<service>`

戻り値:

- `SshToolResult`

安全上の注意:

- SSH 先の service 状態を変更します。
- 空または不一致の `confirmation` では実行されません。

### `ssh_service_disable`

目的:

指定 systemd service に対して `disable` 相当の操作を確認付きで実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `service`: systemd service 名。
- `confirmation`: `service_disable:<service>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "service": "nginx.service",
  "confirmation": "service_disable:nginx.service"
}
```

確認文字列:

- `service_disable:<service>`

戻り値:

- `SshToolResult`

安全上の注意:

- SSH 先の service 自動起動状態を変更します。
- 空または不一致の `confirmation` では実行されません。

### `service_config_paths`

目的:

provider が対応するサービス設定ファイルの候補パスを取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- config paths result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "nginx",
  "mainConfig": "/etc/nginx/nginx.conf",
  "configFiles": [
    "/etc/nginx/nginx.conf"
  ],
  "warnings": []
}
```

安全上の注意:

- 読み取り専用です。

### `service_config_file_read`

nginxでは上限付きのPython不要な固定読取を使用します。必要ツール、パス検査、切詰め、エラーは[nginx設定の読取](NGINX_CONFIG_READ.ja.md)を参照してください。

目的:

provider が許可したサービス設定ファイルを読み取ります。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `path`: 読み取る設定ファイルの full path。省略時は provider の main config を読みます。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/nginx.conf"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- config file read result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "nginx",
  "path": "/etc/nginx/nginx.conf",
  "content": "user www-data;\n...",
  "encoding": "utf-8",
  "truncated": false,
  "warnings": []
}
```

安全上の注意:

- provider が許可した設定ファイルだけを読み取ります。

### `service_config_file_check_read`

nginxでは上限付きのPython不要な固定読取で可否を確認します。必要ツール、パス検査、切詰め、エラーは[nginx設定の読取](NGINX_CONFIG_READ.ja.md)を参照してください。

目的:

provider が許可したサービス設定ファイルを、本文を返さずに読み取り可能か確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `path`: 読み取り可否を確認する設定ファイルの full path。省略時は provider の main config。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/nginx.conf"
}
```

確認文字列:

- なし。

処理内容:

provider の許可範囲、path 検証、通常ファイル判定、読み取り可否を確認します。Nginx provider では既存の読み取り用内部コマンドを最小サイズで実行し、本文は戻り値に含めません。

戻り値:

- config file access check result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "Nginx",
  "path": "/etc/nginx/nginx.conf",
  "canRead": true,
  "canWrite": false,
  "requiresConfirmation": false,
  "confirmation": null,
  "method": null,
  "targetKey": null,
  "encoding": "utf-8",
  "warnings": [],
  "reason": null
}
```

安全上の注意:

- 読み取り可否だけを確認し、設定ファイル本文は返しません。
- provider が許可した設定ファイルだけを対象にします。

### `service_config_file_write`

目的:

provider が許可したサービス設定ファイルに対して、provider が認識できる限定編集だけを適用します。設定ファイル全体の Base64 本文は受け取りません。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `path`: 編集する設定ファイルの full path。
- `targetKey`: provider が解釈する編集対象。Nginx provider では `replace` / `delete` に Nginx directive path、または `server.server_name[2]` のような0始まりの match index 付き directive path を指定できます。`insert` では `line:<number>` または `<path>:<number>` を指定します。
- `targetValue`: 書き込む値または1行の設定行。`delete` では省略可。
- `method`: 編集方法。`replace`、`insert`、または `delete`。
- `confirmation`: `service_config_file_write:<serviceKey>:<path>:<method>:<targetKey>`。

引数サンプル:

`replace` の例です。`/etc/nginx/conf.d/default.conf` 内の `server` block にある `server_name` directive が1件だけ一致する場合、その値を `localhost` に置き換えます。

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/conf.d/default.conf",
  "targetKey": "server.server_name",
  "targetValue": "localhost",
  "method": "replace",
  "confirmation": "service_config_file_write:nginx:/etc/nginx/conf.d/default.conf:replace:server.server_name"
}
```

`insert` の例です。`/etc/nginx/nginx.conf` の110行目の前に `server_name localhost;` を挿入します。`targetValue` は `server_name localhost;` のような設定行、または `server_name:localhost` の短縮形を指定できます。

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/nginx.conf",
  "targetKey": "/etc/nginx/nginx.conf:110",
  "targetValue": "server_name:localhost",
  "method": "insert",
  "confirmation": "service_config_file_write:nginx:/etc/nginx/nginx.conf:insert:/etc/nginx/nginx.conf:110"
}
```

`replace` で index を指定する例です。`server.server_name[0]` は1個目の一致、`server.server_name[2]` は3個目の一致を表します。該当する一致がない場合はエラーになります。

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/conf.d/default.conf",
  "targetKey": "server.server_name[2]",
  "targetValue": "localhost",
  "method": "replace",
  "confirmation": "service_config_file_write:nginx:/etc/nginx/conf.d/default.conf:replace:server.server_name[2]"
}
```

`delete` の例です。`/etc/nginx/conf.d/default.conf` 内の `server` block にある `server_name` directive が1件だけ一致する場合、その行を削除します。`targetValue` は指定しません。

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/conf.d/default.conf",
  "targetKey": "server.server_name",
  "method": "delete",
  "confirmation": "service_config_file_write:nginx:/etc/nginx/conf.d/default.conf:delete:server.server_name"
}
```

確認文字列:

- `service_config_file_write:<serviceKey>:<path>:<method>:<targetKey>`

処理内容:

provider が許可した設定ファイルを読み取り、`method` と `targetKey` を provider 固有の matcher で解釈して一致箇所だけを編集してから、provider 内部の許可済み書き込み処理で反映します。書き込み直前に `<path>.kelpiebakup` が存在しない場合は、変更前の設定ファイル全体を `<path>.kelpiebakup` へコピーします。すでにバックアップがある場合は上書きせず、最初の変更前内容を保持します。Nginx provider では `replace` と `delete` は index 指定がない場合、一致箇所が0件または複数件なら失敗します。index 指定がある場合は指定された0始まりの一致だけを編集し、該当する一致がなければ失敗します。`insert` は指定行が範囲外の場合は失敗します。

戻り値:

- config file write result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "Nginx",
  "path": "/etc/nginx/conf.d/default.conf",
  "encoding": "utf-8",
  "bytesWritten": 128,
  "warnings": []
}
```

確認文字列がない場合:

```json
{
  "serviceKey": "nginx",
  "displayName": "",
  "path": "/etc/nginx/conf.d/default.conf",
  "encoding": "utf-8",
  "bytesWritten": 0,
  "warnings": [],
  "error": "Confirmation is required: service_config_file_write:nginx:/etc/nginx/conf.d/default.conf:replace:server.server_name"
}
```

安全上の注意:

- SSH 先の設定ファイルを変更します。
- provider が許可した設定ファイルだけを書き込みます。
- 設定ファイル全体の任意本文は受け取らず、provider が実装した限定編集だけを許可します。
- `targetKey` の matcher は MCP tool 側ではなく provider 側に実装します。アプリごとに設定ファイル形式が異なるため、`targetKey` の意味も provider ごとに異なります。
- Nginx provider では `replace` と `delete` で複数箇所に一致する編集は、`server.server_name[0]` のような index 指定がない限り拒否します。
- 変更前バックアップは `<path>.kelpiebakup` に保存します。編集を確定する場合は `service_config_file_commit`、戻す場合は `service_config_file_rollback` を実行します。

### `service_config_file_check_write`

目的:

provider が許可したサービス設定ファイルへ、指定した限定編集を書き込めるかを実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `path`: 書き込み可否を確認する設定ファイルの full path。
- `targetKey`: provider-specific target key。
- `targetValue`: 書き込み値または挿入行。`delete` では省略可。
- `method`: `replace` / `insert` / `delete`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/nginx.conf",
  "targetKey": "server.server_name[0]",
  "targetValue": "_",
  "method": "replace"
}
```

確認文字列:

- なし。この tool は実変更しません。

処理内容:

provider の許可範囲、path 検証、設定ファイル読み取り、provider matcher による target 解決、編集後サイズ、書き込み権限、backup path の安全性を確認します。Nginx provider では sudo 経由の非変更チェックで、本体ファイルを `r+b` で開けること、親ディレクトリ、backup path を確認します。

戻り値:

- config file access check result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "Nginx",
  "path": "/etc/nginx/nginx.conf",
  "canRead": true,
  "canWrite": true,
  "requiresConfirmation": true,
  "confirmation": "service_config_file_write:nginx:/etc/nginx/nginx.conf:replace:server.server_name[0]",
  "method": "replace",
  "targetKey": "server.server_name[0]",
  "encoding": "utf-8",
  "warnings": [],
  "reason": null
}
```

安全上の注意:

- 実際の設定ファイル本文は変更しません。
- TOCTOU を避けるため、`service_config_file_write` 側の権限検証と provider 検証は省略しません。
- `canWrite: true` は「同時点の事前診断で書き込み可能と判断した」ことを示します。実 write 成功を保証するものではありません。
- Nginx provider の write check は実 write と同じ権限前提を確認するため、MCP 経由では `Expert` mode または該当 role/policy が必要です。

### `service_config_file_rollback`

目的:

provider が許可したサービス設定ファイルを、`service_config_file_write` が作成した `<path>.kelpiebakup` から復元し、復元後にバックアップを削除します。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `path`: 復元する設定ファイルの full path。
- `confirmation`: `service_config_file_rollback:<serviceKey>:<path>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/nginx.conf",
  "confirmation": "service_config_file_rollback:nginx:/etc/nginx/nginx.conf"
}
```

確認文字列:

- `service_config_file_rollback:<serviceKey>:<path>`

処理内容:

provider が許可した設定ファイルだけを対象に、`/etc/nginx/nginx.conf.kelpiebakup` のような `<path>.kelpiebakup` を元の `path` へ書き戻します。書き戻しに成功したらバックアップファイルは削除されます。バックアップが存在しない場合は失敗します。

戻り値:

- config file backup action result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "Nginx",
  "path": "/etc/nginx/nginx.conf",
  "backupPath": "/etc/nginx/nginx.conf.kelpiebakup",
  "changed": true,
  "warnings": []
}
```

確認文字列がない場合:

```json
{
  "serviceKey": "nginx",
  "displayName": "",
  "path": "/etc/nginx/nginx.conf",
  "backupPath": "/etc/nginx/nginx.conf.kelpiebakup",
  "changed": false,
  "warnings": [],
  "error": "Confirmation is required: service_config_file_rollback:nginx:/etc/nginx/nginx.conf"
}
```

安全上の注意:

- SSH 先の設定ファイルを変更します。
- provider が許可した設定ファイルだけを復元対象にします。
- rollback 後はバックアップが削除されるため、同じバックアップから再 rollback はできません。

### `service_config_file_commit`

目的:

provider が許可したサービス設定ファイルの変更を確定し、`service_config_file_write` が作成した `<path>.kelpiebakup` を削除します。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `path`: 変更を確定する設定ファイルの full path。
- `confirmation`: `service_config_file_commit:<serviceKey>:<path>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "path": "/etc/nginx/nginx.conf",
  "confirmation": "service_config_file_commit:nginx:/etc/nginx/nginx.conf"
}
```

確認文字列:

- `service_config_file_commit:<serviceKey>:<path>`

処理内容:

provider が許可した設定ファイルだけを対象に、`/etc/nginx/nginx.conf.kelpiebakup` のような `<path>.kelpiebakup` を削除します。設定ファイル本体は変更しません。バックアップが存在しない場合は失敗します。

戻り値:

- config file backup action result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "Nginx",
  "path": "/etc/nginx/nginx.conf",
  "backupPath": "/etc/nginx/nginx.conf.kelpiebakup",
  "changed": true,
  "warnings": []
}
```

確認文字列がない場合:

```json
{
  "serviceKey": "nginx",
  "displayName": "",
  "path": "/etc/nginx/nginx.conf",
  "backupPath": "/etc/nginx/nginx.conf.kelpiebakup",
  "changed": false,
  "warnings": [],
  "error": "Confirmation is required: service_config_file_commit:nginx:/etc/nginx/nginx.conf"
}
```

安全上の注意:

- 設定ファイル本体は変更せず、バックアップだけを削除します。
- commit 後はバックアップが残らないため、`service_config_file_rollback` では戻せません。

### `service_config_test`

目的:

provider 管理の設定テストコマンドを実行します。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `confirmation`: `service_config_test:<serviceKey>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "confirmation": "service_config_test:nginx"
}
```

確認文字列:

- `service_config_test:<serviceKey>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- config file test result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "nginx",
  "testCommand": "nginx -t",
  "exitCode": 0,
  "standardOutput": "",
  "standardError": "nginx: configuration file /etc/nginx/nginx.conf test is successful\n",
  "warnings": []
}
```

確認文字列がない場合:

```json
{
  "serviceKey": "nginx",
  "displayName": "",
  "testCommand": "",
  "exitCode": -1,
  "standardOutput": "",
  "standardError": "Confirmation is required: service_config_test:nginx",
  "warnings": [],
  "error": "Confirmation is required: service_config_test:nginx"
}
```

安全上の注意:

- provider 管理のテストコマンドだけを実行します。

### `ssh_service_config_nginx_enable_php`

目的:

provider が許可した nginx site 設定に、PHP-FPM 連携用の固定テンプレートを適用し、対象 listen の既定 server として応答できるようにします。

入力引数:

- `profileName`: SSH プロファイル名。
- `socketPath`: PHP-FPM Unix socket path。`/run/php/php8.3-fpm.sock` のような `/run` または `/var/run` 配下の安全な absolute socket path だけを許可します。
- `confirmation`: `ssh_service_config_nginx_enable_php:<siteKey>:<socketPath>:<extension>`。
- `siteKey`: provider が解決する site key。既定値は `default`。
- `extension`: PHP-FPM へ渡す拡張子。既定値は `.php`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "socketPath": "/run/php/php8.3-fpm.sock",
  "extension": ".php",
  "confirmation": "ssh_service_config_nginx_enable_php:default:/run/php/php8.3-fpm.sock:.php"
}
```

確認文字列:

- `ssh_service_config_nginx_enable_php:<siteKey>:<socketPath>:<extension>`

処理内容:

Kelpie は nginx site key を `/etc/nginx/conf.d/<site>.conf` や `/etc/nginx/sites-enabled/<site>` のような provider 許可済み site include file に解決します。`/etc/nginx/modules-enabled/*.conf` のような module include file は PHP site 設定の対象にしません。

プロバイダーは[nginx専用トランザクションhelper](NGINX_HELPER.ja.md)に記載した6つの固定操作と構造化した標準入力を使います。helperはroot所有のポリシー、呼出元UID、変更前ハッシュ、トランザクション識別子を独立して検証します。

Kelpie は対象ファイルを読み取り、次の固定テンプレートだけを適用します。対象 site file が存在しない場合は、最小限の固定 server block を新規作成してから同じテンプレートを適用します。

```nginx
listen 80 default_server;
index index.php ...

location ~ \.php$ {
    include snippets/fastcgi-php.conf;
    fastcgi_pass unix:/run/php/php8.3-fpm.sock;
}
```

任意のnginxブロック、`proxy_pass`、`root`、`alias`は受け取りません。設定変更と競合する80番ポートの既定サイトリンク削除を、永続化した1つのトランザクションへ結び付けます。元のリンク先はnginxの読込ディレクトリ外にある専用台帳へ保存します。許可されたシンボリックリンクだけを削除し、リンク先ファイルは保持します。適用後に`nginx -t`を実行し、成功時は確定、失敗時は設定とリンクの両方を復元します。無関係の変更は上書きせず競合として扱います。再読込は引き続き別の`ssh_service_reload`操作です。

戻り値:

- `NginxPhpEnableResult`。
- `changed`: 既に同じ固定テンプレートがある場合は `false`。
- `tested`: `nginx -t` を実行した場合は `true`。
- `rolledBack`: 書き込み後の `nginx -t` 失敗により rollback した場合は `true`。
- `committed`: `nginx -t` 成功後に backup commit まで完了した場合は `true`。
- `warnings`: 競合する Nginx `default_server` site link を退避した場合、件数だけを含む警告が入ることがあります。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "Nginx",
  "siteKey": "default",
  "path": "/etc/nginx/conf.d/default.conf",
  "socketPath": "/run/php/php8.3-fpm.sock",
  "extension": ".php",
  "changed": true,
  "tested": true,
  "rolledBack": false,
  "committed": true,
  "bytesWritten": 512,
  "warnings": []
}
```

確認文字列がない場合:

```json
{
  "serviceKey": "nginx",
  "displayName": "",
  "siteKey": "default",
  "path": null,
  "socketPath": "/run/php/php8.3-fpm.sock",
  "extension": ".php",
  "changed": false,
  "tested": false,
  "rolledBack": false,
  "committed": false,
  "bytesWritten": 0,
  "warnings": [],
  "error": "Confirmation is required: ssh_service_config_nginx_enable_php:default:/run/php/php8.3-fpm.sock:.php"
}
```

安全上の注意:

- SSH 先の nginx 設定ファイルを変更します。
- 固定テンプレートだけを適用し、任意設定 block は受け取りません。
- provider が許可した nginx site 設定ファイルだけを編集します。解決済み site file が存在しない場合は新規作成できます。
- 既存の `sites-enabled` 競合は symlink を include glob 外へ退避するだけで解消し、provider 外の `sites-available` 本文は編集しません。
- `nginx -t` 成功を必須とし、失敗時は rollback を試行します。
- nginx の reload は別操作です。結果確認後に `ssh_service_reload` を実行してください。

### `service_logfile_read`

目的:

provider が許可したアプリログファイルを読み取ります。

入力引数:

- `profileName`: SSH プロファイル名。
- `serviceKey`: 対応サービスキー。例: `nginx`。
- `logKey`: provider 定義のログキー。
- `sinceMinutes`: 直近何分を対象にするか。省略可。
- `lines`: 最大取得行数。省略時は `500`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "serviceKey": "nginx",
  "logKey": "access",
  "sinceMinutes": 60,
  "lines": 200
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- service logfile read result。

実行結果サンプル:

```json
{
  "serviceKey": "nginx",
  "displayName": "nginx",
  "logKey": "access",
  "path": "/var/log/nginx/access.log",
  "content": "127.0.0.1 - - ...\n",
  "encoding": "utf-8",
  "truncated": false,
  "warnings": []
}
```

安全上の注意:

- provider が許可したログファイルだけを読み取ります。

### `web_file_list`

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が許可したディレクトリ一覧を取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。例: `default`。
- `path`: site-relative absolute directory path。省略時は `/`。
- `maxDepth`: 再帰取得の最大深さ。省略時は `0`、最大 `5`。
- `limit`: 最大件数。省略時は `100`、最大 `500`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/",
  "maxDepth": 0,
  "limit": 100
}
```

確認文字列:

- なし。

処理内容:

site root 配下に解決されるディレクトリだけを対象に、ファイル名、site-relative path、種別、サイズ、owner、group、mode、mtime を取得します。

戻り値:

- web file list result。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/",
  "resolvedPath": "/var/www/html",
  "exists": true,
  "entries": [
    {
      "name": "index.html",
      "path": "/index.html",
      "type": "file",
      "size": 128,
      "mode": "644",
      "owner": "nginx",
      "group": "nginx",
      "depth": 0,
      "isSymlink": false
    }
  ],
  "truncated": false,
  "warnings": []
}
```

安全上の注意:

- 解決後の対象パスが Web 公開ルート外へ出る場合は拒否します。
- `limit` と `maxDepth` で取得範囲を制限します。
- symlink は追跡しません。

### `web_file_search_name`

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が許可したディレクトリ範囲の file / directory 名を glob で検索します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `pattern`: file name glob。例: `*.html`。path separator は指定できません。
- `path`: site-relative absolute directory path。省略時は `/`。
- `maxDepth`: 再帰取得の最大深さ。省略時は `3`、最大 `5`。
- `limit`: 最大 scan 件数。省略時は `100`、最大 `500`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "pattern": "*.html",
  "path": "/",
  "maxDepth": 3,
  "limit": 100
}
```

確認文字列:

- なし。

処理内容:

`web_file_list` と同じ root 解決、symlink 非追跡、`maxDepth` / `limit` 制限の範囲で一覧を取得し、Kelpie 側で file name glob に一致する entry だけを返します。

戻り値:

- web file list result。

安全上の注意:

- 読み取り専用です。
- `pattern` は file name 用であり、`/` や `\` を含む path pattern は拒否します。
- 検索は bounded scan 後の filter です。大量ファイル環境では `limit` により期待する一致が返らない場合があります。

### `web_file_search_text`

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が読み取りを許可したテキストファイル内の文字列を検索します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `query`: 検索文字列。1から128文字の制御文字を含まない文字列。
- `path`: site-relative absolute directory path。省略時は `/`。
- `maxDepth`: 再帰取得の最大深さ。省略時は `3`、最大 `5`。
- `limit`: 最大一致件数。省略時は `50`、最大 `200`。
- `maxFileBytes`: 検索対象にする1ファイルの最大サイズ。省略時は `262144`、最大 `1048576`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "query": "server_name",
  "path": "/",
  "maxDepth": 3,
  "limit": 50,
  "maxFileBytes": 262144
}
```

確認文字列:

- なし。

処理内容:

`web_file_list` と同じ root 解決、symlink 非追跡、`maxDepth` / `limit` 制限の範囲で一覧を取得し、読み取り許可済みかつ text 系 content type のファイルだけを bounded read して検索します。

戻り値:

- web text search result。

安全上の注意:

- 読み取り専用です。
- binary と判定される内容、UTF-8 として読めない内容、text 系ではない content type は検索対象外です。
- 検索は bounded scan 後の filter です。大量ファイル環境では `limit` により期待する一致が返らない場合があります。

### `web_file_stat`

固定読取処理はPythonを使わずOS標準コマンドを利用します。[メタデータ取得の前提と動作](WEB_FILE_STAT.ja.md)を参照してください。

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が許可した1パスのメタデータを取得します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/index.html"
}
```

確認文字列:

- なし。

処理内容:

対象パスの存在、種別、サイズ、owner、group、mode、mtime、symlink 情報を取得します。

戻り値:

- web file stat result。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/index.html",
  "resolvedPath": "/var/www/html/index.html",
  "exists": true,
  "type": "file",
  "size": 128,
  "mode": "644",
  "owner": "nginx",
  "group": "nginx",
  "isSymlink": false,
  "warnings": []
}
```

安全上の注意:

- 解決後の対象パスが Web 公開ルート外へ出る場合は拒否します。

### `web_file_hash`

目的:

providerが読み取りを許可した通常ファイルについて、本文を返さずSHA-256とメタデータだけを取得します。

入力引数:

- `profileName`: trust済みSSH profile名。
- `siteKey`: `WebPublicSites`で解決可能なkey。
- `path`: `/`で始まるsite-relative path。
- `algorithm`: 省略可能。初期値と対応値は`sha256`だけです。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/index.html",
  "algorithm": "sha256"
}
```

処理内容:

profile trust、site設定、`AllowedFiles`のread access、content typeのread access、`MaxReadBytes`を確認します。専用provider commandはsymlinkを追跡せず対象を開き、bounded streamとしてhashを計算し、読取り前後のdevice、inode、size、mtimeが一致することを確認します。MCP serverはprovider JSON、path、size、algorithm、64文字の小文字hex hashを再検証します。
`MaxReadBytes`は`1`から`2147483647`までの正のInt32値に限ります。この範囲の9桁・10桁の値は切り詰めずproviderへ渡します。

戻り値:

- `profileName`、`siteKey`、正規化済み`path`、`resolvedPath`、`algorithm`、`hash`、`size`、`owner`、`group`、`mode`、`isSymlink=false`、`warnings`、`error`を返します。
- stable errorは`profile-not-trusted`、`site-not-found`、`invalid-path`、`path-outside-root`、`file-not-allowed`、`file-not-found`、`file-type-not-supported`、`file-too-large`、`algorithm-not-supported`、`remote-timeout`、`remote-read-failed`、`file-changed-during-read`、`invalid-provider-response`です。
- SSH切断・接続失敗は`remote-read-failed`、timeout・cancellationは`remote-timeout`へ変換し、例外本文は返しません。

実行結果サンプル:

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

安全上の注意:

- read accessが必要であり、write-only許可では実行できません。
- root逸脱、traversal、symlink、directory、device、socket、上限超過、hash中に変更されたfileを拒否します。
- 本文、Base64本文、stdin、raw command、raw provider outputをresponse、通常ログ、監査ログへ含めません。
- 内部provider commandは`ssh_run_allowed_command`から直接実行できません。

### `web_file_check_write`

目的:

指定 `siteKey` の Web 公開ルート配下へ、実書き込みなしで1ファイルの書き込み可否を確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute file path。
- `contentType`: MIME type。省略可。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/kelpie-mcp-test.txt",
  "contentType": "text/plain"
}
```

確認文字列:

- なし。この tool は実変更しません。

処理内容:

provider の許可範囲、path 検証、content type 検証、親ディレクトリ、既存対象の通常ファイル性、現在の SSH ユーザーでの書き込み可否を確認します。

戻り値:

- web file write check result。
- `canWrite: false` の場合、`reasonCode` と `guidance` で不足している policy、拡張子許可、content type 書き込み許可、またはリモートファイルシステム権限を説明します。AI クライアントはこの値を使って「どの権限が足りないため書き込めないか」を説明できます。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/kelpie-mcp-test.txt",
  "resolvedPath": "/var/www/html/kelpie-mcp-test.txt",
  "exists": false,
  "canWrite": true,
  "requiresConfirmation": true,
  "confirmation": "web_file_write:default:/kelpie-mcp-test.txt",
  "contentType": "text/plain",
  "reason": null,
  "reasonCode": null,
  "guidance": null,
  "warnings": []
}
```

安全上の注意:

- 実際のファイル本文は変更しません。
- TOCTOU を避けるため、`web_file_write` 側の検証は省略しません。
- `canWrite: true` は「同時点の事前診断で書き込み可能と判断した」ことを示します。実 write 成功を保証するものではありません。

### `web_secret_file_check_write`

目的:

`kelpiemcp secret put` で登録済みの secret reference を使い、`.env` などの秘密ファイルを書き込めるか実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute secret file path。例: `/.env`。
- `secretName`: `kelpiemcp secret put` で登録した secret name。
- `contentType`: MIME type。省略時は `text/plain`。
- `owner`: 書き込み時に適用する `owner[:group]`。省略可。
- `mode`: 書き込み時に適用する3桁 octal mode。省略可。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/.env",
  "secretName": "prod-web-env"
}
```

処理内容:

secret reference の存在、secret file name、`AllowedFiles` の明示的な書き込み許可、`owner` / `mode` 指定の妥当性、親ディレクトリ、既存対象の通常ファイル性、現在の SSH ユーザーでの書き込み可否を確認します。

戻り値:

- web file write check result。
- `canWrite: false` の場合、`reasonCode` と `guidance` で不足している policy、拡張子許可、content type 書き込み許可、またはリモートファイルシステム権限を説明します。AI クライアントはこの値を使って「どの権限が足りないため書き込めないか」を説明できます。
- `canWrite: true` の場合、`confirmation` は `web_secret_file_write:<siteKey>:<path>:<secretName>` 形式です。
- `owner` または `mode` を指定した場合、確認文字列は `web_file_write` と同じ `:<owner>:<mode>` suffix を含みます。片方を省略した場合は空フィールドになります。
- 秘密本文、プレビュー、ハッシュ、差分は返しません。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/.env",
  "resolvedPath": "/var/www/html/.env",
  "exists": false,
  "canWrite": true,
  "requiresConfirmation": true,
  "confirmation": "web_secret_file_write:default:/.env:prod-web-env",
  "contentType": "text/plain",
  "reason": null,
  "reasonCode": null,
  "guidance": null,
  "warnings": []
}
```

安全上の注意:

- 先に `kelpiemcp secret put` で secret reference を登録します。
- `AllowedFiles` に `.env*` などの書き込み許可が明示されていない場合は拒否します。
- MCP tool 引数へ秘密本文を直接渡さないでください。

### `web_file_check_permissions`

目的:

指定 `siteKey` の Web 公開ルート配下について、owner / group / mode 変更前に対象 path と確認文字列を実変更なしで確認します。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。
- `owner`: 変更候補 owner。省略可。
- `group`: 変更候補 group。省略可。
- `mode`: 変更候補 mode。省略可。
- `recursive`: recursive 操作用の確認文字列を返すか。省略時は `false`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/my_dir",
  "owner": "www-data",
  "group": "www-data",
  "mode": "775",
  "recursive": true
}
```

確認文字列:

- なし。この tool は実変更しません。

処理内容:

対象 path の存在、種別、現在の owner / group / mode、変更候補の安全性を確認し、実行可能な場合は `web_change_owner*` / `web_change_mode*` 用の confirmation を返します。

戻り値:

- web permission check result。

安全上の注意:

- 実際の owner / group / mode は変更しません。
- `root` / `0`、world-writable mode、symlink、root 外 path は拒否または変更不可として返します。
- TOCTOU を避けるため、`web_change_*` 側の検証は省略しません。

### `web_file_read`

全体読取はPythonを使わずGNU互換コマンドを使用します。[読取の前提と動作](WEB_FILE_READ.ja.md)を参照してください。

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が許可した1ファイルを読み取ります。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。例: `default`。
- `path`: site-relative absolute path。例: `/index.html`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/index.html"
}
```

確認文字列:

- なし。

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- web file read result。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/index.html",
  "resolvedPath": "/var/www/html/index.html",
  "exists": true,
  "encoding": "utf-8",
  "contentType": "text/html",
  "size": 128,
  "warnings": []
}
```

安全上の注意:

- 解決後の対象パスが Web 公開ルート外へ出る場合は拒否します。

### `web_file_head`

固定バイト読取とホスト側の行選択ではPythonを必要としません。[部分読取の動作と前提](WEB_FILE_SLICE.ja.md)を参照してください。

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が許可した1ファイルの先頭部分だけを読み取ります。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。例: `default`。
- `path`: site-relative absolute path。例: `/index.html`。
- `maxBytes`: 最大読み取り byte 数。省略時は `4096`、最大 `1048576`。
- `maxLines`: 最大行数。省略時は `100`。`0` の場合は行数制限なし。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/index.html",
  "maxBytes": 4096,
  "maxLines": 100
}
```

確認文字列:

- なし。

処理内容:

Web 公開ルート外へ出ないこと、読み取り許可、content type 許可を確認したうえで、リモート側の固定 Python ラッパーで先頭を `maxBytes` / `maxLines` に制限して返します。

戻り値:

- web file read result。

安全上の注意:

- 読み取り専用です。
- `maxBytes` は site の `MaxReadBytes` も超えません。

### `web_file_tail`

固定バイト読取とホスト側の行選択ではPythonを必要としません。[部分読取の動作と前提](WEB_FILE_SLICE.ja.md)を参照してください。

目的:

指定 `siteKey` の Web 公開ルート配下から、provider が許可した1ファイルの末尾部分だけを読み取ります。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。例: `default`。
- `path`: site-relative absolute path。例: `/logs/access.txt`。
- `maxBytes`: 最大読み取り byte 数。省略時は `4096`、最大 `1048576`。
- `maxLines`: 最大行数。省略時は `100`。`0` の場合は行数制限なし。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/logs/access.txt",
  "maxBytes": 4096,
  "maxLines": 100
}
```

確認文字列:

- なし。

処理内容:

Web 公開ルート外へ出ないこと、読み取り許可、content type 許可を確認したうえで、リモート側の固定 Python ラッパーで末尾を `maxBytes` / `maxLines` に制限して返します。

戻り値:

- web file read result。

安全上の注意:

- 読み取り専用です。
- service log 読み取りではなく、Web 公開ルート配下の provider 許可ファイルだけを対象にします。

### `web_file_write`

目的:

指定 `siteKey` の Web 公開ルート配下へ、provider が許可した1ファイルを書き込みます。`owner` または `mode` 指定時は sudo helper 経由で一時ファイルへ内容と権限を設定してから rename で置き換えます。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。
- `contentBase64`: 書き込むファイル本文を UTF-8 bytes として Base64 化した文字列。例: `<h1>Hello Kelpie</h1>\n` を UTF-8 で Base64 化すると `PGgxPkhlbGxvIEtlbHBpZTwvaDE+Cg==`。
- `confirmation`: 実行確認文字列。
- `encoding`: テキストエンコーディング。省略可。
- `contentType`: MIME type。省略可。
- `owner`: `owner[:group]` 形式。省略可。
- `mode`: 3桁 octal mode。省略可。

引数サンプル:

この例では、Web ファイル本文として次の UTF-8 テキストを書き込みます。

```html
<h1>Hello Kelpie</h1>
```

上記テキスト末尾に改行 `\n` を付けた `<h1>Hello Kelpie</h1>\n` を UTF-8 bytes として Base64 化した値が `contentBase64` です。

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/index.html",
  "contentBase64": "PGgxPkhlbGxvIEtlbHBpZTwvaDE+Cg==",
  "contentType": "text/html",
  "encoding": "utf-8",
  "owner": "www-data:www-data",
  "mode": "775",
  "confirmation": "web_file_write:default:/index.html:www-data:www-data:775"
}
```

確認文字列:

- 通常書き込み: `web_file_write:<siteKey>:<path>`
- owner/mode 指定付き: `web_file_write:<siteKey>:<path>:<owner>:<mode>`
- owner だけ指定: `web_file_write:<siteKey>:<path>:<owner>:`
- mode だけ指定: `web_file_write:<siteKey>:<path>::<mode>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- web file write result。
- 書き込みが拒否された場合、`reasonCode` と `guidance` で不足している policy、拡張子許可、content type 書き込み許可、またはリモートファイルシステム権限を説明します。AI クライアントはこの値を使って「どの権限が足りないため PHP ファイルを置けないか」を説明できます。
- provider失敗は`InvalidContentBase64`、`MaxWriteBytesExceeded`、`InvalidPath`、`PathOutsideRoot`、`ParentDirectoryNotFound`、`SymlinkRejected`、`FileTypeNotSupported`、`RemoteFileSystemPermissionDenied`、`RemoteWriteFailed`、`InvalidProviderResponse`の安定したreason codeへ変換します。providerのstderrとPython例外本文は返しません。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/index.html",
  "resolvedPath": "/var/www/html/index.html",
  "written": true,
  "created": true,
  "overwritten": false,
  "contentType": "text/html",
  "size": 128,
  "owner": "www-data",
  "group": "www-data",
  "mode": "775",
  "reasonCode": null,
  "guidance": null,
  "warnings": []
}
```

確認文字列がない場合:

```json
{
  "siteKey": "default",
  "path": "/index.html",
  "resolvedPath": "",
  "written": false,
  "error": "Confirmation is required: web_file_write:default:/index.html"
}
```

安全上の注意:

- SSH 先の Web 公開ファイルを変更します。
- `owner` / `mode` 指定付き書き込みは `sudo -n /usr/local/libexec/kelpie/kelpie-web-permission-helper ...` 経由です。
- 解決後の対象パスが Web 公開ルート外へ出る場合は拒否します。
- `.php` などの実行可能な Web 拡張子は既定では書き込み拒否です。対象プロファイルのサイト設定で `WritableExecutableExtensions` に明示列挙されている場合だけ書き込みできます。
- `WritableExecutableExtensions` は、その書き込みについて実行可能拡張子の拒否と `AllowedExtensions` 不足だけを解除します。パストラバーサル拒否、ドットファイル拒否、秘密ファイル拒否、サイズ上限、MIME type 判定は従来どおり適用されます。

### `web_file_write_from_local`

目的:

KelpieMCPServer process内でlocal通常fileを読み取り、必須のSHA-256を検証してから、file本文やBase64文字列をMCP requestまたはresponseへ含めず、provider許可済みWeb pathへ転送します。

入力引数:

- `profileName`: SSHプロファイル名。
- `siteKey`: Web公開サイト設定のキー。
- `localPath`: local source fileの絶対pathまたはprocess基準の相対path。
- `remotePath`: site-relative absolute destination path。
- `expectedSha256`: local source bytesに対する必須の64文字16進SHA-256。
- `confirmation`: 空または不正なconfirmationで事前検査したときに返る完全一致token。
- `contentType`: MIME type。省略可。
- `owner`: `owner[:group]`形式。省略可。
- `mode`: 3桁octal mode。省略可。
- `atomic`: `true`必須。既存のatomic Web write providerでdestinationを置き換えます。
- `preservePermissions`: 省略可、既定は`false`。`true`のとき、既存のdestinationの所有者・グループ・modeを維持します（root所有のfileも含む）。`owner`・`mode`とは併用できず、SSH実行前に拒否します。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "localPath": "C:\\deploy\\packages\\example-package.bin",
  "remotePath": "/products/example-package.bin",
  "expectedSha256": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
  "contentType": "application/octet-stream",
  "owner": "deploy:deploy",
  "mode": "644",
  "atomic": true,
  "confirmation": "<local事前検査後に返されたtoken>"
}
```

処理内容:

SSH実行前に、file不存在、local reparse point、256 MiB（268,435,456 bytes）超過、不正hash、hash不一致、`atomic: false`を拒否します。事前検査ではlocal fileをstream読み取りしてhashを確認してから、内容に束縛したconfirmation tokenを返します。確認済み呼び出しでも同じ検査を繰り返し、検証済みfileをbounded SSH standard inputへ逐次Base64変換します。remote permission helperはdestination directory内の一意なtemporary fileへ逐次復号し、転送後SHA-256、owner、modeを確認してからdestinationをatomic置換します。

戻り値:

- `WebPublicFileWriteResult`。
- destination metadataだけを返し、local bytes、Base64本文、preview、diffは返しません。
- remote path、content type、実行可能拡張子、secret file、size、permission helper、site rootのpolicyは`web_file_write`と同じです。

安全上の注意:

- confirmation tokenは、正規化済みlocal path、remote path、expected hash、owner、mode、atomic modeへ束縛されます。`preservePermissions: true`のときtokenは`:preserve:atomic`で終わり、指定なしで発行したtokenは受け付けません。
- remote helperが書き込みを拒否した場合、エラーメッセージの`The remote atomic write failed:`の後に、helperの最初の`ERROR:`行（最大200文字）を含めます。
- このtoolはbackupを作りません。結果の`backupPath`は空で、`web_file_rollback`では元に戻せず、`web_file_commit`も不要です。元に戻すには、元の内容のfileをこのtoolで再度書き込みます。結果の`previousSha256`で元の内容を照合できます。
- 結果の`owner`・`group`は、書き込み後のdestinationの実際の所有者・グループです（helper 0.2.4.1以降。それより前のhelperは要求値を返すため、`preservePermissions`では空になります）。
- KelpieMCPServer processには、事前に`localPath`のOS読み取り権限が必要です。
- この`expectedSha256`はlocal upload payloadを検証します。`web_file_write`の同名引数と異なり、既存remote fileに対する事前条件ではありません。
- 固定のlocal safety上限256 MiBとsite別`MaxWriteBytes`は独立しており、両方がfile sizeを許可する必要があります。local上限用の追加設定キーはありません。
- bounded bufferでstream処理するため、入力sizeに比例するbyte arrayまたはBase64 stringを確保しません。upload実行timeoutは有限の10分です。

### `web_secret_file_write`

目的:

`kelpiemcp secret put` で登録済みの secret reference から、provider が明示許可した `.env` などの秘密ファイルを書き込みます。秘密本文は MCP tool 引数として直接受け取りません。

入力引数:

- `profileName`: SSH プロファイル名。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute secret file path。例: `/.env`。
- `secretName`: `kelpiemcp secret put` で登録した secret name。
- `confirmation`: `web_secret_file_check_write` が返した確認文字列。
- `contentType`: MIME type。省略時は `text/plain`。
- `owner`: `owner[:group]` 形式。省略可。
- `mode`: 3桁 octal mode。省略可。
- `forgetOnSuccess`: 成功時に secret reference を削除するか。省略時は `true`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/.env",
  "secretName": "prod-web-env",
  "confirmation": "web_secret_file_write:default:/.env:prod-web-env"
}
```

確認文字列:

- `web_secret_file_write:<siteKey>:<path>:<secretName>`
- `owner` / `mode` 指定付き: `web_secret_file_write:<siteKey>:<path>:<secretName>:<owner>:<mode>`
- `owner` だけ指定: `web_secret_file_write:<siteKey>:<path>:<secretName>:<owner>:`
- `mode` だけ指定: `web_secret_file_write:<siteKey>:<path>:<secretName>::<mode>`

処理内容:

確認文字列を検証し、server process 内の secret store から本文を取得し、secret path と provider 許可を再検証してから書き込みます。`owner` または `mode` を指定する場合は、`web_secret_file_check_write` で同じ指定を使って取得した確認文字列が必要です。`forgetOnSuccess` が `true` の場合、成功後に secret reference を削除します。
`owner`と`mode`を指定しない場合は`web_file_write`と同じatomic providerを使い、指定する場合は既存のatomic permission helperを使います。

戻り値:

- web file write result。
- 秘密本文、プレビュー、ハッシュ、差分は返しません。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/.env",
  "resolvedPath": "/var/www/html/.env",
  "written": true,
  "created": true,
  "overwritten": false,
  "contentType": "text/plain",
  "size": 128,
  "warnings": [
    "Secret content was not returned."
  ]
}
```

安全上の注意:

- 先に `web_secret_file_check_write` を呼び、その確認文字列をそのまま渡します。
- `AllowedFiles` に `.env*` などの書き込み許可が明示されていない場合は拒否します。
- `forgetOnSuccess=false` で使った場合は、作業後に `kelpiemcp secret forget <name>` を実行します。

### `web_change_owner`

目的:

Web 公開ルート配下の1パスへ、sudo helper 経由で owner/group を変更します。

入力引数:

- `profileName`: SSH プロファイル名。MCP 経由では `Expert` mode が必要。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。
- `owner`: 変更後 owner。`root` / `0` は不可。
- `group`: 変更後 group。`root` / `0` は不可。
- `confirmation`: `web_change_owner:<siteKey>:<path>:<owner>:<group>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/my_dir/index.html",
  "owner": "www-data",
  "group": "www-data",
  "confirmation": "web_change_owner:default:/my_dir/index.html:www-data:www-data"
}
```

確認文字列:

- `web_change_owner:<siteKey>:<path>:<owner>:<group>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- web permission change result。

実行結果サンプル:

```json
{
  "siteKey": "default",
  "displayName": "Default Web Site",
  "path": "/my_dir/index.html",
  "resolvedPath": "/var/www/html/my_dir/index.html",
  "changed": true,
  "owner": "www-data",
  "group": "www-data",
  "mode": "",
  "warnings": []
}
```

安全上の注意:

- SSH 先の owner/group を変更します。
- `sudo -n /usr/local/libexec/kelpie/kelpie-web-permission-helper ...` 経由です。

### `web_change_owner_recursive`

目的:

Web 公開ルート配下の1ディレクトリツリーへ、sudo helper 経由で owner/group を再帰変更します。

入力引数:

- `profileName`: SSH プロファイル名。MCP 経由では `Expert` mode が必要。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。
- `owner`: 変更後 owner。`root` / `0` は不可。
- `group`: 変更後 group。`root` / `0` は不可。
- `confirmation`: `web_change_owner_recursive:<siteKey>:<path>:<owner>:<group>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/my_dir",
  "owner": "www-data",
  "group": "www-data",
  "confirmation": "web_change_owner_recursive:default:/my_dir:www-data:www-data"
}
```

確認文字列:

- `web_change_owner_recursive:<siteKey>:<path>:<owner>:<group>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- web permission change result。

確認文字列がない場合:

```json
{
  "siteKey": "default",
  "displayName": "",
  "path": "/my_dir",
  "resolvedPath": "",
  "changed": false,
  "owner": "www-data",
  "group": "www-data",
  "mode": "",
  "warnings": [],
  "error": "Confirmation is required: web_change_owner_recursive:default:/my_dir:www-data:www-data"
}
```

安全上の注意:

- SSH 先の owner/group を再帰変更します。
- recursive 処理は symlink を追跡せず、配下の symlink は変更対象から除外します。
- 対象パスそのものが symlink の場合も拒否します。

### `web_change_mode`

目的:

Web 公開ルート配下の1パスへ、sudo helper 経由で mode を変更します。

入力引数:

- `profileName`: SSH プロファイル名。MCP 経由では `Expert` mode が必要。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。
- `mode`: 3桁 octal mode。world-writable は不可。
- `confirmation`: `web_change_mode:<siteKey>:<path>:<mode>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/my_dir/index.html",
  "mode": "775",
  "confirmation": "web_change_mode:default:/my_dir/index.html:775"
}
```

確認文字列:

- `web_change_mode:<siteKey>:<path>:<mode>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- web permission change result。

確認文字列がない場合:

```json
{
  "siteKey": "default",
  "displayName": "",
  "path": "/my_dir",
  "resolvedPath": "",
  "changed": false,
  "owner": "",
  "group": "",
  "mode": "775",
  "warnings": [],
  "error": "Confirmation is required: web_change_mode:default:/my_dir:775"
}
```

安全上の注意:

- SSH 先の mode を変更します。
- world-writable になる mode は拒否します。

### `web_change_mode_recursive`

目的:

Web 公開ルート配下の1ディレクトリツリーへ、sudo helper 経由で mode を再帰変更します。

入力引数:

- `profileName`: SSH プロファイル名。MCP 経由では `Expert` mode が必要。
- `siteKey`: Web 公開サイト設定のキー。
- `path`: site-relative absolute path。
- `mode`: 3桁 octal mode。world-writable は不可。
- `confirmation`: `web_change_mode_recursive:<siteKey>:<path>:<mode>`。

引数サンプル:

```json
{
  "profileName": "vps01",
  "siteKey": "default",
  "path": "/my_dir",
  "mode": "775",
  "confirmation": "web_change_mode_recursive:default:/my_dir:775"
}
```

確認文字列:

- `web_change_mode_recursive:<siteKey>:<path>:<mode>`

処理内容:

対象 tool の目的に沿って、許可された範囲の読み取り、確認要求、または確認済み変更操作を実行します。

戻り値:

- web permission change result。

確認文字列がない場合:

```json
{
  "siteKey": "default",
  "displayName": "",
  "path": "/my_dir",
  "resolvedPath": "",
  "changed": false,
  "owner": "",
  "group": "",
  "mode": "775",
  "warnings": [],
  "error": "Confirmation is required: web_change_mode_recursive:default:/my_dir:775"
}
```

安全上の注意:

- SSH 先の mode を再帰変更します。
- recursive 処理は symlink を追跡せず、配下の symlink は変更対象から除外します。
- 対象パスそのものが symlink の場合も拒否します。

## 安全メモ

- MCP callable tool は `kelpie` / `kelpiemcp` のターミナル実行コマンドとは別物として扱います。
- 変更操作は confirmation 文字列が一致しない限り実変更しません。
- SSH プロファイルの `Mode` / provider の許可範囲 / path 解決結果により、tool 呼び出し自体が拒否される場合があります。
- Web 公開ファイル tool の `path` は site-relative absolute path とし、解決後に Web 公開ルート外へ出る場合は拒否します。
- `web_file_write` の owner/mode 指定付き書き込みと `web_change_*` は `sudo -n /usr/local/libexec/kelpie/kelpie-web-permission-helper ...` 経由で実行します。
- SSH 先に `kelpie-web-permission-helper` が未配置の場合、Web 権限変更系は `sudo: /usr/local/libexec/kelpie/kelpie-web-permission-helper: command not found` などで失敗します。
- sudoers では `python3`、`chown`、`chmod` を直接許可せず、Kelpie 専用 helper だけを許可します。
- `owner` / `group` に `root` または `0` は指定できません。
- `mode` は3桁 octal のみ許可し、world-writable になる mode は拒否します。

## 管理対象Webファイルのアトミック更新

- `web_file_check_write`の`usePrivilegedHelper=true`は、通常のprofile判定とroot所有の`/etc/kelpie/web-permission-helper-policy.json`による許可を両方必須とします。site root不足、完全一致またはdirectory glob不一致、`Create`許可不足では`canWrite: false`を返し、通常の書込み許可だけへfallbackしません。
- 事前確認結果は、新規作成可否、特権付きatomic更新、owner/group/mode維持、backup、rollback、更新前後のSHA-256確認の利用可否を返します。
- `web_file_write`では`expectedSha256`、`createBackup`、`preservePermissions`を指定できます。既存ファイルはuid、gid、modeを維持し、helper policyで`Create`とした完全一致パスだけroot所有・`0644`で新規作成できます。
- backupと本体は対象ディレクトリ内の一時ファイルへ書き、同一filesystem内のrenameでatomicに置換します。symlink、ルート外、未登録パス、実行可能modeは拒否します。
- バックアップは、書込み時にowner/modeを変更する場合も、変更前の内容・所有者・グループ・モードを保存します。`web_file_rollback`は現在のSHA-256一致後に元の状態へ原子的に復元し、`web_file_commit`は検証完了後にバックアップを削除します。
- ファイル本文、Base64本文、stdin、raw stdout/stderrは通常ログと監査ログへ記録しません。
### `ssh_file_export`

リモートの通常ファイル1個を、Kelpieのデータディレクトリ内の`exports`へ直接搬出します。一致する`AllowedRoots`ルールに`@Read`と`@Export`の両方が必要です。ディレクトリ一覧の権限を要求せず、リモートパスの各要素を検査します。シンボリックリンク、ディレクトリ、特殊ファイル、許可ルート外への逸脱、上限を超えるファイル、転送中に変わったファイルは拒否します。`SpecialPaths: Confirm`に一致する場合は、さらに`confirmSpecialPath=true`が必要です。

入力は`profileName`、絶対パスの`remotePath`、搬出先フォルダーを基準とした相対パスまたは同フォルダー内の絶対パスである`localPath`、任意の`confirmSpecialPath`です。構造化された`SshFileExportToolResult`を返します。成功時のメタデータは`Data`に入り、拒否・失敗時は`Ok=false`、`Error`、`ErrorInfo`を返し、不完全なローカルファイルを残しません。本文やBase64化した本文は返しません。

失敗結果は、プロファイルポリシーの拒否、SSH認証失敗、SFTP操作失敗を区別します。SFTP診断には選択したプロファイルのユーザー、絶対パスの分類、SFTP状態を含みますが、資格情報やファイル本文は含めません。

## Web一括転送

Kelpieは、最大100個のローカル通常ファイルを1回のSSH転送で配置するdraft方式のワークフローを公開します。ZIPは内部転送形式であり、呼び出し元から受け取らず、呼び出し元へ返しません。

| tool | 用途 |
| :--- | :--- |
| `web_bulk_transfer_begin` | trusted profileと設定済みsiteに対するサーバーメモリ上のdraftを作成します。 |
| `web_bulk_transfer_add_file` | ローカル通常ファイル、site相対の絶対remote path、任意のcontent type、owner、modeを登録します。 |
| `web_bulk_transfer_list` | ファイル詳細を含まない転送概要を返します。 |
| `web_bulk_transfer_get` | 1件の転送と完全なファイル一覧を返します。 |
| `web_bulk_transfer_preview` | 各remote pathを既存managed web policyで個別検証し、manifestに結び付いた確認文字列を返します。 |
| `web_bulk_transfer_execute` | ローカルファイルを再検証し、内部ZIPを作成して1回だけ転送し、全ファイルをrollback可能な1トランザクションとして配置します。 |
| `web_bulk_transfer_commit` | 適用済み転送のrollbackデータを削除します。 |
| `web_bulk_transfer_rollback` | 上書きファイルをすべて復元し、新規作成ファイルをすべて削除します。 |
| `web_bulk_transfer_cancel` | draft、検証済み、失敗、commit済み、rollback済みの転送をサーバーメモリから削除します。 |

`web_bulk_transfer_add_file`は、存在しないファイル、symbolic linkまたはreparse point、重複remote path、256 MiBを超えるファイル、100件を超える登録を拒否します。登録時にsizeとSHA-256を記録します。`web_bulk_transfer_execute`は、登録後に種類、size、SHA-256が変化したファイルを拒否します。

`web_bulk_transfer_preview`は、全ファイル対応、canonical manifest SHA-256、次の正確な確認値を返します。

```text
web_bulk_transfer_execute:<transferId>:<manifestSha256>
```

確認を要求するのは`web_bulk_transfer_execute`だけです。commitとrollbackは転送状態が`Applied`の間だけ実行できます。実行中または適用済みの転送はcancelできません。

remote helperは、絶対archive entry名、path traversal、backslash、重複entryまたはremote path、symbolic link、hard linkまたは通常ファイルではないZIP entry、manifest未記載entry、entry不足、件数・size超過、manifestとsizeまたはSHA-256が異なる内容を拒否します。各targetはmanaged web helper policyでも再検証します。全ファイルを非公開transaction directoryへ展開・検証してから配置し、配置中に失敗した場合は適用済みファイルを逆順に復元するため、部分配置を残しません。

## 段階サーバー配備

段階Deploy契約は`provider_version`、`provider_capabilities`、`target_status`、`deploy_prepare`、`deploy_upload`、`deploy_activate`、`deploy_verify`、`deploy_rollback`、`deploy_cleanup`、`deploy_status`を公開します。`deploymentId`は永続的な相関IDと冪等性キーです。`targetName`は管理者が登録したProfile・Project・Targetの対応を選択します。任意の`targetId`は登録済みの不変Target IDと一致する必要があり、省略時は登録値を使用します。`siteKey`の初期値は`default`です。

`deploy_prepare`はdeployment IDをtarget、site、destinationへ拘束します。`deploy_upload`はローカル通常ファイルの`artifactPath`と必須SHA-256を受け取り、変更またはhash不一致を拒否します。`deploy_activate`はmanaged web policy、上限付きZIP転送、atomic配置、rollbackデータを再利用します。`deploy_verify`は本文を含まないremote SHA-256を取得します。`deploy_cleanup`は検証済みdeployのcommit、未activate draftのcancel、rollback済みdeployの終了を行います。

成功時のHTTP応答は`success`と`deployment`を含みます。JSONのキーはcamelCase、列挙状態は`prepared`などの文字列です。HTTP認証境界で拒否した要求はMCPの`isError`と安定したコードを返します。段階処理の診断は`deployment_stage_failed`へ正規化し、例外本文を返しません。処理中の停止は`deployment_result_unknown`として永続化します。完了済み段階に同一入力を渡した場合は保存結果を返し、入力差は`idempotency-conflict`で拒否します。通信結果が不明な場合は状態照会を行い、段階処理を自動再実行しません。実行前の`auth_assertion_expired`に限り、認可を再評価して新しいAssertionで最大1回再試行できます。

認証済みの段階応答には`diagnostic`を追加します。項目は`deploymentId`、`tool`、検証済みの`operationId`、UTCの`startedAtUtc`・`completedAtUtc`、`errorCode`（成功時はnull）です。分類は`target-not-found`、`invalid-request`、`invalid-state`、`idempotency-conflict`、`artifact-hash-mismatch`、`deployment-not-found`、`upload-failed`、`activate-failed`、`verify-failed`、`rollback-failed`、`cleanup-failed`だけを許可し、その他は`unclassified-stage-failure`へ置換します。診断にはメッセージ、資格情報、パス、生出力、Assertionを含めません。再起動後を含む保存結果の再取得では、元の診断情報を返します。古い保存結果では省略される場合があります。実行中の予期しない例外は`unexpected-stage-failure`を診断へ返し、予約は結果不明のまま維持して再実行しません。実行前の認証拒否には段階診断を付けません。ログ出力失敗時は固定の安全な標準エラー出力へ切り替え、処理結果を変えません。

| MCPツール | 必須権限範囲 | 入力 | 出力 |
| :--- | :--- | :--- | :--- |
| `provider_version`、`provider_capabilities` | なし | なし | バージョン、または操作一覧と認証仕様。 |
| `target_status` | `target.status` | `targetName`、任意の`targetId` | 登録対象の利用可否。 |
| `deploy_prepare` | `deploy.prepare` | `deploymentId`、`targetName`、`destination`、任意の`targetId`、`siteKey` | 段階結果。 |
| `deploy_upload` | `deploy.upload` | `deploymentId`、`artifactPath`、`sha256`、任意の`contentType` | 段階結果。 |
| `deploy_activate` | `deploy.activate` | `deploymentId` | 段階結果。 |
| `deploy_verify` | `deploy.verify` | `deploymentId` | 段階結果。 |
| `deploy_rollback` | `deploy.rollback` | `deploymentId` | 段階結果。 |
| `deploy_cleanup` | `deploy.cleanup` | `deploymentId` | 段階結果。 |
| `deploy_status` | `deploy.status` | `deploymentId` | `deploymentId`、`projectId`、`targetId`、`state`、`resultUnknown`。 |

保護対象の8操作は、実際のHTTP Tool要求に`Authorization: Bearer <assertion>`と`X-Moyai-Operation-Id`を必要とします。初期化、discovery、Provider基本情報にはAssertionを要求しません。資格情報をMCP引数に渡してはいけません。認証仕様はES256、Protocol `2`、Audience／Provider `kelpiessh`、Replay防止必須、Resource種別`kelpie_target`です。`server`、Repository用Assertion、未登録の対応、過大なScopeは拒否します。管理設定は[CONFIG.ja.md](CONFIG.ja.md)を参照してください。旧MCP Service Tokenの受入はありません。

`deploy_status`は再起動後も永続ジャーナルから登録対応を解決します。`state`は保存済みの列挙名を小文字へ変換した`prepared`、`uploaded`、`activated`、`verified`、`rolledback`、`cleaned`、`failed`、または追加状態の`not-started`、`result-unknown`です。復元完了の状態名はアンダースコアなしの`rolledback`です。未完了の実行予約がある場合は`resultUnknown=true`となりますが、復元完了や再試行許可を意味しません。正常終了した転送情報は後続段階のために復元します。入力プロパティの順序は無視しますが、省略した任意引数と明示値は区別します。記録の保持管理と結果不明の調査は管理者が行います。

実処理、状態応答、保存済み結果の返却の直前に、検証済みPrincipalを使って期限・最新Trust Bundleの鍵状態・Capabilityを再確認します。Replayは再予約しません。実処理前の認証拒否では当該段階の予約だけを解除し、使用済みAssertionは使用済みのまま維持します。新しい認可による要求で再試行できます。実行結果が不明な場合は予約を残し、自動再実行を許可しません。

providerはSSH password、private key、passphrase、secret reference、artifact bytes、Base64本文、raw provider outputを返しません。256 MiBのartifact上限とtarget profileのmanaged web policyが常に優先されます。

loopback port 2222へ接続する破棄可能SSH containerでは、`config_samples/servers/moyai-deploy-loopback.json`を元にします。このsampleはdeploy範囲を`/tmp/kelpie-deploy-test/artifacts/**`へ制限します。差し替えるのは破棄可能な検証用keyだけです。設計判断とMCP provider／CLIの意図的な非対称性は[ADR-0003](../adr/ADR-0003-STAGED-SERVER-DEPLOYMENT.md)を正本とします。


### 登録済みTarget IDによる選択

targetNameは登録Profile名（大文字小文字を区別しない）または不変Target ID（大文字小文字を区別する）を受け付けます。候補が複数ある場合は実行前にauth_project_mismatchで拒否し、指定targetIdは登録値との一致を要求します。登録Project/Targetの認証を維持し、実行には正規Profile名を使います。rollbackはcleanup前のActivatedまたはVerifiedだけが対象です。Verifiedのcleanupはcommitしてtransaction/backupを削除し、Cleanedからのrollbackはできません。通常Deploy完了とcleanup前rollbackは別deployment IDで試験します。

## ホスト通常再起動ツール

| ツール | 必須入力 | 任意入力 | 動作 |
| :--- | :--- | :--- | :--- |
| `ssh_host_reboot_preview` | `profileName` | なし | 起動情報を読み取り、保存したプレビューを返す。 |
| `ssh_host_reboot_request` | `profileName`, `operationId`, `confirmation` | なし | 人間の管理者による明示承認後、一度だけ送信。 |
| `ssh_host_reboot_inspect` | `profileName`, `operationId` | `wait=false` | 同じホストを観測し、再送しない。 |

### `ssh_host_reboot_preview`

入力例: `{"profileName":"sample"}`。対象、現在のboot IDとカーネル、影響、確認項目、操作ID、確認トークンを返します。再起動しません。

### `ssh_host_reboot_request`

入力例: `{"profileName":"sample","operationId":"<preview ID>","confirmation":"<exact preview token>"}`。先に人間の管理者から、当該対象と停止影響への明示承認を得てください。Accepted、FailedまたはUnknownを返し、同じIDを再送しません。

### `ssh_host_reboot_inspect`

入力例: `{"profileName":"sample","operationId":"<same ID>","wait":true}`。boot ID変更、カーネル、サービス・HTTPの確認結果を返します。`wait=false`では一度だけ観測し、待機時も元の送信期限を延長しません。

すべて`HostRebootOperation`を返します。全出力項目、例、設定、状態、エラー、安全・承認手順は[ホストの通常再起動](HOST_REBOOT.ja.md)を参照してください。3ツールは`ssh_get_capabilities`へ反映されます。保存済みプロファイルだけを受け付け、`ssh_run_allowed_command`から再起動しません。

### nginxトランザクションの結果

`ServiceConfigFileWriteResult`、`ServiceConfigFileBackupActionResult`、`NginxPhpEnableResult`に`OutcomeKnown`（真偽値、初期値`true`）を追加しました。既存ツール名、入力、確認トークン、位置指定の結果項目は維持します。変更操作の応答が不明な場合、期限付きの状態照会を1回だけ行い、変更を再実行しません。作用を確定できなければ`OutcomeKnown=false`と空でない`Error`を返します。件数0や偽のフラグだけで未変更と判断せず、保存済みトランザクションを確認して復旧してください。書込可否確認は対象とバックアップを作成しません。単独書込は明示的な確定または復元まで専用の`.kelpiebakup`を保持します。旧形式や無関係のバックアップは競合として拒否します。状態遷移と復旧は[nginx専用トランザクションhelper](NGINX_HELPER.ja.md)を参照してください。

## runtime-info

### `ssh_runtime_info`

入力は必須profileName/runtime、任意refresh=falseです。runtimeはphp/node完全一致。現在の固定ホスト鍵・非rootプロファイルと通常の読取権限を評価し、D1の信頼候補検査と環境初期化後に実行します。キャッシュせず、開始後の再試行・別runtime切替はしません。新設定や確認トークンは不要です。

入力例: `{"profileName":"synthetic-profile","runtime":"php","refresh":false}`。成功結果例は`{"protocol":1,"operation":"runtime.info","runtime":"php","status":"ok","startupMode":"isolated","version":"8.2.35","features":{"json":true,"sha256":true},"cached":false,"warnings":[]}`の各フィールドにホスト生成requestIdとcheckedAtを加えたものです。失敗時の観測値はnullです。CLIは成功0/その他1、MCPは同じ型付き状態を返します。[全入力・出力・状態・エラー・上限・安全条件](RUNTIME_INFO.ja.md)を参照してください。D3はPHP 8とNode 22/24、監査付き実SSHと単体境界を組み合わせて全24要件に合格しました。実AIデスクトップアプリは受入範囲外です。

## Web一覧取得バックエンド

一覧取得・名前検索・本文検索は[一覧走査の契約](WEB_FILE_LIST.ja.md)に従います。公開tool名・引数は維持します。正確な呼び出し名は各toolの項目を参照してください。バックエンド移行は[ADR-0012](ADR-0012-WEB-FILE-LIST.ja.md)の受入に合格しました。

## nginxログ処理の互換性

service_logfile_readのPython不要・上限付き処理は、接続先時計/タイムゾーンと行数制限後の時刻抽出を維持します。必要コマンド・対応時刻規則・エラー・受入状態は[ログ読取契約](NGINX_LOG_READ.ja.md)を参照してください。公開入力と応答項目は変更しません。

## Web書込検査の処理

通常/秘密ファイルの書込検査は[事前見込みの契約](WEB_WRITE_CHECK.ja.md)に従います。公開tool入力と応答項目は維持します。受入状態と[設計判断](ADR-0014-WEB-WRITE-CHECK.ja.md)を確認してください。canWriteは後続の原子的書込の成功保証ではありません。

## Void Linuxパッケージprovider

既存8操作がPlatform.OsFamily=void/voidlinuxとPackageManager=xbps（省略時の既定）へ対応します。公開入力/応答/確認は維持し、読取/dry-runは索引更新を行いません。[契約](VOID_XBPS.ja.md)と[設定例](../../config_samples/servers/void.json)を参照してください。runitサービス操作は未対応です。

### 上限付きSSH応答と開始時の表示

上限付きSSHでは開始・終了の両フレームで固定コマンドの応答を識別します。セッション開始時の表示を本文へ混入させず、書込み検査の厳格な6行形式、権限、MIME判定、容量上限を維持します。詳細は[転送仕様](RUNTIME_DIAGNOSTIC_STARTUP.ja.md)を参照してください。

## Windows管理用トレイと利用者設定

`kelpiemcp tray`でトレイ常駐、`kelpiemcp settings`で設定画面を開きます。対話的な起動時の自動表示は`--no-tray`で抑止できます。サーバーはサインインしている利用者のプロセスとして動作し、起動・停止に管理者権限は不要です。起動・更新・配信元の利用者設定を導入先別のLocalApplicationDataへ保存し、SSHの信頼設定やMCPツールの権限は変更しません。[管理仕様](MCP_MANAGEMENT.ja.md)に設定キー・初期値・更新の失敗条件を記載しています。
