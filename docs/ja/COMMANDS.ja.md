# KelpieSSH コマンド

最終更新: 2026-11-22

このファイルは、利用者が通常のターミナルから直接実行する `kelpie` / `kelpiemcp` CLI コマンドの正本です。
コマンドラインオプションの詳細は [CLI_OPTIONS.md](../../CLI_OPTIONS.md) を参照してください。
MCP callable tool の仕様と実行例は `MCP_COMMANDS.ja.md` を正本とします。

## コマンド分類

| 分類 | コマンド | 内容 |
| :--- | :--- | :--- |
| [隔離runtime情報](#runtime-info) | `kelpie runtime-info` | PHP/Nodeの隔離した版と組込み機能を取得します。 |
| Windows管理用トレイ | `kelpiemcp tray`, `kelpiemcp settings` | 利用者別のトレイを起動し、設定画面を開きます。詳細は末尾の管理仕様を参照してください。 |
| MCPサーバー制御 | `kelpiemcp start [--reload-config] [--no-tray]`, `kelpiemcp stop`, `kelpiemcp status` | `KelpieMCPServer` の起動、停止、状態確認を行う。 |
| MCPプロファイルの信頼管理 | `kelpiemcp profile add <profile>`, `kelpiemcp profile reload <profile> [--approve-privilege-expansion]`, `kelpiemcp profile revoke <profile>`, `kelpiemcp profile-capabilities [profile]` | SSH profile の信頼 baseline 追加、更新、取り消し、確認を行う。 |
| 人間用Web policy管理 | `kelpiemcp web-policy list`, `add`, `remove`, `apply`, `rollback` | 選択したVPSのmanaged Web helper policyをリモートで確認または対話的に変更する。 |
| 人間用helper更新 | `kelpiemcp helper update <profile> <local-artifact>` | 人間専用workflowで固定された特権helperを転送し、原子的に置換する。 |
| 旧MCP Windowsサービス | `kelpiemcp service unregister`, `kelpiemcp service status` | 以前の版が登録したWindowsサービスの削除と登録状態確認を行う。 |
| MCPパスワードセッション | `kelpiemcp password`, `kelpiemcp forget` | 起動中のMCPサーバーにSSHパスワードを一時保存、削除する。 |
| MCP秘密情報セッション | `kelpiemcp secret put`, `kelpiemcp secret list`, `kelpiemcp secret forget` | 起動中のMCPサーバーに短期の秘密ファイル内容を一時保存、一覧表示、削除する。 |
| MCP環境変数セッション | `kelpiemcp env put`, `kelpiemcp env list`, `kelpiemcp env forget`, `kelpiemcp env clear` | 起動中のMCPサーバーに短期の環境変数上書きを一時保存、一覧表示、削除する。 |
| 互換コマンド | `kelpiemcp login`, `kelpiemcp logout` | 旧名互換。新規利用では `password` / `forget` を使う。 |
| 初期化 | `kelpie init [--silent] [profile]`, `kelpie config --check` | `KelpieHome` 配下の初期ディレクトリとサンプル設定を作成・検証する。 |
| プロファイル/セッション | `kelpie profile create`, `kelpie profile edit`, `kelpie profile delete`, `kelpie profile clean`, `kelpie profile commit`, `kelpie profile rollback`, `kelpie profile trust-host-key`, `kelpie open`, `kelpie login`, `kelpie logout`, `kelpie profiles`, `kelpie sessions`, `kelpie kill` | SSHプロファイルひな形作成・編集・ホスト鍵信頼登録・削除、プロファイル選択、ログイン、セッション表示、セッション終了を行う。 |
| モード/UI | `kelpie login --console` | 一時的に別コンソールで起動する。 |
| 診断 | `kelpie profile check`, `kelpie profile show`, `kelpie status`, `kelpie diag`, `kelpie inventory`, `kelpie services`, `kelpie logs` | プロファイル検証、プロファイル情報、MCPサーバー状態、SSH診断、接続先一覧、サービス状態、サービスログを表示する。 |
| パッケージ | `kelpie pkg check-updates`, `kelpie pkg info`, `kelpie pkg search`, `kelpie pkg list-installed`, `kelpie pkg simulate-install`, `kelpie pkg simulate-remove`, `kelpie pkg install`, `kelpie pkg remove` | SSHプロファイルのパッケージproviderを使って確認と確認付き変更を行う。 |
| 環境変数 | `kelpie env keys`, `kelpie env peek`, `kelpie env list`, `kelpie env persist`, `kelpie env remove` | profile policy に従い、remote環境変数のkey表示、値参照、永続化を行う。 |
| ヘルプ/バージョン | `kelpie version`, `kelpie help`, `kelpiemcp version`, `kelpiemcp help` | バージョンとヘルプを表示する。 |

## 共通ルール

`KelpieHome` は `kelpie` / `kelpiemcp` の配置ディレクトリの1つ上に固定します。たとえば `F:\Kelpie\bin\kelpie.exe` から実行した場合、`KelpieHome` は `F:\Kelpie` です。

runtime directory override、dry-run、Silent モード、profile transaction option の詳細は [CLI_OPTIONS.md](../../CLI_OPTIONS.md) を参照してください。

設定ファイルはコマンド単位で分けます。

- `kelpiemcp` と `KelpieMCPServer`: `KelpieHome/config/kelpiemcp.json`
- `kelpie`: `KelpieHome/config/kelpie.json`
- SSHプロファイル: `KelpieHome/profiles/<profile>.json`

SSHプロファイルの認証設定は、同じ `profiles/<profile>.json` の直下 `Auth` または `Authentication` に書きます。正式名は `Authentication`、短縮名は `Auth` です。平文パスワードはプロファイルに書きません。

`Platform.OsFamily` は、エンドユーザーが知っているOS名を書いてよいです。Kelpie内部では、コマンド処理プロバイダを選ぶために command OS family へ正規化します。

| `OsFamily` 設定値 | command OS family | 主な対象OS |
| :--- | :--- | :--- |
| `debian` | `debian` | Debian |
| `ubuntu` | `debian` | Ubuntu |
| `rhel` | `rhel` | Red Hat Enterprise Linux 系 |
| `alma`, `almalinux` | `rhel` | AlmaLinux |
| `rocky`, `rockylinux` | `rhel` | Rocky Linux |
| `centos` | `rhel` | CentOS / CentOS Stream |
| `oraclelinux`, `ol` | `rhel` | Oracle Linux |

コマンド処理プロバイダは、`OsFamily` の正規化結果と `PackageManager` の組み合わせで選択されます。

| Provider | OS family | Package manager | 未指定時の既定値 | 主な許可コマンド |
| :--- | :--- | :--- | :--- | :--- |
| `CommonDiagnosticCommandProvider` | `*` | 任意 | なし | `get_system_info`, `get_disk_usage`, `get_memory_usage`, `get_listening_ports`, `get_failed_services`, `tail_log` |
| `DebianAptCommandProvider` | `debian` | `apt` | `apt` | `pkg_check_updates`, `pkg_info`, `pkg_search`, `pkg_list_installed`, `pkg_simulate_install`, `pkg_install`, `pkg_simulate_remove`, `pkg_remove` |
| `DebianNginxCommandProvider` | `debian` | any | systemd | `service_enable_now`, `service_reload`, `service_restart`, `service_stop`, `service_disable`, `http_get_local` |
| `RhelDnfCommandProvider` | `rhel` | `dnf` | `dnf` | `pkg_check_updates`, `pkg_info`, `pkg_search`, `pkg_list_installed`, `pkg_simulate_install`, `pkg_install`, `pkg_simulate_remove`, `pkg_remove` |

## コマンド

Windowsでは、制限付きlocal process tokenを含む全callerへcontrol pipeの接続を許可し、Windowsが提供するcaller SIDと固定command分類で認可します。

- 別ユーザーから実行できる参照commandは`ping`、`sessions`、`secret-list`、`env-list`、`profile-capabilities`です。
- 更新commandはserver起動ユーザー、Administrators、SYSTEMだけが実行できます。それ以外は`forbidden`を返します。
- 別ユーザー向け参照応答では、session handle、profile名、secret名とsize、環境変数keyと値length、profile capability詳細をマスクします。
- 最初のcommand行を5秒以内に受信できない場合は、その接続を破棄してcontrol listenerを継続します。
- これはlocal CLI control policyであり、MCP callable toolを追加公開するものではありません。

この章では、各コマンドに目的、構文、引数詳細、引数サンプル、処理内容、実行結果サンプル、安全上の注意を記載します。

### `kelpiemcp start`

目的:

`KelpieMCPServer` 本体プロセスの起動を要求します。コマンド自体はすぐ終了します。

構文:

```powershell
kelpiemcp start [--reload-config]
```

引数詳細:

| 引数 | 必須 | 説明 |
| :--- | :---: | :--- |
| `--reload-config` | no | 管理者が編集済み `config/kelpiemcp.json` を明示的に信頼更新対象として指定する。現在の設定内容を今回の起動で採用し、次回起動時の trust store 基準 hash として更新する。 |

引数サンプル:

MCPサーバー設定を正規に編集した後の例:

```powershell
kelpiemcp start --reload-config
```

処理内容:

起動中でなければ、サインインしているWindowsユーザーのプロセスとして `KelpieMCPServer` を起動します。管理者権限は不要です。`KelpieMCPServer` はWindowsサービスとしては動作しなくなりました。以前の版のサービス登録が残っていても開始せず、標準エラーに案内を表示してから利用者のプロセスを起動します。登録は [`kelpiemcp service unregister`](#kelpiemcp-service-unregister) で一度だけ削除してください。MCPサーバーは `Server.ControlPipeName` から導出したOS名前付きMutexを生存期間中保持します。同じcontrol pipeを使う2個目のprocessはnamed pipe作成を待たず、起動エラーで終了します。

MCPサーバー起動時は、`kelpiemcp.json` と SSH profile ファイルの hash を protected trust store と照合します。通常起動で `kelpiemcp.json` の hash が一致しない場合、MCPサーバーは起動失敗します。通常起動で hash が一致しない profile は load エラーになり、他の profile はロード継続します。正規に `kelpiemcp.json` を編集した場合は `--reload-config` を指定して起動します。正規に profile を編集した場合は `kelpiemcp profile reload <profile>` で信頼 baseline を更新します。trust store の復号または認証に失敗した場合、MCPサーバーは起動失敗し、storeを上書きしません。

Windowsのversion 3 trust storeは、AES-256データ鍵をDPAPI `CurrentUser`で保護し、単一ファイルのenvelope内へ保存します。同じWindowsアカウントで動くプロセスだけが復号できます。format versionと鍵保護方式もAES-GCMのassociated dataとして認証します。更新はプロセス間で直列化し、flush済み一時ファイルからatomic replaceします。正常なversion 2 storeと`.key`は一度だけ移行し、version 3を再読込して検証した後にだけ旧`.key`を削除します。復号・認証失敗時や別ユーザーのstoreは上書きせず、管理者が退避、内容確認、明示的な再初期化、profile再承認を行います。

戻り値:

- exit code `0`: 起動要求を受け付けた。
- exit code non-zero: 起動要求、または MCPサーバー起動時検証に失敗した。
- standard output: 起動要求、または起動済み状態を表示する。
- standard error: 起動失敗、trust store 検証失敗、残っている旧Windowsサービス登録の案内などを表示する。

戻り値サンプル:

```json
{
  "exitCode": 0,
  "stdout": "KelpieMCPServer start requested.",
  "stderr": ""
}
```

実行結果サンプル:

```text
KelpieMCPServer start requested.
```

すでに起動中の場合:

```text
KelpieMCPServer is already running.
```

安全メモ:

- `--reload-config` は、編集した MCPサーバー設定が意図した内容であり、不正変更がないことを確認してから使う。
- `kelpiemcp profile reload <profile>` は、編集した profile が意図した内容であり、不正変更がないことを確認してから使う。
- trust store を削除すると、次回起動時に現在の `kelpiemcp.json` と全 profile が信頼済み baseline として再登録される。
- 共有PC、第三者が操作可能な端末、VPS上での運用では、`kelpiemcp`、`kelpiemcp.json`、profile JSON、`mcp_trusted_store.dat` のOS権限を管理者または運用管理者グループに制限すると、より強固に守れる。

### `kelpiemcp stop`

目的:

NamedPipe 経由で起動中の `KelpieMCPServer` に停止を要求します。

構文:

```powershell
kelpiemcp stop
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

NamedPipe 経由で起動中の `KelpieMCPServer` に停止要求を送信します。起動していない場合は停止操作を行いません。
別のlocal Windows userはcontrol pipeへ接続できますが、停止は許可されず、明示的な権限errorとnon-zero exit codeを返します。

実行結果サンプル:

```text
KelpieMCPServer stop requested.
```

起動していない場合:

```text
KelpieMCPServer is not running.
```

### `kelpiemcp status`

目的:

NamedPipe 経由で `KelpieMCPServer` の起動状態を確認します。以前の版のWindowsサービス登録が残っている場合は、削除の案内も表示します。

構文:

```powershell
kelpiemcp status
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

NamedPipe 経由で `KelpieMCPServer` の起動状態を確認し、起動中の場合は MCP URL、Health URL、Control pipe を表示します。旧Windowsサービスの登録が残っている場合は、起動中・停止中のどちらでも削除の案内を表示します。

実行結果サンプル:

```text
KelpieMCPServer: running
MCP URL: http://127.0.0.1:45432/mcp
Health URL: http://127.0.0.1:45432/health
Control pipe: KelpieMCPServer.Control
```

停止中で、旧Windowsサービスの登録が残っている場合:

```text
KelpieMCPServer: stopped
Legacy Windows Service KelpieMCPServer is still registered. KelpieMCPServer now runs only as a user process; stop and remove the service from an administrator terminal: kelpiemcp service unregister
```

### `kelpiemcp profile add <profile>`

目的:

新しい SSH profile JSON を MCP trust store に信頼済みとして追加します。

構文:

```powershell
kelpiemcp profile add vps02
```

引数詳細:

- `profile`: `KelpieHome/profiles/<profile>.json` の `<profile>` 部分。対象ファイルは存在し、Kelpie SSH profile として読み込める必要があります。

処理内容:

`KelpieMCPServer` 起動中は、NamedPipe 経由で起動中サーバーへ要求し、profile hash を追加して in-memory catalog も再読み込みします。停止中は、`kelpiemcp` が profile を検証し、`dat/mcp_trusted_store.dat` の profile hash だけを更新します。`ProfileOperations:Add:CLI` が `Deny` の場合、この操作は拒否されます。

戻り値:

- exit code `0`: profile を信頼済みとして追加した。
- exit code non-zero: profile 名不足、profile file 不在、JSON不正、trust store 無効、`ProfileOperations:Add:CLI` が `Deny`、すでに信頼済み。
- standard output: `SshProfileTrustOperationResult` JSON。

戻り値サンプル:

```json
{
  "Success": true,
  "ProfileName": "vps02",
  "Status": "add",
  "Message": ""
}
```

実行結果サンプル:

```text
{"Success":true,"ProfileName":"vps02","Status":"add","Message":""}
```

安全メモ:

- 新規 profile の内容が意図したものか確認してから実行してください。

### `kelpiemcp profile reload <profile> [--approve-privilege-expansion]`

目的:

正規に編集した SSH profile JSON を新しい信頼 baseline として受け入れます。

構文:

```powershell
kelpiemcp profile reload vps01
```

編集済みprofileと暗号化trust store内のauthorization snapshotを比較します。権限拡張を検出した場合は、変更した権限項目の一覧と `profile-privilege-expansion` を返して拒否します。一覧を確認した管理者だけが次の明示フラグで承認できます。

```powershell
kelpiemcp profile reload vps01 --approve-privilege-expansion
```

権限縮小と正規化したauthorization snapshot外の変更には、このflagは不要です。接続先、接続user、認証方式、認証情報参照先、mode、capability、role、allowed root、special path、選択可能userを権限関連項目として比較します。

引数詳細:

- `profile`: 既に信頼済みの SSH profile 名。現在の JSON が正常に読み込める必要があります。

処理内容:

`KelpieMCPServer` 起動中は、起動中サーバーが profile を検証し、trusted hash を更新して in-memory catalog も再読み込みします。要求したprofileが実行中catalogに含まれた場合だけ成功を返します。無関係なprofileのload errorはprofile load errorとして保持しますが、要求したprofileのreloadは妨げません。要求したprofileを読み込めない場合は以前の信頼baselineを復元し、`profile-reload-failed` を返します。停止中は、`kelpiemcp` が profile を検証し、`dat/mcp_trusted_store.dat` を更新します。control pipeでアクセス拒否またはtimeoutが発生した場合は、`control-pipe-access-denied`または`control-pipe-timeout`を返し、offline trust store更新へ移行しません。サーバー停止によりpipeが利用できない場合は、従来どおりoffline処理を使用できます。`ProfileOperations:Reload:CLI` が `Deny` の場合、この操作は拒否されます。

戻り値:

- exit code `0`: 編集済み profile を信頼済み baseline として受け入れた。
- exit code non-zero: profile 不在、未信頼、JSON不正、`ProfileOperations:Reload:CLI` が `Deny`、control pipeのアクセス拒否またはtimeout、trust store 更新失敗、または実行中catalogの再読み込み失敗。
- standard output: `SshProfileTrustOperationResult` JSON。

戻り値サンプル:

```json
{
  "Success": true,
  "ProfileName": "vps01",
  "Status": "reload",
  "Message": ""
}
```

実行結果サンプル:

```text
{"Success":true,"ProfileName":"vps01","Status":"reload","Message":""}
```

安全メモ:

- このコマンドは現在の profile file 内容を信頼済みにします。実行前に変更内容を確認してください。

### `kelpiemcp profile revoke <profile>`

目的:

指定 profile の信頼済み hash を MCP trust store から削除します。

構文:

```powershell
kelpiemcp profile revoke vps01
```

引数詳細:

- `profile`: 信頼を取り消す SSH profile 名。

処理内容:

`KelpieMCPServer` 起動中は、起動中サーバーが trusted hash を削除し、in-memory catalog を再読み込みします。停止中は、`kelpiemcp` が `dat/mcp_trusted_store.dat` から対象 profile entry を削除します。`ProfileOperations:Revoke:CLI` が `Deny` の場合、この操作は拒否されます。

戻り値:

- exit code `0`: 信頼済み entry を削除した。
- exit code non-zero: profile 名不足、trust store 無効、`ProfileOperations:Revoke:CLI` が `Deny`、対象 profile が未信頼。
- standard output: `SshProfileTrustOperationResult` JSON。

戻り値サンプル:

```json
{
  "Success": true,
  "ProfileName": "vps01",
  "Status": "revoked",
  "Message": ""
}
```

実行結果サンプル:

```text
{"Success":true,"ProfileName":"vps01","Status":"revoked","Message":""}
```

安全メモ:

- revoke 後の profile は、再度 `kelpiemcp profile add <profile>` するまで通常起動でロードされません。

### `kelpiemcp profile-capabilities [profile]`

目的:

指定 profile に対して、信頼操作の add/reload/revoke が可能か確認します。

構文:

```powershell
kelpiemcp profile-capabilities vps01
kelpiemcp profile-capabilities
```

引数詳細:

- `profile`: 省略可能。省略時は `kelpie open <profile>` で開いている profile を使用します。

処理内容:

profile file、trust store、`ProfileOperations:*:CLI` 設定を確認します。SSH target には接続しません。
control pipeでアクセス拒否またはtimeoutが発生した場合は、offline trust storeを読み取らず、すべてのcapabilityを`false`として`control-pipe-access-denied`または`control-pipe-timeout`を返します。サーバー停止中のoffline処理でtrust storeを復号できない場合は、未処理例外で終了せず`offline-trust-store-unavailable`を返します。

戻り値:

- exit code `0`: capabilities を表示した。
- exit code non-zero: profile が指定されず、open profile もない。
- standard output: `SshProfileTrustCapabilities` JSON。
- `AddAllowed`、`ReloadAllowed`、`RevokeAllowed` は、trust store の状態と対応する `ProfileOperations:*:CLI` 設定の両方が許可する場合だけ `true` になります。

戻り値サンプル:

```json
{
  "ProfileName": "vps01",
  "AddAllowed": false,
  "ReloadAllowed": true,
  "RevokeAllowed": true,
  "Reason": ""
}
```

実行結果サンプル:

```text
{"ProfileName":"vps01","AddAllowed":false,"ReloadAllowed":true,"RevokeAllowed":true,"Reason":""}
```

安全メモ:

- ローカル読み取り専用コマンドです。profile file 本文や秘密情報は表示しません。

### `kelpiemcp service unregister`

目的:

以前の版が登録した `KelpieMCPServer` のWindowsサービスを停止・削除し、MCP trust store の鍵をサーバーを動かす利用者へ引き継ぎます。

構文:

```powershell
kelpiemcp service unregister
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

`KelpieMCPServer` はサインインしている利用者のプロセスとしてだけ動作します。以前の版のWindowsサービスはLocalSystemで動き、PC上のすべての導入先で共有され、利用者が読めない trust store 鍵（`dat/mcp_trusted_store.dat.key`）を作っていました。このコマンドはサービスを停止・削除した後、この導入先の鍵へのアクセスを SYSTEM、Administrators、実行したアカウントに限定します。鍵は実行したアカウントへ引き継がれるため、**KelpieMCPServer を動かす Windows ユーザー本人**の管理者権限のターミナルから一度だけ実行してください。サービスが登録されていない場合は、鍵の引き継ぎだけを行います。その後は管理者権限なしで `kelpiemcp start` または管理トレイから起動します。`kelpiemcp service register` は廃止され、exit code `1` で終了します。

実行結果サンプル:

```text
Windows Service unregistered: KelpieMCPServer
MCP trust store key access granted to: <コンピューター名>\<ユーザー名>
```

### `kelpiemcp service status`

目的:

以前の版の `KelpieMCPServer` Windowsサービスがまだ登録されているかを表示します。

構文:

```powershell
kelpiemcp service status
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

Windows Service 名 `KelpieMCPServer` の登録状態を確認します。

実行結果サンプル:

```text
Windows Service: registered (KelpieMCPServer)
STATE              : 1  STOPPED
```

### `kelpiemcp password <profile>`

目的:

対象プロファイルの SSH パスワードを入力し、起動中の `KelpieMCPServer` のメモリに一時保存します。保存されたパスワードはサーバープロセス終了時に消えます。

構文:

```powershell
kelpiemcp password vps01
```

引数詳細:

- `profile`: `KelpieHome/profiles/<profile>.json` の `<profile>` 部分。

引数サンプル:

- `vps01`

処理内容:

対象プロファイルの SSH パスワードを対話入力し、起動中の `KelpieMCPServer` のメモリへ一時保存します。

実行結果サンプル:

```text
Password:
SSH password stored for this KelpieMCPServer session.
```

MCP server が起動していない場合:

```text
KelpieMCPServer is not running.
```

### `kelpiemcp forget <profile>`

目的:

対象プロファイルの一時保存パスワードを、起動中の `KelpieMCPServer` のメモリから削除します。

構文:

```powershell
kelpiemcp forget vps01
```

引数詳細:

- `profile`: `KelpieHome/profiles/<profile>.json` の `<profile>` 部分。

引数サンプル:

- `vps01`

処理内容:

対象プロファイルの一時保存パスワードを、起動中の `KelpieMCPServer` のメモリから削除します。

実行結果サンプル:

```text
SSH password cleared for this KelpieMCPServer session.
```

### `kelpiemcp login <profile>`

目的:

互換用コマンドです。現在の推奨は `kelpiemcp password <profile>` です。

構文:

```powershell
kelpiemcp login vps01
```

引数詳細:

- `profile`: `kelpiemcp password <profile>` と同じ。

引数サンプル:

- `vps01`

処理内容:

互換用として `kelpiemcp password <profile>` と同等の処理を行います。

実行結果サンプル:

現在は `kelpiemcp password <profile>` と同じ形式で表示します。

### `kelpiemcp logout <profile>`

目的:

互換用コマンドです。現在の推奨は `kelpiemcp forget <profile>` です。

構文:

```powershell
kelpiemcp logout vps01
```

引数詳細:

- `profile`: `kelpiemcp forget <profile>` と同じ。

引数サンプル:

- `vps01`

処理内容:

互換用として `kelpiemcp forget <profile>` と同等の処理を行います。

実行結果サンプル:

現在は `kelpiemcp forget <profile>` と同じ形式で表示します。

### `kelpiemcp secret put --name <name> --from-file <path> [--ttl <duration>]`

目的:

ローカルファイルの内容を、起動中の `KelpieMCPServer` のメモリ上に短時間だけ保存します。`.env` などを `web_secret_file_check_write` / `web_secret_file_write` で転送するための前処理です。

構文:

```powershell
kelpiemcp secret put --name prod-web-env --from-file .env --ttl 10m
```

引数詳細:

- `--name <name>`: MCP tool から参照する secret name。
- `--from-file <path>`: 読み込むローカルファイル。
- `--ttl <duration>`: 任意。`600`、`600s`、`10m`、`1h` のように指定します。server 側では最大1時間に丸めます。

処理内容:

ファイル内容は local control pipe 経由で server process のメモリに保存します。標準出力、ログ、MCP tool の戻り値には秘密本文を出しません。

実行結果サンプル:

```text
Secret stored for this KelpieMCPServer session.
Name: prod-web-env
Size: 128 bytes
ExpiresAtUtc: 2026-07-03T12:00:00.0000000+00:00
```

### `kelpiemcp secret list`

目的:

起動中の `KelpieMCPServer` が保持している未期限切れ secret reference を一覧表示します。

構文:

```powershell
kelpiemcp secret list
```

処理内容:

secret name、サイズ、期限だけを表示します。秘密本文やハッシュは表示しません。

### `kelpiemcp secret forget <name>`

目的:

起動中の `KelpieMCPServer` から短命 secret reference を削除します。

構文:

```powershell
kelpiemcp secret forget prod-web-env
```

処理内容:

指定した secret name のメモリ上の内容を削除します。`web_secret_file_write` は既定で成功時に secret を自動削除しますが、`forgetOnSuccess=false` で使った場合や中断時はこのコマンドで削除します。

### `kelpiemcp env put <profile> <key> <value>`

目的:

起動中の `KelpieMCPServer` のメモリ上に、profile 別の環境変数 override を保存します。保存した override は、同じ profile に対する以後の MCP tool / interactive session command 実行時に適用されます。

構文:

```powershell
kelpiemcp env put vps01 APP_ENV production
```

処理内容:

profile の `Capabilities` に `AllowSetEnvironmentValues` が必要です。さらに、対象 key が `EnvironmentValues` で `SetCommon` または `SetSecret` として許可されている必要があります。値は local control pipe の本文として転送し、標準出力には profile、key、値の長さ、更新時刻だけを表示します。

### `kelpiemcp env list [profile]`

目的:

起動中の `KelpieMCPServer` が保持している環境変数 override の metadata を一覧表示します。

構文:

```powershell
kelpiemcp env list vps01
```

処理内容:

profile、key、値の長さ、更新時刻だけを表示します。値そのものは表示しません。profile を省略した場合は、server が保持している全 profile の override metadata を表示します。

### `kelpiemcp env forget <profile> <key>`

目的:

起動中の `KelpieMCPServer` から、指定 profile / key の環境変数 override を削除します。

構文:

```powershell
kelpiemcp env forget vps01 APP_ENV
```

処理内容:

指定した override をメモリ上から削除します。削除には `AllowSetEnvironmentValues` と、対象 key の `SetCommon` または `SetSecret` rule が必要です。

### `kelpiemcp env clear <profile>`

目的:

起動中の `KelpieMCPServer` から、指定 profile の環境変数 override をすべて削除します。

構文:

```powershell
kelpiemcp env clear vps01
```

処理内容:

指定した profile の override をメモリ上から削除し、削除件数を表示します。override は process memory だけに保存されるため、`KelpieMCPServer` 停止時にも消えます。

### `kelpie init [--silent] [profile]`

目的:

`KelpieHome` 配下に初期ディレクトリとサンプル設定ファイルを作成します。既存ファイルは上書きしません。

構文:

```powershell
kelpie init
kelpie init vps01
kelpie init --silent
kelpie init --silent vps01
```

引数詳細:

- `profile`: 作成するプロファイル名。省略時は `sample`。
- `--silent`: 対話入力せず、既定値だけで `kelpiemcp.json` と profile ひな形を生成する。

引数サンプル:

- 省略時: `sample`
- 指定時: `vps01`

処理内容:

`KelpieHome` 配下に `config`、`profiles`、`keys` などの初期ディレクトリとサンプル設定ファイルを作成します。既存ファイルは上書きしません。
既定では、新規 `kelpiemcp.json` を作成する前に `LogDirectory` と `Server.ControlPipeName` を対話入力します。公開ポートは `KelpieMCPServer` の起動時に渡すため、`kelpie init` では保存しません。新規 profile file を作成する前には host address、port、SSH user、authentication method、private key file または password secret name、OS family、mode、allowed roots、deny pattern を対話入力します。Enter を押すと表示された既定値を使います。自動セットアップでは `--silent` を指定します。
初期化済み `KelpieHome` に profile ひな形だけを追加する場合は `kelpie profile create <profile>` を使います。

実行結果サンプル:

```text
Kelpie home: F:\Kelpie
Profile: vps01
Created directories:
  F:\Kelpie\config
  F:\Kelpie\profiles
  F:\Kelpie\keys
Created files:
  F:\Kelpie\config\kelpie.json
  F:\Kelpie\config\kelpiemcp.json
  F:\Kelpie\profiles\vps01.json
```

### `kelpie config --check`

目的:

SSH 接続を行わず、Kelpie CLI と MCP のローカル設定ファイルを検証します。
`kelpie init` 後、`config/kelpie.json` や `config/kelpiemcp.json` の編集後、SSH 側の問題を調べる前のローカル健全性確認として使います。

構文:

```powershell
kelpie config --check
kelpie config check
kelpie config check --no-pager
```

処理内容:

`config/kelpie.json` と `config/kelpiemcp.json` を読み、ファイル存在、JSON 構文、正規 `Editor` キー、MCP server 設定、runtime directory を確認します。
結果は `項目名: OK` または `項目名: NG (理由)` で表示します。複数値の項目は最初に項目名を表示し、1件ずつインデントして表示します。
最後に `Check summary: OK=<OK件数>/<check件数> NG=<NG件数>/<check件数>` を表示します。
対話 terminal では、1画面を超える長い出力を `-- more -- (Return to continue, q to quit)` でページングします。
`--no-pager` でページングを無効化できます。`--pager` でページングを要求できますが、redirect や非対話出力では停止せず全出力します。

実行結果サンプル:

```text
Kelpie config file: OK
Kelpie config JSON: OK
Editor: OK
MCP config file: OK
MCP config JSON: OK
Server: OK
Server.ControlPipeName: OK
Server.Port: OK
Directories:
  config: OK
  profiles: OK
  logs: OK
  bin: OK
  keys: OK
  dat: OK
Check summary: OK=14/14 NG=0/14
```

### `kelpie open <profile>`

目的:

ログイン対象のプロファイルを開き、現在の open profile として保存します。

構文:

```powershell
kelpie open vps01
```

引数詳細:

- `profile`: 開くプロファイル名。`KelpieHome/profiles/<profile>.json` が存在する必要があります。

引数サンプル:

- `vps01`

処理内容:

指定プロファイルの存在を確認し、現在の open profile としてランタイム状態ファイルへ保存します。

実行結果サンプル:

```text
Opened profile: vps01
Use `kelpie login` to start a session.
```

### `kelpie login`

SSH接続失敗は非対話コマンドと同じ固定メッセージで、到達不能、タイムアウト、認証拒否、その他のSSH失敗に分類します。内部例外の本文は表示しません。

目的:

現在 `kelpie open <profile>` で開いているプロファイルへログインし、永続的な SSH 対話シェルを開始します。

構文:

```powershell
kelpie login
```

引数詳細:

- なし。対象プロファイルは事前に `kelpie open <profile>` で選択します。

引数サンプル:

- なし。

処理内容:

open 済みプロファイルへログインし、SSH 対話シェルを開始します。

実行結果サンプル:

```text
Connected profile: vps01
Type `exit` to close the remote shell.
kelpie:vps01> pwd
/home/deploy
kelpie:vps01> exit
Session closed: vps01
```

ポリシー違反の場合:

```text
KelpiePolicyError: command is forbidden: shutdown
```

### `kelpie login --console`

目的:

現在開いているプロファイルを使い、新しいコンソールウィンドウで `kelpie login` を起動します。

構文:

```powershell
kelpie login --console
```

引数詳細:

- `--console`: 今回だけコンソール対話として開始します。

引数サンプル:

- `--console`

処理内容:

open 済みプロファイルを使い、既定モードに関係なく新しいコンソールウィンドウで SSH 対話ログインを開始します。

実行結果サンプル:

```text
Kelpie login console started: vps01
```

### `kelpie logout`

目的:

現在の対話セッションからログアウトする候補です。現時点では未実装です。

構文:

```powershell
kelpie logout
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

現在の対話セッションからログアウトする候補です。現時点では未実装です。

実行結果サンプル:

```text
Session closed: ssh-a1b2c3d4e5f6
```

### `kelpie profiles`

目的:

設定済み SSH プロファイル一覧を表示します。

構文:

```powershell
kelpie profiles
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

`KelpieHome/profiles` 配下の SSH プロファイル一覧を表示します。

実行結果サンプル:

```text
vps01
vps02
```

設定済みプロファイルがない場合:

```text
No SSH profiles found.
```

### `kelpie sessions`

目的:

起動中の `KelpieMCPServer` が保持している一時 SSH セッション一覧を表示します。

構文:

```powershell
kelpie sessions
```

引数詳細:

- なし。

引数サンプル:

- なし。

処理内容:

起動中の `KelpieMCPServer` が保持している一時 SSH セッション一覧を表示します。

実行結果サンプル:

```text
Sessions:
ssh-a1b2c3d4e5f6  vps01  password  2026-06-05 01:02:03Z
```

セッションがない場合:

```text
Sessions:
(none)
```

### `kelpie kill <handle>`

目的:

起動中の `KelpieMCPServer` が保持している一時 SSH セッションを、`kelpie sessions` で表示された handle で終了します。

構文:

```powershell
kelpie kill ssh-a1b2c3d4e5f6
```

引数詳細:

- `handle`: `kelpie sessions` に表示されたセッションハンドル。

引数サンプル:

- `ssh-a1b2c3d4e5f6`

処理内容:

指定 handle に対応する一時 SSH セッションを終了します。

実行結果サンプル:

```text
SSH session killed: ssh-a1b2c3d4e5f6
```

存在しないセッションを指定した場合:

```text
SSH session was not found: ssh-missing
```

### `kelpie profile create <profile>`

目的:

初期化済み `KelpieHome` に、新しい SSH profile ひな形を1つ作成します。コマンドは対話形式でひな形の値を尋ねます。Enter を押すと表示された既定値を使います。

構文:

```powershell
kelpie profile create vps02
kelpie profile create vps02 --silent
kelpie profile create vps02 --silent --host-address: demo
kelpie profile create vps02 --dry-run --host-address: demo
kelpie profile create vps02 --no-backup
```

引数詳細:

- `profile`: 作成する単一プロファイル名。`KelpieHome/profiles/<profile>.json` として作成されます。wildcard、パス区切り文字、ファイル名に使えない文字は拒否します。
- `--silent`: prompt を出さず、既定値または指定された template option だけで profile を作成します。
- `--host-address <value>`: `Host.Address` を上書きします。`--host-address: <value>` 形式も受け付けます。
- `--port <value>`: `Host.Port` を上書きします。`1` から `65535` の整数です。
- `--ssh-user <value>`: `DefaultUser` を上書きします。
- `--auth-method <privateKey|password>`: `Auth.Method` を上書きします。
- `--private-key-file <value>`: `Auth.PrivateKeyFile` を上書きします。`privateKey` 認証時に使います。
- `--password-secret-name <value>`: `Auth.PasswordSecretName` を上書きします。`password` 認証時に使います。
- `--os-family <value>`: `Platform.OsFamily` を上書きします。
- `--mode <ReadOnly|Safe|Maintenance|Expert>`: 生成する default user の `Mode` を上書きします。
- `--read-only-root <value>`: 生成する read-only root を上書きします。複数回指定できます。`-` で空リストにできます。
- `--read-write-root <value>`: 生成する read-write root を上書きします。複数回指定できます。`-` で空リストにできます。
- `--allowed-root <key=value[;...]>`: 生成する `AllowedRoots` map entry を上書きします。複数回指定できます。`ReadOnly` / `ReadWrite` は `$ReadOnly` / `$ReadWrite` に正規化し、`$Write` などの値はそのまま保持します。
- `--deny-pattern <value>`: 生成する deny pattern を上書きします。複数回指定できます。`-` で空リストにできます。
- `--special-path <key=value[;...]>`: 生成する `SpecialPaths` map entry を上書きします。複数回指定できます。`deny` / `confirm` / `allow` は `Deny` / `Confirm` / `Allow` に正規化します。
- `--dry-run`: 作成・上書き予定の profile path、backup 計画、生成 JSON を表示し、ファイルを変更しません。
- `--no-backup`: 既存 profile を上書きする場合に `.kelpie` backup を作成せず、即コミットとして書き込みます。

処理内容:

`kelpie init` 済みの `KelpieHome` を前提に、`profiles/<profile>.json` だけを新規作成します。`config/kelpie.json`、`config/kelpiemcp.json`、ディレクトリ、trust store、open profile 状態は作成・更新しません。既に同名 profile がある場合は上書き確認を行い、上書き時は旧ファイルを `profiles/<profile>.json.kelpie` として保存します。既に `.kelpie` backup がある場合は、先に `kelpie profile commit <profile>` または `kelpie profile rollback <profile>` を実行するよう案内して失敗します。`--no-backup` 指定時は、上書き時も `.kelpie` backup を作成せず、`Commit profile? [Y/n]:` も尋ねません。`--silent` 指定時は template 値の prompt を出さず、既定値 `Host.Address = localhost`、`Host.Port = 22`、`DefaultUser = deploy`、private-key auth、`Mode = Safe`、`Platform.OsFamily = debian`、read-only root `/var/log`、read-write root `/var/www`、deny pattern `**/.env` で作成します。`--dry-run` 指定時は prompt を出さず、作成先 profile path、backup 計画、生成 JSON を表示し、ファイルは書き込みません。dry-run では template option を `--silent` なしでも指定できます。silent template option は `<profile>` の前後どちらにも指定でき、`--name value`、`--name=value`、`--name: value` 形式を受け付けます。`--allowed-root` と `--special-path` は `;` 区切りの map entry を受け付けます。`;` を含む値は quote してください。PowerShell で `$` を含む場合は、`--allowed-root '/srv/www=$ReadWrite;/tmp=$Write'` のように single quote を推奨します。`--allowed-root` を指定すると既定 allowed-root map は置き換わります。ただし `--read-only-root` / `--read-write-root` も指定した場合は併用されます。`--special-path` を指定すると既定 special-path map は置き換わります。ただし `--deny-pattern` も指定した場合は併用されます。

host address、port、SSH user、authentication method、private key file または password secret name、OS family、mode、allowed roots、deny pattern を対話入力します。password authentication の場合も入力するのは `PasswordSecretName` だけで、パスワード実値は入力・保存しません。optional な allowed-root / deny-pattern prompt では1行に1 pattern を入力できます。空 Enter または `-` で、その prompt を省略または終了します。既存 profile を上書きした場合は最後に `Commit profile? [Y/n]:` を尋ね、`Y` なら `.kelpie` backup を削除し、`n` なら後で commit / rollback できるよう backup を残します。

MCPサーバーの protected trust store へ反映する場合は、作成した profile 内容を確認した後に `kelpiemcp profile add <profile>` を実行します。

戻り値:

- exit code `0`: profile ひな形を作成した。
- exit code non-zero: profile 名不足、profile 名不正、`KelpieHome` 未初期化、上書き拒否、pending backup 既存、またはファイル作成失敗。
- standard output: 作成した profile 名とファイルパス。
- standard error: 検証エラーまたはファイル操作エラー。

実行結果サンプル:

```text
Create SSH profile template.
Press Enter to use the default value.
Host address [localhost]:
Port [22]:
SSH user [deploy]:
Authentication method (privateKey/password) [privateKey]:
Private key file [vps02_ed25519]:
OS family [debian]:
Mode (ReadOnly/Safe/Maintenance/Expert) [Safe]:
Read-only root [Returnで続行]: /var/log/nginx
Read-only root [Returnで続行]:
Read-write root [Returnで続行]:
Deny pattern [Returnで続行]: **/.secret
Deny pattern [Returnで続行]:
Created profile: vps02
Profile file: F:\Kelpie\profiles\vps02.json
```

silent 実行結果サンプル:

```text
kelpie profile create demo --silent --host-address: demo
Created profile: demo
Profile file: F:\Kelpie\profiles\demo.json
```

dry-run 実行結果サンプル:

```text
kelpie profile create demo --dry-run --host-address: demo
Dry run: profile create
Would create profile: demo
Profile file: F:\Kelpie\profiles\demo.json
Would write:
{
  "Host": {
    "Address": "demo",
    "Port": 22
  }
}
No files were changed.
```

silent map 指定サンプル:

```powershell
kelpie profile create demo --silent `
  --allowed-root '/srv/www=$ReadWrite;/tmp=$Write' `
  --special-path '**/.env=Deny;**/.tmp=Allow'
```

既に存在する場合:

```text
Profile already exists: vps02. Overwrite? [Y/n]: Y
...
Commit profile? [Y/n]: n
Profile backup is pending: F:\Kelpie\profiles\vps02.json.kelpie
Run `kelpie profile commit vps02` or `kelpie profile rollback vps02`.
```

### `kelpie profile edit <profile>`

目的:

既存の SSH profile JSON を編集します。操作を指定しない場合は設定済みエディタで profile を開き、エディタ終了後に再パースと検証を行います。

構文:

```powershell
kelpie profile edit vps02
kelpie profile edit vps02 set Host.Port 2224
kelpie profile edit vps02 set Users.kelpie.Mode "Maintenance|WebUser|WebAdmin"
kelpie profile edit vps02 add-root /etc/nginx ReadWrite
kelpie profile edit vps02 rm-root /etc/nginx
kelpie profile edit vps02 add-deny "**/.htpasswd"
kelpie profile edit vps02 rm-deny "**/.htpasswd"
kelpie profile edit vps02 set Host.Port 2222 --no-backup
kelpie profile edit vps02 set Host.Port 2222 --dry-run
kelpie profile delete vps02
kelpie profile delete "vps-*"
kelpie profile clean vps02
kelpie profile commit vps02
kelpie profile rollback vps02
```

引数詳細:

- `profile`: 編集する profile 名。現在の `KelpieHome/profiles` から解決します。
- `dotPath`: `set` で更新する scalar path。許可値は `Host.Address`、`Host.Port`、`Host.HostKeyFingerprintSha256`、`Auth.Method`、`Auth.PrivateKeyFile`、`Auth.PasswordSecretName`、`DefaultUser`、`Users.<user>.Mode`、`Platform.OsFamily`、`Platform.PackageManager` です。
- `value`: `set` の新しい値。`Host.Port` は `1` から `65535` の整数です。
- `path`: `add-root` / `rm-root` の allowed root path または glob です。
- `access`: `add-root` の権限。`ReadOnly`、`ReadWrite`、`$ReadOnly`、`$ReadWrite` を受け付け、`$...` 形式へ正規化します。
- `pattern`: `add-deny` / `rm-deny` の special path glob です。`**/.htpasswd` のように dot を含む pattern も扱えます。
- `--no-backup`: `.kelpie` backup を作成せず、編集結果を即コミットとして書き込みます。
- `--dry-run`: 明示的な編集操作を検証し、書き込み予定の JSON を表示します。ファイルは変更しません。

処理内容:

- `set` は scalar path のみを更新します。object、dictionary、array に相当する path は拒否し、`add-root` / `rm-root` / `add-deny` / `rm-deny` の利用を案内します。
- `profile edit` は単一 profile 名だけを受け入れます。wildcard は拒否します。
- `add-root`、`rm-root`、`add-deny`、`rm-deny` は `Users.<DefaultUser>` が object の場合はその user-level 設定を編集し、それ以外は profile 直下の設定を編集します。
- 既存 profile を変更する前に、現在のファイルを `profiles/<profile>.json.kelpie` として保存します。既に backup がある場合は、commit または rollback するまで編集を拒否します。
- 編集成功後は `Commit profile? [Y/n]:` を尋ねます。`Y` は backup を削除し、`n` は後で `kelpie profile commit <profile>` または `kelpie profile rollback <profile>` できるよう backup を残します。
- `--no-backup` 指定時は `.kelpie` backup を作成せず、`Commit profile? [Y/n]:` も尋ねません。
- `--dry-run` 指定時は `set`、`add-root`、`rm-root`、`add-deny`、`rm-deny` の編集を一時ファイル上で検証し、書き込み予定 JSON を表示します。backup 作成、profile 書き換え、commit prompt は行いません。エディタモード `kelpie profile edit <profile>` では `--dry-run` をサポートせず、明示的な編集操作の利用を案内します。
- `kelpie profile commit <profile-pattern>` は pending `.kelpie` backup を削除し、削除 pending を含む現在の profile JSON 状態を確定扱いにします。
- `kelpie profile rollback <profile-pattern>` は `.kelpie` backup を現在の profile JSON へ戻します。削除 pending の場合は削除済み profile file を復元します。一致する backup がない場合はエラーです。
- 非エディタ操作では、書き込み前に profile 全体を既存 loader/parser で再検証します。検証に失敗した場合は書き込みません。
- 非エディタ操作の書き込みは temp file からの置換で行い、UTF-8 BOMなし、LF 改行で保存します。
- エディタは `config/kelpie.json` の `Editor`、`KELPIE_EDITOR`、`VISUAL`、`EDITOR`、OS既定（Windows は `notepad`、Unix は `vi`）の順に解決します。
- `config/kelpie.json` に旧小文字 `editor` が残っている場合、`kelpie` コマンドは実行ごとに標準出力へ `Editor` へのリネームを促す warning を表示します。
- editor command alias の `vscode` は VS Code `code` CLI として解釈します。Windows では可能な場合に `PATH` / `PATHEXT` から `code` を解決するため、`"Editor": "vscode --wait"` でインストール済みの `code.cmd` を実パス決め打ちなしに使えます。
- special value の `default` は大文字小文字を区別せず、`.json` に関連付けられたアプリで profile file を開きます。`Notepad` も大文字小文字を区別せず Windows Notepad を起動します。
- エディタ起動は終了待ちします。`code` など即時終了するエディタは `"Editor": "code --wait"` のように待機オプション付きで設定します。
- エディタ終了後の検証に失敗した場合は、再編集または中止を選べます。中止すると元内容へ戻します。
- エディタモードは対話コンソール専用です。標準入力リダイレクト中はエラーにします。

戻り値:

- exit code `0`: profile を更新し、検証に成功した。
- exit code non-zero: profile 不存在、pending backup 既存、path または値の不正、profile 検証失敗、エディタ起動失敗、または非対話でのエディタモード実行。
- standard output: 更新した profile 名と解決済み profile file path。
- standard error: 検証エラーまたはエディタエラー。
- 秘密鍵、パスフレーズ、パスワード実値は表示しません。

実行結果サンプル:

```text
Updated profile: vps02
Profile file: F:\Kelpie\profiles\vps02.json
Commit profile? [Y/n]:
```

dry-run 実行結果サンプル:

```text
kelpie profile edit vps02 set Host.Port 2222 --dry-run
Dry run: profile edit
Would update profile: vps02
Profile file: F:\Kelpie\profiles\vps02.json
Would create backup: F:\Kelpie\profiles\vps02.json.kelpie
Would write:
{
  "Host": {
    "Address": "localhost",
    "Port": 2222
  }
}
No files were changed.
```

profile が存在しない場合:

```text
SSH profile was not found: vps02
Use `kelpie profile create vps02` to create it.
```

### `kelpie profile delete <profile-pattern>`

目的:

既存 SSH profile を、profile create/edit と同じ `.kelpie` transaction 方式で1件または複数件削除します。

構文:

```powershell
kelpie profile delete vps02
kelpie profile delete "vps-*"
kelpie profile delete "vps-*" --no-backup
kelpie profile delete "vps-*" --dry-run
```

引数詳細:

| 引数 | 必須 | 説明 |
| :--- | :---: | :--- |
| `<profile-pattern>` | yes | SSH profile 名、または wildcard pattern。`*` は0文字以上、`?` は1文字に一致します。path separator と `*` / `?` 以外の不正ファイル名文字は拒否します。 |
| `--no-backup` | no | `.kelpie` backup を作成せず、一致 profile の削除を即コミットとして扱います。 |
| `--dry-run` | no | 一致 profile、backup 計画、削除計画を表示し、ファイルは変更しません。 |

処理内容:

- wildcard を含まない場合は、既存の `profiles/<profile>.json` が必要です。
- wildcard を含む場合は、設定済み Kelpie home の `profiles/*.json` の file name に対して一致する profile を解決します。コマンドは確認前に一致した profile 名を表示します。
- 一致対象に `.kelpie` backup が既にある場合は warning を表示し、その profile を skip します。pending backup がない他の一致 profile は削除できます。
- 単一 profile の場合は、ファイル変更前に `Delete profile: <profile>? [Y/n]:` を尋ねます。
- wildcard pattern の場合は、ファイル変更前に ``Delete <count> profiles matching `<profile-pattern>`? [Y/n]:`` を尋ねます。
- 確認後、現在の各 profile を `profiles/<profile>.json.kelpie` として保存し、`profiles/<profile>.json` を削除します。
- 最後に、単一 profile では `Commit profile? [Y/n]:`、複数 wildcard match では `Commit profiles? [Y/n]:` を尋ねます。`Y` は backup を削除して削除を確定します。`n` は後で `kelpie profile rollback <profile>` で削除済み profile を復元、または `kelpie profile commit <profile>` で削除を確定できるよう backup を残します。
- `--no-backup` 指定時は `.kelpie` backup を作成せず、削除後の commit 確認も行いません。
- `--dry-run` 指定時は確認 prompt を出さず、backup 作成も profile 削除も行いません。

戻り値:

- profile 削除 transaction の作成またはユーザーによるキャンセル時は exit code `0`。
- profile file と pending backup のどちらにも一致がない、profile pattern が不正、backup または削除に失敗した場合は non-zero exit code。
- 標準出力には一致した profile 名、削除対象 profile 名、file path、pending transaction の案内を出します。
- 標準エラーには検証エラーとファイルシステムエラーを出します。

実行結果サンプル:

```text
Delete profile: vps02? [Y/n]: Y
Deleted profile: vps02
Profile file: F:\Kelpie\profiles\vps02.json
Commit profile? [Y/n]: n
Profile backup is pending: F:\Kelpie\profiles\vps02.json.kelpie
Run `kelpie profile commit vps02` or `kelpie profile rollback vps02`.
```

wildcard 実行結果サンプル:

```text
Matched profiles: 2
  vps-alpha
  vps-beta
Delete 2 profiles matching `vps-*`? [Y/n]: Y
Deleted profiles: 2
  vps-alpha: F:\Kelpie\profiles\vps-alpha.json
  vps-beta: F:\Kelpie\profiles\vps-beta.json
Commit profiles? [Y/n]: n
Profile backups are pending:
  F:\Kelpie\profiles\vps-alpha.json.kelpie
  F:\Kelpie\profiles\vps-beta.json.kelpie
Run `kelpie profile commit <profile>` or `kelpie profile rollback <profile>` for each pending profile.
```

### `kelpie profile clean <profile-pattern>`

目的:

profile file と pending `.kelpie` backup file をまとめて削除します。これは即時 cleanup コマンドであり、新しい backup は作成しません。cleanup 後の profile は `kelpie profile rollback` では復元できません。

構文:

```powershell
kelpie profile clean vps02
kelpie profile clean "vps-*"
kelpie profile clean "vps-*" --dry-run
```

引数詳細:

| 引数 | 必須 | 説明 |
| :--- | :---: | :--- |
| `<profile-pattern>` | yes | SSH profile 名、または wildcard pattern。`*` は0文字以上、`?` は1文字に一致します。path separator と `*` / `?` 以外の不正ファイル名文字は拒否します。 |
| `--dry-run` | no | 削除予定の profile file と backup file を表示し、ファイルは変更しません。 |

処理内容:

- wildcard を含まない場合は、存在する `profiles/<profile>.json` と `profiles/<profile>.json.kelpie` を削除します。
- wildcard を含む場合は、設定済み Kelpie home の `profiles/*.json` と `profiles/*.json.kelpie` の file name に対して一致する profile を重複なしで解決します。
- コマンドは確認前に一致した profile 名を表示します。
- 単一 profile の場合は、ファイル変更前に `Clean profile and backup: <profile>? [Y/n]:` を尋ねます。
- wildcard pattern の場合は、ファイル変更前に ``Clean <count> profiles and backups matching `<profile-pattern>`? [Y/n]:`` を尋ねます。
- 確認後、一致 profile の JSON file と `.kelpie` backup file を、存在するものだけ削除します。
- `--dry-run` 指定時は確認 prompt を出さず、profile file も backup file も削除しません。

戻り値:

- cleanup 実行またはユーザーによるキャンセル時は exit code `0`。
- profile file と pending backup のどちらにも一致がない、profile pattern が不正、または削除に失敗した場合は non-zero exit code。
- 標準出力には一致した profile 名、cleanup 対象 profile 名、file path を出します。
- 標準エラーには検証エラーとファイルシステムエラーを出します。

実行結果サンプル:

```text
Clean profile and backup: vps02? [Y/n]: Y
Cleaned profile: vps02
Removed profile file: F:\Kelpie\profiles\vps02.json
Removed backup: F:\Kelpie\profiles\vps02.json.kelpie
```

wildcard 実行結果サンプル:

```text
Matched profiles: 2
  vps-alpha
  vps-beta
Clean 2 profiles and backups matching `vps-*`? [Y/n]: Y
Cleaned profiles: 2
  vps-alpha: F:\Kelpie\profiles\vps-alpha.json
  vps-beta: F:\Kelpie\profiles\vps-beta.json
```

### `kelpie profile commit <profile-pattern>`

目的:

pending `.kelpie` backup を削除し、profile create/edit/delete の pending transaction を確定扱いにします。

構文:

```powershell
kelpie profile commit vps02
kelpie profile commit "vps-*"
kelpie profile commit "vps-*" --dry-run
```

引数詳細:

| 引数 | 必須 | 説明 |
| :--- | :---: | :--- |
| `<profile-pattern>` | yes | SSH profile 名、または wildcard pattern。`*` は0文字以上、`?` は1文字に一致します。path separator と `*` / `?` 以外の不正ファイル名文字は拒否します。 |
| `--dry-run` | no | 削除予定の backup file を表示し、ファイルは変更しません。 |

処理内容:

- wildcard を含まない場合は `profiles/<profile>.json.kelpie` が必要です。
- wildcard を含む場合は `profiles/*.json.kelpie` から一致する pending backup を解決します。
- `--dry-run` 指定時は確認 prompt を出さず、backup file を削除しません。
- `--dry-run` なしの場合、単一 profile は即時 backup を削除し、wildcard は確認後に一致 backup を削除します。

### `kelpie profile rollback <profile-pattern>`

目的:

pending `.kelpie` backup を profile JSON path へ戻し、profile create/edit/delete の pending transaction を取り消します。

構文:

```powershell
kelpie profile rollback vps02
kelpie profile rollback "vps-*"
kelpie profile rollback "vps-*" --dry-run
```

引数詳細:

| 引数 | 必須 | 説明 |
| :--- | :---: | :--- |
| `<profile-pattern>` | yes | SSH profile 名、または wildcard pattern。`*` は0文字以上、`?` は1文字に一致します。path separator と `*` / `?` 以外の不正ファイル名文字は拒否します。 |
| `--dry-run` | no | 復元予定の backup file と書き込み先 profile file を表示し、ファイルは変更しません。 |

処理内容:

- wildcard を含まない場合は `profiles/<profile>.json.kelpie` が必要です。
- wildcard を含む場合は `profiles/*.json.kelpie` から一致する pending backup を解決します。
- `--dry-run` 指定時は確認 prompt を出さず、profile file の復元も backup file の削除も行いません。
- `--dry-run` なしの場合、単一 profile は即時復元し、wildcard は確認後に一致 backup を復元します。

### `kelpie profile trust-host-key <profile>`

目的:

接続先 SSH サーバーのホスト鍵 SHA256 fingerprint を読み取り、明示確認後に `Host.HostKeyFingerprintSha256` へ記録します。
表示された fingerprint は、VPS 管理画面など信頼できる別経路で確認してから信頼してください。

構文:

```powershell
kelpie profile trust-host-key vps01
kelpie profile trust-host-key vps01 --dry-run
kelpie profile trust-host-key vps01 --no-backup
```

引数詳細:

| 引数 | 必須 | 説明 |
| :--- | :---: | :--- |
| `<profile>` | はい | SSH profile 名。wildcard は拒否します。 |
| `--dry-run` | いいえ | fingerprint を読み取り表示し、一時ファイル上で JSON 更新を検証して書き込み予定 JSON を表示します。実ファイルは変更しません。 |
| `--no-backup` | いいえ | `profiles/<profile>.json.kelpie` backup を作成せず、profile 更新を即時反映します。 |

処理内容:

- 既存の `profiles/<profile>.json` が必要です。
- `profiles/<profile>.json.kelpie` が pending の場合は拒否します。
- 既に `Host.HostKeyFingerprintSha256` が設定済みの場合は上書きしません。
- SSH handshake で server host key fingerprint を読み取ります。remote command は実行しません。
- 受信した fingerprint を表示し、ユーザーに `TRUST` の入力を求めます。
- 確認後、fingerprint を `Host.HostKeyFingerprintSha256` に書き込み、更新後 profile JSON を検証します。
- `--no-backup` なしでは、元 profile を `profiles/<profile>.json.kelpie` として保存し、更新後に `Commit profile? [Y/n]:` を尋ねます。

戻り値:

- fingerprint を記録した場合、既に pin 済みの場合、または dry-run 完了時は exit code `0`。
- profile 不存在、pending backup あり、fingerprint 読み取り失敗、`TRUST` 未入力、profile 更新検証失敗時は non-zero exit code。
- 標準出力には対象 profile、host、port、受信 fingerprint、profile transaction 結果を出します。
- 標準エラーには検証、SSH、確認に関するエラーを出します。

実行結果サンプル:

```text
Reading SSH host key fingerprint for profile: vps01
Host: example.invalid
Port: 22
Received SSH host key fingerprint:
SHA256:abc123
Only trust this key if you verified it through your VPS provider console or another trusted channel.
Type TRUST to record this fingerprint for `vps01`: TRUST
Updated profile: vps01
Profile file: F:\Kelpie\profiles\vps01.json
Commit profile? [Y/n]: Y
Committed profile: vps01
```

安全メモ:

- TOFU は、最初に観測した fingerprint を別経路で確認できる場合にのみ安全です。
- 初回 SSH 接続が中間者攻撃を受けている場合、攻撃者のホスト鍵を pin する危険があります。
- 実ホスト名、実ユーザー名、本番 fingerprint をコミット対象の例に含めないでください。

### `kelpie profile check <profile>`

目的:

SSH 接続を行わず、単一 SSH profile file を検証します。wildcard は対応しません。
`kelpie open` の前、profile 編集後、MCP profile baseline の信頼追加や再読み込み前の確認に使います。

構文:

```powershell
kelpie profile check vps01
kelpie profile check vps01 --no-pager
```

処理内容:

`profiles/<profile>.json` を読み、ファイル存在、JSON 構文、profile schema、接続項目、認証参照、command provider 対応、policy list、user、pending `.kelpie` backup を確認します。
結果は `項目名: OK` または `項目名: NG (理由)` で表示します。複数値の項目は `kelpie profile show` と同様に、最初に項目名を表示し、1件ずつインデントして表示します。空リストは `(empty list): OK` と表示します。
最後に `Check summary: OK=<OK件数>/<check件数> NG=<NG件数>/<check件数>` を表示します。
対話 terminal では、1画面を超える長い出力を `-- more -- (Return to continue, q to quit)` でページングします。
`--no-pager` でページングを無効化できます。`--pager` でページングを要求できますが、redirect や非対話出力では停止せず全出力します。
`User` または `Users` に直接 `root` login がある場合は NG です。private-key 認証では、解決後の秘密鍵ファイルが存在するかを確認します。

実行結果サンプル:

```text
Profile file: OK
Profile JSON: OK
Profile schema: OK
Host.Address: OK
Host.Port: OK
User: OK
Auth.Method: OK
Auth.PrivateKeyFile: OK
Platform.OsFamily: OK
Platform.PackageManager: OK
Mode: OK
Command providers:
  DebianDiagnosticCommandProvider: OK
Capabilities:
  (empty list): OK
Roles:
  Safe: OK
Allowed roots:
  /var/www: OK
Special paths:
  **/.env: OK
Users:
  deploy: OK
Pending backup: OK
Check summary: OK=18/18 NG=0/18
```

### `kelpie profile show <profile-pattern>`

目的:

対象プロファイルの概要を表示します。秘密鍵パスやパスワードそのものは表示しません。

構文:

```powershell
kelpie profile show vps01
kelpie profile show vps01 --no-pager
```

引数詳細:

- `profile`: 表示するプロファイル名。

引数サンプル:

- `vps01`

処理内容:

対象プロファイルを読み込み、接続先、OS family、command provider、mode、認証方式などの概要を表示します。
`Command providers`、`Capabilities`、`Roles`、`Allowed roots`、`Special paths`、`Services`、`Users` などの複数値項目は、インデント付きで1行に1件ずつ表示します。
空の複数値項目は `(empty list)` と表示します。マップ形式の複数値項目では key と value の間に `=>` を表示し、key 列の幅を揃えて value 列を見やすくします。
対話 terminal では、1画面を超える長い出力を `-- more -- (Return to continue, q to quit)` でページングします。
`--no-pager` でページングを無効化できます。`--pager` でページングを要求できますが、redirect や非対話出力では停止せず全出力します。

実行結果サンプル:

```text
Profile: vps01
Host: example.invalid
Port: 22
User: deploy
OS family: alma
Package manager: dnf
Command OS family: rhel
Command providers:
  CommonDiagnosticCommandProvider
  RhelDnfCommandProvider
Capabilities:
  AllowListPackage
Roles:
  Safe
Effective mode: Safe
Allowed roots:
  /var/www  => @Read|@List|@CD|@Write
Special paths:
  **/.env  => Deny
Services:
  (empty list)
Users:
  deploy  => Safe
Authentication: privateKey
Private key: (configured)
```

存在しないプロファイルを指定した場合:

```text
SSH profile was not found: missing
```

### `kelpie status <profile>`

目的:

対象プロファイルの概要と、`KelpieMCPServer` の起動状態を表示します。

構文:

```powershell
kelpie status vps01
```

引数詳細:

- `profile`: 状態を表示するプロファイル名。

引数サンプル:

- `vps01`

処理内容:

対象プロファイルの概要と、`KelpieMCPServer` の起動状態をまとめて表示します。

実行結果サンプル:

```text
Profile: vps01
Host: example.invalid
Port: 22
User: deploy
OS family: alma
Package manager: dnf
Command OS family: rhel
Command providers:
  CommonDiagnosticCommandProvider
  RhelDnfCommandProvider
Capabilities:
  AllowListPackage
Roles:
  Safe
Effective mode: Safe
Allowed roots:
  /var/www  => @Read|@List|@CD|@Write
Special paths:
  **/.env  => Deny
Services:
  (empty list)
Users:
  deploy  => Safe
Authentication: privateKey

KelpieMCPServer: running
MCP URL: http://127.0.0.1:45432/mcp
Health URL: http://127.0.0.1:45432/health
Control pipe: KelpieMCPServer.Control
```

### `kelpie diag <profile>`

目的:

対象プロファイルに対して、診断系 SSH コマンドをまとめて実行します。

構文:

```powershell
kelpie diag vps01
```

引数詳細:

- `profile`: 診断対象のプロファイル名。

引数サンプル:

- `vps01`

処理内容:

対象プロファイルに対して、許可済み診断コマンドをまとめて SSH 実行します。
password profile の場合、CLI は最初に1回だけパスワードを尋ね、現在の `kelpie diag` プロセス内で各診断コマンドに使い回します。
SSH接続失敗は raw stack trace ではなく、短い standard error メッセージとして表示します。到達不能、タイムアウト、認証拒否、その他のSSH失敗を区別し、内部例外の本文は表示しません。

実行結果サンプル:

```text
# get_system_info
Linux example 5.14.0-000.el9.x86_64 #1 SMP PREEMPT_DYNAMIC x86_64 GNU/Linux
# get_disk_usage
Filesystem      Size  Used Avail Use% Mounted on
/dev/vda2        40G  9.2G   31G  24% /
# get_memory_usage
               total        used        free      shared  buff/cache   available
Mem:            1780         420         190          12        1170        1180
# get_listening_ports
Netid State  Recv-Q Send-Q Local Address:Port Peer Address:Port
tcp   LISTEN 0      128          0.0.0.0:22        0.0.0.0:*
# get_failed_services
0 loaded units listed.
```

### `kelpie inventory <profile>`

目的:

対象プロファイルに対して、読み取り専用の接続先 inventory probe を SSH 経由で実行します。

構文:

```powershell
kelpie inventory vps01
```

引数詳細:

- `profile`: inventory を確認するプロファイル名。

引数サンプル:

- `vps01`

処理内容:

MCP tool の `get_target_inventory` と同じ `target_inventory` SSH コマンドを実行します。
`/etc/os-release` と、`python3`、`php`、`node`、`systemctl`、`journalctl`、`findmnt`、`ss`、`ip` などの helper / software command の有無と version 概要を確認します。
検出結果は実行時の probe 結果として表示し、プロファイルファイルへ書き戻しません。

実行結果サンプル:

```text
# target_inventory
OS	Ubuntu	24.04	ubuntu
ITEM	helper	Python	python3	0	Python 3.12.3
ITEM	helper	PHP	php	127	command not found
ITEM	software	Node.js	node	127	command not found
ITEM	software	systemctl	systemctl	0	systemd 255 (255.4-1ubuntu8)
ITEM	software	journalctl	journalctl	0	systemd 255 (255.4-1ubuntu8)
ITEM	software	findmnt	findmnt	0	findmnt from util-linux 2.39.3
ITEM	software	ss	ss	0	ss utility, iproute2-6.1.0
ITEM	software	ip	ip	0	ip utility, iproute2-6.1.0
```

注意:

- inventory にはインストール済み software 名や version が含まれる場合があります。公開 issue などへ貼る前に内容を確認してください。
- 実ホスト名、実ユーザー名、秘密情報、本番パス、顧客データを記録しないでください。

### `kelpie logs <profile> <service> [lines]`

目的:

対象サービスのログを SSH 経由で取得します。`lines` 省略時は `100` 行を取得します。

構文:

```powershell
kelpie logs vps01 nginx.service
kelpie logs vps01 nginx.service 200
```

引数詳細:

- `profile`: ログ取得対象のプロファイル名。
- `service`: systemd サービス名。例: `nginx.service`。
- `lines`: 取得行数。省略時は `100`。

引数サンプル:

- `profile`: `vps01`
- `service`: `nginx.service`
- `lines`: `200`

処理内容:

対象プロファイルで `tail_log` 相当の許可済み SSH コマンドを実行し、指定 service のログを取得します。
password profile の場合、CLI は現在の `kelpie logs` プロセス用にパスワードを尋ねます。
SSH接続失敗は raw stack trace ではなく、短い standard error メッセージとして表示します。到達不能、タイムアウト、認証拒否、その他のSSH失敗を区別し、内部例外の本文は表示しません。

実行結果サンプル:

```text
# tail_log
Jun 05 06:20:01 example nginx[1234]: start worker process 1235
Jun 05 06:21:14 example nginx[1235]: client 203.0.113.10 closed keepalive connection
```

サービス名に危険な文字が含まれる場合:

```text
SSH command argument contains a dangerous fragment: service
```

### `kelpie env keys <profile>`

目的:

対象 profile の SSH user から見える remote 環境変数名を一覧表示します。

構文:

```powershell
kelpie env keys vps01
```

引数詳細:

- `profile`: 環境変数名を取得するプロファイル名。

引数サンプル:

- `profile`: `vps01`

処理内容:

profile の `Capabilities` に `AllowPeekEnvironmentKeys` がある場合だけ実行できます。
`EnvironmentValues` で `Hidden` にした key は出力から除外します。
このコマンドは値を表示しません。

実行結果サンプル:

```text
HOME
LANG
PATH
SHELL
```

### `kelpie env peek <profile> <key>`

目的:

profile が許可した remote 環境変数値を1つ参照します。

構文:

```powershell
kelpie env peek vps01 PATH
```

引数詳細:

- `profile`: 環境変数値を参照するプロファイル名。
- `key`: 参照する環境変数名。

引数サンプル:

- `profile`: `vps01`
- `key`: `PATH`

処理内容:

profile の `Capabilities` に `AllowPeekEnvironmentValues` が必要です。
さらに、対象 key が `EnvironmentValues` で `PeekCommon`、`PeekSecret`、または `Masked` として許可されている必要があります。
`Masked` の場合は実値を返さず、masked value と長さだけを表示します。
`Hidden` と未定義 key の値は参照できません。

実行結果サンプル:

```text
/usr/local/bin:/usr/bin:/bin
```

masked の場合:

```text
************ (length=12)
```

### `kelpie env list <profile>`

目的:

remote の Kelpie env file に保存されている環境変数名を一覧表示します。

構文:

```powershell
kelpie env list vps01
```

引数詳細:

- `profile`: 永続 env file を確認するプロファイル名。

引数サンプル:

- `profile`: `vps01`

処理内容:

対象 remote user の `~/.kelpie/.env` から環境変数名だけを抽出します。
profile の `Capabilities` に `AllowPeekEnvironmentKeys` が必要です。
`EnvironmentValues` で `Hidden` にした key は出力から除外します。
値は表示しません。

実行結果サンプル:

```text
APP_ENV
PATH
```

### `kelpie env persist <profile> <key> <value>`

目的:

remote の Kelpie env file に環境変数値を保存します。

構文:

```powershell
kelpie env persist vps01 APP_ENV production
```

引数詳細:

- `profile`: 環境変数を保存するプロファイル名。
- `key`: 保存する環境変数名。
- `value`: 保存する値。

引数サンプル:

- `profile`: `vps01`
- `key`: `APP_ENV`
- `value`: `production`

処理内容:

対象 remote user の `~/.kelpie/.env` を更新します。
書き込み前に `~/.kelpie/.env.20260617T120000Z.kelpie` のような timestamp 付き backup を作成します。
profile の `Capabilities` に `AllowSetEnvironmentValues` が必要です。
さらに、対象 key が `EnvironmentValues` で `SetCommon` または `SetSecret` として許可されている必要があります。
既存プロセスには自動反映されません。cron、shell、Kelpie 実行などが次回 source した時点で反映されます。

実行結果サンプル:

```text
Updated ~/.kelpie/.env
Backup: ~/.kelpie/.env.20260617T120000Z.kelpie
```

### `kelpie env remove <profile> <key>`

目的:

remote の Kelpie env file から環境変数を削除します。

構文:

```powershell
kelpie env remove vps01 APP_ENV
```

引数詳細:

- `profile`: 環境変数を削除するプロファイル名。
- `key`: 削除する環境変数名。

引数サンプル:

- `profile`: `vps01`
- `key`: `APP_ENV`

処理内容:

対象 remote user の `~/.kelpie/.env` から指定 key の行を削除します。
書き込み前に timestamp 付き `.kelpie` backup を作成します。
profile の `Capabilities` に `AllowSetEnvironmentValues` が必要です。
さらに、対象 key が `EnvironmentValues` で `SetCommon` または `SetSecret` として許可されている必要があります。

実行結果サンプル:

```text
Removed from ~/.kelpie/.env
Backup: ~/.kelpie/.env.20260617T120000Z.kelpie
```

### 人間用Web policy管理

これらのコマンドはWindows管理端末で実行し、明示したSSH profileが選択するVPS上の `/etc/kelpie/web-permission-helper-policy.json` を管理します。Windowsローカルの `/etc/kelpie` は操作せず、MCP callable toolとしても公開しません。設計と安全境界の正本は[ADR-0001](../adr/ADR-0001-REMOTE-WEB-POLICY-MANAGEMENT.md)です。

#### 入力仕様

```text
kelpiemcp web-policy list <profile> [<site-root>]
kelpiemcp web-policy add <profile> <site-root> <file-path> <Update|Create>
kelpiemcp web-policy remove <profile> <site-root> <file-path>
kelpiemcp web-policy apply <profile> <manifest.json>
kelpiemcp web-policy rollback <profile>
```

- `<site-root>` は `/var/www` のような正規化済みUnix絶対pathです。
- `<file-path>` は `/_webadmin/index.php` のようなsite root相対の絶対pathです。末尾`/*`はそのdirectory直下の通常fileだけ、`/**`は配下の通常fileを再帰的に照合します。root全体または途中のglob、空segment、path traversal、directory自体、symlink逸脱は拒否します。完全一致entryは一致するdirectory globより優先します。
- `Update` は既存regular fileの原子的置換を許可します。`Create` は、その完全一致pathが存在しない場合の作成も許可します。
- 確認を省略するoptionは受け付けません。
- `apply` は `{"sites":{"/site/root":{"changes":[{"operation":"add","path":"/file","access":"Create"}]}}}` 形式のローカルJSON objectを受け取ります。初期版は`add`だけを扱い、field名の完全一致を要求し、64 KiB、32 site、256変更を上限とします。

#### 状態・出力仕様

- `list` はJSON文書全体を検証し、`site-root`、`file-path`、accessを表示します。読み取り専用であり、redirect可能です。
- `add` は既存entryを拒否し、`remove` は存在しないentryを拒否します。`rollback` は最新のmanaged backupを復元します。
- `apply` はpreview前に全変更を検証し、重複pathを拒否します。各manifest entryはupsertとして扱い、未登録なら追加、異なるaccessなら更新、同じaccessなら無変更とします。混在時は1回の確認と1回の原子的置換で適用し、全件無変更なら確認、backup、置換、成功auditを行わず正常終了します。`add`、`remove`、`apply`、`rollback`の成功結果には`success: true`を出力し、`apply`ではさらに`changed`、`addedCount`、`updatedCount`、`unchangedCount`を出力します。検証または置換後処理に失敗した場合は、変更前policyを維持または復元します。復元時の原子的renameは最大2回試行し、両方が失敗した場合はerrorを返して復旧用managed backupを保持します。
- 変更コマンドは標準入力と標準出力の両方に接続した人間用terminalを必須とします。選択したVPS上のhelperは、限定した非対話sudoによるeffective rootと、root所有でgroupとothersから書き込めない既存の非symlink regular policy fileを必須とします。
- 書込み前に現在と変更後のJSON差分を表示し、暗号学的に生成した小文字16進数4桁の確認コードを要求します。入力比較では大文字・小文字を区別しません。EOF、不一致、redirect、余分な引数ではpolicyを変更しません。
- 変更後JSONとbackup JSONをparseし、schemaを検証します。policyは `Sites.<site-root>.AllowedFiles.<file-path>` と `Update` または `Create` だけを受け付けます。helperは解決済み書込みpathに対して完全一致entryと限定directory globを再評価します。存在しないfileには`Create`が必要で、`Update`は既存の通常fileだけを許可します。
- 元fileのUID、GID、Unix modeをbackupと一時fileへ適用します。同じdirectory内の原子的renameで置換し、置換後のmetadataも検証します。
- backupは `/etc/kelpie/.web-policy-backups/` に保存します。rollbackを含む各変更でtimestamp付きbackupを作るため、rollback操作自体も復旧できます。
- 置換前と完了後に `/var/log/kelpie/web-policy-audit.jsonl` へ監査eventを追記してflushします。監査logはroot所有mode `0600`で、操作metadataとpathだけを記録し、file内容は記録しません。

#### エラー仕様

構文またはJSON不正、未対応fieldや値、危険なpath、非対話実行、非root実行、安全でない所有者やmode、確認コード不一致、entryまたはbackup不足、metadata維持失敗、backup失敗、監査失敗、原子的置換失敗では終了code `1`を返します。単発の`add`は既存entryを引き続き拒否しますが、`apply`は更新または無変更として扱います。想定済みのcommand失敗では、例外型、source path、行番号、stack traceを表示せず簡潔なerrorを出力します。VPS helperが`policy` actionに未対応の場合は、root所有とmode `0755`を維持してhelper `0.2.1.0`以降へ更新するよう案内します。要求した読み取り、変更、または確認済みの無変更が完了した場合に`0`を返します。

### 人間用helper更新

このコマンドは[ADR-0002](../adr/ADR-0002-PRIVILEGED-HELPER-UPDATE.md)を実装します。MCP callable toolではなく、`ssh_run_allowed_command`からも選択できません。

```text
kelpiemcp helper update <profile> <local-artifact>
```

`<local-artifact>`は単一の実行可能な通常fileである必要があります。Linux x64 helperは、`--self-contained true -p:PublishSingleFile=true`を指定してpublishしてください。隣接runtime fileを必要とするframework-dependent apphost単体は、更新artifactとして使用できません。

local regular fileを検証してhashを計算し、内部SFTPで固定staging pathへ転送します。remote hashを照合し、現在versionとhashを表示します。hashが同じ場合は確認と置換を行わず、`changed: false`で正常終了します。異なる場合は小文字16進数4桁のランダム確認コードを要求し、入力比較では大文字・小文字を区別しません。非公開の固定コマンドwrapperが現行helperをbackupし、root所有の一時fileを再検証して`root:root`、mode `0755`を設定し、対象へ原子的に置換してidentityを確認し、`logger`へ完了を記録します。成功時は`success`、`changed`、`message`を含むJSON結果を出力します。特権処理が失敗した場合はrollbackを試みます。

特権処理はKelpieSSHの既存内部encoded root-command channelを再利用します。完全固定scriptをCLI内へ埋め込み、検証済みSHA-256だけを引数として受け取ります。command providerやMCP toolには登録せず、helper更新専用sudoersの追加も不要です。

artifact、転送hash、確認、既存内部root-command権限、version identity、backup、metadata更新、原子的rename、更新後検証のいずれかが失敗した場合は終了code `1`を返します。root SSH loginや外部入力のshell commandへfallbackしません。

### `kelpie version`

目的:

バージョン情報を表示します。

構文:

```powershell
kelpie version
kelpie --version
kelpie -v
```

引数詳細:

- なし。`--version` / `-v` は別名です。

引数サンプル:

- なし。

処理内容:

`kelpie` のバージョン情報を表示します。

実行結果サンプル:

```text
kelpie 0.3.1.0
```

### `kelpie help`

目的:

コマンドヘルプを表示します。

構文:

```powershell
kelpie help
kelpie --help
kelpie -h
```

引数詳細:

- なし。`--help` / `-h` は別名です。

引数サンプル:

- なし。

処理内容:

利用可能な `kelpie` コマンドと option を表示します。

実行結果サンプル:

```text
Usage:
  kelpie init [--silent] [profile]
  kelpie open <profile>
  kelpie login
  kelpie login --console
  kelpie logout
  kelpie profiles
  kelpie sessions
  kelpie kill <handle>
  kelpie profile create <profile> [--silent] [--no-backup] [--dry-run] [options]
  kelpie profile edit <profile> [--no-backup]
  kelpie profile edit <profile> set <dotPath> <value> [--no-backup] [--dry-run]
  kelpie profile edit <profile> add-root <path> <access> [--no-backup] [--dry-run]
  kelpie profile edit <profile> rm-root <path> [--no-backup] [--dry-run]
  kelpie profile edit <profile> add-deny <pattern> [--no-backup] [--dry-run]
  kelpie profile edit <profile> rm-deny <pattern> [--no-backup] [--dry-run]
  kelpie profile delete <profile-pattern> [--no-backup] [--dry-run]
  kelpie profile clean <profile-pattern> [--dry-run]
  kelpie profile commit <profile-pattern> [--dry-run]
  kelpie profile rollback <profile-pattern> [--dry-run]
  kelpie profile trust-host-key <profile> [--no-backup] [--dry-run]
  kelpie profile check <profile>
  kelpie profile show <profile-pattern>
  kelpie status <profile>
  kelpie diag <profile>
  kelpie inventory <profile>
  kelpie logs <profile> <service> [lines]
  kelpie env keys <profile>
  kelpie env peek <profile> <key>
  kelpie env list <profile>
  kelpie env persist <profile> <key> <value>
  kelpie env remove <profile> <key>
  kelpie version
  kelpie help

Options:
  --version, -v  Show version information.
  --help, -h     Show command help.
  --config-dir <dir>    Override the config directory.
  --profiles-dir <dir>  Override the SSH profile directory.
  --logs-dir <dir>      Override the log directory.
  --bin-dir <dir>       Override the binary directory.
  --keys-dir <dir>      Override the key directory.
  --dat-dir <dir>       Override the runtime data directory.
```

### `kelpiemcp version`

目的:

`kelpiemcp` のバージョン情報を表示します。

構文:

```powershell
kelpiemcp version
kelpiemcp --version
kelpiemcp -v
```

引数詳細:

- なし。`--version` / `-v` は別名です。

引数サンプル:

- なし。

処理内容:

`kelpiemcp` のバージョン情報を表示します。

実行結果サンプル:

```text
kelpiemcp 0.3.4.0
```

### `kelpiemcp help`

目的:

`kelpiemcp` のコマンドヘルプを表示します。

構文:

```powershell
kelpiemcp help
kelpiemcp --help
kelpiemcp -h
```

引数詳細:

- なし。`--help` / `-h` は別名です。

引数サンプル:

- なし。

処理内容:

利用可能な `kelpiemcp` コマンドと option を表示します。

実行結果サンプル:

```text
Usage:
  kelpiemcp start [--reload-config]
  kelpiemcp stop
  kelpiemcp status
  kelpiemcp service unregister   (removes a legacy Windows Service)
  kelpiemcp service status
  kelpiemcp profile add <profile>
  kelpiemcp profile reload <profile> [--approve-privilege-expansion]
  kelpiemcp profile revoke <profile>
  kelpiemcp profile-capabilities [profile]
  kelpiemcp password <profile>
  kelpiemcp forget <profile>
  kelpiemcp version
  kelpiemcp help

Options:
  --version, -v  Show version information.
  --help, -h     Show command help.
  --config-dir <dir>    Override the config directory.
  --profiles-dir <dir>  Override the SSH profile directory.
  --logs-dir <dir>      Override the log directory.
  --bin-dir <dir>       Override the binary directory.
  --keys-dir <dir>      Override the key directory.
  --dat-dir <dir>       Override the runtime data directory.
```

### `kelpie services <profile> [state] [limit]`

目的:

対象プロファイルのsystemdサービス状態を、状態変更せず一覧表示します。

構文:

```powershell
kelpie services vps01
kelpie services vps01 failed 25
```

引数詳細:

- `profile`: サービス状態を表示するプロファイル名。
- `state`: 任意のsystemd状態フィルター。省略時は`running`。
- `limit`: 任意の最大出力行数。省略時は`100`。1～3桁の10進数を指定します。

引数サンプル:

- `vps01`
- `failed`
- `25`

処理内容:

対象プロファイルで許可済みの`list_services` SSHコマンドを実行し、指定状態に一致するサービスを指定行数まで表示します。サービスの起動、停止、有効化、無効化、再起動は行いません。

実行結果サンプル:

```text
# list_services
sshd.service loaded active running OpenSSH server daemon
```

注意:

- サービス名や説明から導入済みsoftwareが分かる場合があります。公開前に出力内容を確認してください。

### `kelpie pkg ...`

目的:

SSH profile の package provider を使って、package 情報確認、dry-run、確認付き install / remove を行います。

構文:

```powershell
kelpie pkg check-updates vps01
kelpie pkg info vps01 nginx
kelpie pkg search vps01 nginx 20
kelpie pkg list-installed vps01 nginx 50
kelpie pkg simulate-install vps01 nginx
kelpie pkg simulate-remove vps01 nginx
kelpie pkg install vps01 nginx
kelpie pkg install vps01 nginx --confirm pkg_install:nginx
kelpie pkg remove vps01 nginx
kelpie pkg remove vps01 nginx --confirm pkg_remove:nginx
```

引数詳細:

- `check-updates <profile>`: 更新可能な package を確認します。
- `info <profile> <package>`: 対象 package の情報を表示します。
- `search <profile> <query> [limit]`: package を検索します。`limit` 省略時は `20` です。
- `list-installed <profile> <filter> [limit]`: installed package を絞り込み表示します。`limit` 省略時は `50` です。
- `simulate-install <profile> <package>`: 対象 package の install dry-run を実行します。
- `simulate-remove <profile> <package>`: 対象 package の remove dry-run を実行します。
- `install <profile> <package>`: 確認 token を返し、package install は実行しません。
- `install <profile> <package> --confirm <token>`: exact confirmation token が一致した場合だけ install を実行します。
- `remove <profile> <package>`: 確認 token を返し、package remove は実行しません。
- `remove <profile> <package> --confirm <token>`: exact confirmation token が一致した場合だけ remove を実行します。
- `profile`: 操作対象のプロファイル名。
- `package`: 操作対象の package 名。
- `query`: package search の検索語。
- `filter`: installed package list の絞り込み語。
- `token`: `pkg_install:<package>` または `pkg_remove:<package>` の形式の確認 token。

引数サンプル:

- `profile`: `vps01`
- `package`: `nginx`
- `query`: `nginx`
- `filter`: `nginx`
- `token`: `pkg_install:nginx`

処理内容:

read-only 系 command は remote package manager の出力を表示します。
`install` / `remove` は、`--confirm` なしでは command preview と confirmation token を表示するだけで remote state を変更しません。
`--confirm` 指定時も、profile mode / policy / provider / 入力値を実行直前に再評価します。
token が空、不一致、別 operation 用の場合は実行せず non-zero exit で終了します。

実行結果サンプル:

```text
# pkg_install
Requires confirmation: true
Confirmation: pkg_install:nginx
Command preview: sudo -n env DEBIAN_FRONTEND=noninteractive apt-get install -y 'nginx'
Not executed.
Run after review: kelpie pkg install vps01 nginx --confirm pkg_install:nginx
```

安全上の注意:

- 確認付き変更の前に `simulate-install` / `simulate-remove` を実行してください。
- 初回確認ではローカル Docker SSH コンテナなどの使い捨て target を使ってください。
- package manager の raw log に host、repository、customer data が含まれる場合、公開 issue や公開ログへ貼り付けないでください。

## 安全上の注意

- `COMMANDS.ja.md` は通常のターミナルから直接実行する CLI コマンドの正本です。MCP callable tool は `MCP_COMMANDS.ja.md` を参照してください。
- 平文パスワードは `profiles/<profile>.json` に保存しません。
- 秘密鍵パスやパスワードそのものは CLI 表示に出しません。
- `kelpie login` の対話セッションでは、送信前に Kelpie の `Mode` / `Capabilities` によるポリシー評価を行います。
- `kelpiemcp password <profile>` で保存したパスワードは、起動中の `KelpieMCPServer` のメモリ上だけに保持します。
- `/mcp` は MCP クライアント用の Streamable HTTP endpoint です。ブラウザで起動確認する場合は `http://127.0.0.1:45432/health` を使います。

## ホストの通常再起動

| コマンド | 内容 |
| :--- | :--- |
| `kelpie host-reboot preview <profile>` | 現在の起動情報を読み取り、承認用プレビューを作成。 |
| `kelpie host-reboot request <profile> <operationId> <confirmation>` | 人間の管理者が承認した通常再起動を一度だけ送信。 |
| `kelpie host-reboot inspect <profile> <operationId> [--wait]` | 元の期限内に起動と稼働状態を確認。 |

### `host-reboot preview`

保存済みプロファイルの明示指定が必要です。例: `kelpie host-reboot preview sample`。再起動せず、対象、停止影響、現在のboot IDとカーネル、確認項目、トークンを返します。

### `host-reboot request`

プレビューの操作IDと、人間の管理者が承認した完全一致のトークンが必要です。例: `kelpie host-reboot request sample <OperationId> <Confirmation>`。Accepted、FailedまたはUnknownを返し、自動再送しません。

### `host-reboot inspect`

同じプロファイルと操作IDを指定します。`--wait`は元の期限まで確認し、省略時は一度だけ観測します。再送せず、起動・カーネル・稼働確認の構造化結果を返します。

設定、出力項目、状態・エラー、sudoの管理者手順、承認と復旧は[ホストの通常再起動](HOST_REBOOT.ja.md)を参照してください。CLIはJSONを出力し、エラーまたはFailed/Unknownで非0終了します。

## nginxの特権helperコマンド

リモートLinux helperには固定操作`nginx-plan 1`、`nginx-check 1`、`nginx-apply 1`、`nginx-status 1`、`nginx-commit 1`、`nginx-rollback 1`を追加しました。構造化入力は標準入力で渡し、ファイル内容をシェル引数に含めません。これらはプロバイダー内部の操作です。プロトコル、エラー、作用、導入は[nginx専用トランザクションhelper](NGINX_HELPER.ja.md)を参照してください。`kelpie`や`kelpiemcp`のサブコマンドは追加しません。この機能のためにPythonや汎用シェルへsudo権限を付与しないでください。

## runtime-info

### `kelpie runtime-info`

構文は`kelpie runtime-info <profile> <php|node> [--refresh]`です。runtimeはphp/node完全一致。現在の固定ホスト鍵・非rootプロファイルと通常の読取権限を評価し、D1の信頼候補検査と環境初期化後に実行します。キャッシュせず、開始後の再試行・別runtime切替はしません。新設定や確認トークンは不要です。

実行例: `kelpie runtime-info synthetic-profile php --refresh`。成功結果例は`{"protocol":1,"operation":"runtime.info","runtime":"php","status":"ok","startupMode":"isolated","version":"8.2.35","features":{"json":true,"sha256":true},"cached":false,"warnings":[]}`の各フィールドにホスト生成requestIdとcheckedAtを加えたものです。失敗時の観測値はnullです。CLIは成功0/その他1、MCPは同じ型付き状態を返します。[全入力・出力・状態・エラー・上限・安全条件](RUNTIME_INFO.ja.md)を参照してください。D3はPHP 8とNode 22/24、監査付き実SSHと単体境界を組み合わせて全24要件に合格しました。実AIデスクトップアプリは受入範囲外です。

## Void Linuxパッケージprovider

既存8操作がPlatform.OsFamily=void/voidlinuxとPackageManager=xbps（省略時の既定）へ対応します。公開入力/応答/確認は維持し、読取/dry-runは索引更新を行いません。[契約](VOID_XBPS.ja.md)と[設定例](../../config_samples/servers/void.json)を参照してください。runitサービス操作は未対応です。

### 上限付きSSH応答と開始時の表示

上限付きSSHでは開始・終了の両フレームで固定コマンドの応答を識別します。セッション開始時の表示を本文へ混入させず、書込み検査の厳格な6行形式、権限、MIME判定、容量上限を維持します。詳細は[転送仕様](RUNTIME_DIAGNOSTIC_STARTUP.ja.md)を参照してください。

## Windows管理用トレイと利用者設定

`kelpiemcp tray`でトレイ常駐、`kelpiemcp settings`で設定画面を開きます。対話的な起動時の自動表示は`--no-tray`で抑止できます。サーバーはサインインしている利用者のプロセスとして動作し、起動・停止に管理者権限は不要です。起動・更新・配信元の利用者設定を導入先別のLocalApplicationDataへ保存し、SSHの信頼設定やMCPツールの権限は変更しません。[管理仕様](MCP_MANAGEMENT.ja.md)に設定キー・初期値・更新の失敗条件を記載しています。
