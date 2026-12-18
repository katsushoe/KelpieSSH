# KelpieSSH 設定

最終更新: 2026-11-22

この文書は、KelpieSSH の設定ファイル配置と host level settings をまとめる公開リファレンスです。
Profile の詳細な設定ガイダンスは [PROFILE_GUIDE.ja.md](PROFILE_GUIDE.ja.md) を参照してください。
英語版 profile guide は [../../PROFILE_GUIDE.md](../../PROFILE_GUIDE.md) です。

## 設定ディレクトリ

KelpieSSH はローカルの Kelpie home directory を使います。
既定の手動配置では次の場所です。

```text
F:\Kelpie
```

通常の構成は次のとおりです。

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

Kelpie home は startup directory の親ディレクトリから解決します。runtime path override の `--bin-dir <dir>` が指定された場合は、`<dir>` の親ディレクトリを使用します。

KelpieSSH は `KELPIEPRO_HOME` を読みません。

## ファイル生成

`kelpie init` はローカルの directory layout と sample files を作成します。
既存ファイルは上書きしません。

公開サンプルは repository の `config_samples/` 配下にあります。
これらは例であり、実ホストや secrets を含めてはいけません。

```text
config_samples/
├─ kelpie.json
├─ kelpiemcp.json
├─ tray.json
└─ servers/
   └─ vps01.json
```

安全に検証する場合は、`config_samples/servers/vps01.json` を `KelpieHome/profiles/vps01.json` へコピーし、ローカル Docker SSH コンテナなどの使い捨て SSH ターゲット向けに編集してから、次を実行します。

```powershell
kelpie config check
kelpie profile check vps01
```

check コマンドは、SSH 接続を開始する前にローカル設定とプロファイルファイルを検証します。実ホスト名、実ユーザー名、秘密鍵、パスワード、パスフレーズ、raw log をサンプルファイルへコピーしないでください。

## 主な設定

### `config/kelpie.json`

`kelpie` command が読む設定ファイルです。

| 設定項目 | 必須 | 初期値 | 目的 |
| :--- | :---: | :--- | :--- |
| `LogDirectory` | いいえ | `KelpieHome\logs` | CLI logs の出力先。 |
| `LogRotation:MaxFileBytes` | いいえ | `10485760` | ローテーション前のCLIログ最大サイズ（byte）。 |
| `LogRotation:RetainedFileCount` | いいえ | `5` | 保持するCLIログの世代数。`0`では満杯のログを保存せず破棄する。 |
| `OpenProfile` | いいえ | なし | `kelpie open <profile>` で最後に開いた profile 名。通常は runtime state として `dat/kelpie_client_state.json` に保存します。 |
| `Server:ControlPipeName` | いいえ | なし | `kelpie` / `kelpiemcp` が server control に使う local named pipe。通常は `kelpiemcp.json` に設定し、server へ接続する command では有効値が必要です。 |
| `Commands:ExecutablePath` | いいえ | なし | 任意の `kelpie` command 明示 path。 |
| `Commands:WorkingDirectory` | いいえ | なし | 任意の command working directory。 |
| `Editor` | いいえ | 空文字 | `kelpie profile edit <profile>` のエディタモードで使う任意の editor command。引数も指定できます。 |

最小例:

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

`kelpie profile edit <profile>` は editor を次の順に解決します。

1. `config/kelpie.json` の `Editor`
2. `KELPIE_EDITOR`
3. `VISUAL`
4. `EDITOR`
5. OS 既定: Windows は `notepad`、Unix は `vi`

互換性のため、旧小文字 `editor` も受理します。`kelpie.json` に `editor` が含まれる場合、`kelpie` コマンドは実行ごとに標準出力へ `Editor` へのリネームを促す warning を表示します。Kelpie が設定ファイルを更新するタイミングでは `Editor` に正規化します。

エディタプロセスはブロッキング起動し、Kelpie はエディタ終了後に profile を検証します。
通常は即時終了するエディタを使う場合は、次のように待機オプション付きで設定します。

```json
{
  "Editor": "code --wait"
}
```

特別な値:

| 値 | 意味 |
| :--- | :--- |
| `vscode` | 大文字小文字を区別しない VS Code `code` CLI の別名です。Windows では可能な場合に `PATH` / `PATHEXT` から `code` を解決するため、`"Editor": "vscode --wait"` でインストール済みの `code.cmd` を実パス決め打ちなしに使えます。 |
| `Notepad` | 大文字小文字を区別せず Windows Notepad を起動します。 |
| `default` | 大文字小文字を区別せず、OS が `.json` に関連付けたアプリで profile file を開きます。 |

### `config/kelpiemcp.json`

`kelpiemcp` と `KelpieMCPServer` が読む設定ファイルです。

| 設定項目 | 必須 | 初期値 | 目的 |
| :--- | :---: | :--- | :--- |
| `AllowedHosts` | いいえ | `localhost;127.0.0.1;[::1]` | local MCP server の HTTP Host allow-list。 |
| `Server:ControlPipeName` | はい | `KelpieMCPServer.Control` | `kelpiemcp` が server control に使う local named pipe。 |
| `LogDirectory` | いいえ | `KelpieHome\logs` | MCP server logs の出力先。 |
| `LogRotation:MaxFileBytes` | いいえ | `10485760` | ローテーション前のMCPログ最大サイズ（byte）。 |
| `LogRotation:RetainedFileCount` | いいえ | `5` | 保持するMCPログの世代数。`0`では満杯のログを保存せず破棄する。 |
| `Commands:ExecutablePath` | いいえ | Windows では `KelpieHome\bin\mcp\KelpieMCPServer.exe` | 任意の `KelpieMCPServer` executable path。 |
| `Commands:WorkingDirectory` | いいえ | `KelpieHome\bin` | 任意の server working directory。 |
| `ProfileOperations` | いいえ | CLI `Allow`、MCP `Deny` | profile trust 操作を呼び出し経路ごとに許可または拒否する設定。既定では CLI 操作を許可し、MCP 操作を拒否する。 |

既定の MCP endpoint は次のとおりです。

```text
http://127.0.0.1:45432/mcp
```

ブラウザで health check する場合は次を使います。

```text
http://127.0.0.1:45432/health
```

公開ポートは永続的な `kelpiemcp.json` 設定ではなく、起動時オプションです。`KelpieMCPServer` の起動時に `--port <port-number>` で指定します。設定範囲は `1`～`65535`、未指定時の既定値は `45432` です。既存ファイルに従来の `Server.Port` が残っていても無視され、次回 `kelpie init` で設定を更新するときに削除されます。

最小例:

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

現在のログが `MaxFileBytes` を超える書き込みの前に、Kelpieはログを `<name>.log.1` へ変更します。古いログは `.2`、`.3` の順に移動し、`RetainedFileCount` を超えたファイルは削除します。ローテーションと書き込みは同じプロセス間mutex内で処理します。不正な設定値は `kelpie config check` が報告し、実行時のログ処理は既定値へ戻します。

### `ProfileOperations`

`ProfileOperations` は、profile trust 操作を呼び出し経路ごとに制御します。
各操作は `CLI` と `MCP` の設定を持ちます。

設定値:

| 値 | 意味 |
| :--- | :--- |
| `Allow` | その経路で操作を許可する。 |
| `Deny` | その経路で操作を拒否する。 |

互換のため、旧値も読み取ります。`Allowed` と boolean `true` は `Allow`、boolean `false` は `Deny` として扱います。

既定値:

| 設定項目 | 必須 | 初期値 | 目的 |
| :--- | :---: | :--- | :--- |
| `ProfileOperations:Add:CLI` | いいえ | `Allow` | `kelpiemcp profile add <profile>` を許可する。 |
| `ProfileOperations:Reload:CLI` | いいえ | `Allow` | `kelpiemcp profile reload <profile>` を許可する。 |
| `ProfileOperations:Revoke:CLI` | いいえ | `Allow` | `kelpiemcp profile revoke <profile>` を許可する。 |
| `ProfileOperations:Add:MCP` | いいえ | `Deny` | MCP 経由の profile add は公開しない。 |
| `ProfileOperations:Reload:MCP` | いいえ | `Deny` | `profile_reload` の実行と `ssh_profile_capabilities` が返す `ReloadAllowed` の両方を制御する。 |
| `ProfileOperations:Revoke:MCP` | いいえ | `Deny` | MCP 経由の profile revoke は公開しない。 |

CLI 操作が拒否されている場合、該当 command は `Success: false`、`Status: disabled-by-config` の JSON を返します。
`kelpiemcp profile-capabilities [profile]` は trust store の状態と `ProfileOperations:*:CLI` の両方を反映した `AddAllowed`、`ReloadAllowed`、`RevokeAllowed` を返します。

`ProfileOperations:Reload:MCP` が `Deny` の場合、`profile_reload` はcatalogを変更せず `Status: forbidden` を返し、`ssh_profile_capabilities` は `ReloadAllowed: false` と `Reason: disabled-by-config` を返します。
profile file の変更受け入れは、既定では次のユーザー側明示 command で行う設計です。

```powershell
kelpiemcp profile add <profile>
kelpiemcp profile reload <profile>
kelpiemcp profile revoke <profile>
```

`ProfileOperations:Reload:MCP` を `Allow` にするのは、運用者が MCP client にprofile reloadの実行と接続中profileの reload capability表示を明示的に許可する場合だけにしてください。
その場合でも trusted profile hash validation は引き続き適用されるため、この flag だけで編集済み profile file が無条件に受け入れられることはありません。

暗号化trust storeには、信頼済みprofileごとの正規化authorization snapshotも保存します。`kelpiemcp profile reload <profile>`で権限拡張を検出した場合、管理者が返却された変更項目を確認し、`--approve-privilege-expansion`を付けて再実行するまで拒否します。

## 実行状態

### `dat/kelpie_client_state.json`

`kelpie_client_state.json` は `kelpie` CLI の runtime state を保存します。
ユーザーが通常編集する設定ファイルではありません。

`kelpie_client_state.json`が存在せず、旧`storm_state.dat`が存在する場合は一度だけrename移行します。正規fileがすでに存在する場合は正規fileを優先し、旧fileを読み取りfallbackや上書き対象にしません。

例:

```json
{
  "OpenProfile": "vps01"
}
```

| 設定項目 | 必須 | 初期値 | 目的 |
| :--- | :---: | :--- | :--- |
| `OpenProfile` | いいえ | なし | `kelpie open <profile>` で最後に開いた profile。`kelpie login` が参照します。 |

## SSHプロファイル

SSH profiles は `profiles/` 配下の JSON ファイルです。
ファイル名が profile 名になるため、`profiles/vps01.json` は profile `vps01` です。

Profile 詳細は [PROFILE_GUIDE.ja.md](PROFILE_GUIDE.ja.md) を参照してください。

よく使う command:

```powershell
kelpie init vps01
kelpie config check
kelpie profile check vps01
kelpie profile show vps01
kelpie open vps01
kelpie login
```

## ログディレクトリの解決

Log directory は次の順で解決します。

1. 現在の command が読む設定ファイルの `LogDirectory`
2. `KelpieHome/logs`
3. startup directory 配下の `logs`
4. startup directory

`LogDirectory` が相対パスの場合は、設定ファイルの directory から解決します。

## セキュリティ上の注意

### 管理対象Web権限helperポリシー

特権付きmanaged Web書き込みには、`/etc/kelpie/web-permission-helper-policy.json`も必要です。root所有でgroupおよびothersから書き込みできない通常ファイルとして配置し、symlinkにしないでください。`Sites`は絶対site rootから`AllowedFiles`への対応で、各keyは完全一致のsite-relative absolute pathです。`Update`は既存regular fileの置換だけを許可し、`Create`はその完全一致pathが存在しない場合にroot所有・`0644`での新規作成も許可します。wildcardは使えません。例は`config_samples/web-permission-helper-policy.json`を参照してください。

- 実 profile files を commit しないでください。
- private keys、passwords、passphrases、real host names、real user names を commit しないでください。
- production `profiles/`、`keys/`、`dat/`、`logs/` は public repository の外に置いてください。
- plain text password を JSON 設定ファイルに保存してはいけません。
# Lifecycle Providerの認証

信頼済みMCP設定に`Lifecycle`を追加すると段階Deploy Providerを有効にできます。省略時はLifecycle Toolが`authentication_unavailable`を返し、基本情報だけ利用できます。不正な設定では起動に失敗します。変更には既存の管理者向け設定承認・再読み込み手順と再起動が必要です。MCPのAssertionから設定を変更することはできません。

| キー | 必須 | 初期値 | 意味 |
| :--- | :--- | :--- | :--- |
| `Lifecycle.Issuer` | はい | なし | 信頼するMoyaiの発行者。`moyai:`で始まる値を明示します。 |
| `Lifecycle.TrustBundlePath` | はい | なし | Provider管理の公開Trust Bundleへの絶対パス。要求ごとに読み込みます。 |
| `Lifecycle.ReplayDatabasePath` | はい | なし | 同一Providerの全Consumerで共有するSQLite Replay DBの絶対パス。 |
| `Lifecycle.DeploymentDatabasePath` | はい | なし | 非公開のSQLite Deploymentジャーナルの絶対パス。Replay DBとは分離します。 |
| `Lifecycle.Targets` | いいえ | 空 | 管理者が登録した対象の対応表。空の場合は対象を許可しません。 |
| `Lifecycle.Targets[].ProjectId` | はい | なし | 空でないMoyai Project UUID。 |
| `Lifecycle.Targets[].TargetId` | はい | なし | 一意で不変の対象ID。大文字と小文字を区別します。 |
| `Lifecycle.Targets[].ProfileName` | はい | なし | 一意な登録済みSSH Profile名。大文字と小文字を区別せず照合します。 |

雛形は`config_samples/lifecycle.example.json`です。各パスの仮値をProvider管理の絶対パスへ置き換えてください。仮値のまま実行できない構成にしています。設定・Trust Bundle・両DBはサービスアカウントと管理者だけが変更できるよう保護してください。DB初期化時に親ディレクトリを作成しますが、OSの権限付与やサービスのインストールは行いません。

Trust BundleのJSONには共通パッケージの`AssertionJson.Options`を使用します。プロパティ名はsnake_caseです。保存するのは公開検証鍵だけで、SSH資格情報やMoyai署名秘密鍵を含めません。失効は次の要求から適用します。JWTと操作IDはHTTPヘッダーに渡し、設定やTool引数には保存しません。Service Tokenとdual-acceptの設定は非該当です。

Deployment記録にはパス、ハッシュ、トランザクション情報を含みますが、ファイル本文やSSH資格情報は含めません。完了済み段階と未完了の実行予約は再起動後も残ります。結果不明の操作を再試行するために実行予約を削除してはいけません。復旧・保持条件は[ADR-0003](../adr/ADR-0003-STAGED-SERVER-DEPLOYMENT.md)を参照してください。

## ホスト再起動の設定

プロファイルの任意ルート`HostReboot`は`Paths={}`（有効時はリモートパスの明示指定が必須）、`Enabled=false`、`ExpectedKernel=""`、`Services=[]`、`HttpUrls=[]`、`TimeoutSeconds=120`、`PollSeconds=3`を初期値とします。有効化にはMaintenance/Expert、root以外のユーザー、固定ホスト鍵、引数まで限定したsudo権限、信頼登録の権限拡張承認が必要です。入力検証、初期値、出力・状態・エラー、管理者の手順は[ホストの通常再起動](HOST_REBOOT.ja.md)を参照してください。選択ユーザーにも設定を引き継ぎますが、Safe/ReadOnlyユーザーでは利用できません。

## ターミナルと保守操作の設定

特権の作業を制御する、プロファイルの任意ルート項目です。どちらも信頼済みの権限スナップショットに含まれます。

| キー | 既定値 | 動作 |
| :--- | :--- | :--- |
| `Terminal.Enabled` | `true` | `false`で`ssh_terminal_open`を拒否します。有効へ戻す変更は権限拡大です。 |
| `Maintenance.Scripts` | `{}` | rootで実行できるアップロード済みスクリプト。`Directory`、`FilePattern`、`Actions`、`TimeoutSeconds=600`（1〜3600）。 |
| `Maintenance.Databases` | `{}` | 読み取り専用で件数確認と整合性検査ができるSQLite DB。`Engine="sqlite"`、`Path`、`RunAs`（root不可）、`Tables=[]`。 |
| `Maintenance.ConfigChecks` | なし | rootで実行するphp-fpm設定検査。`Engine="php-fpm"`、`Executable`（1階層だけ`{version}`可）、`ConfigFile`、`IniFile`。 |
| `Maintenance.LocalPackages.StagingRoots` | `[]` | ローカルRPMを検査・導入できるディレクトリ。 |

名前、パス、形式が不正なプロファイルは読み込みを拒否します。`Maintenance`の追加と変更は権限拡大で、`profile_reload`時に管理者の確認が必要です。全項目と例は[PROFILE_GUIDE.ja.md](PROFILE_GUIDE.ja.md#maintenance)を参照してください。

### nginx専用トランザクションhelperのポリシー

nginx設定変更には、Linux x64上のhelper 0.2.4.0以降とプロトコル1が必要です。独立したroot所有の`/etc/kelpie/nginx-config-helper-policy.json`と、root専用のトランザクション保存先を設定します。SSHプロファイルからこの許可範囲は拡張できません。`config_samples/nginx-config-helper-policy.json`は初期状態で呼出元と対象をすべて拒否します。各設定キー、所有者、権限、上限、復旧状態、固定sudo規則は[nginx専用トランザクションhelper](NGINX_HELPER.ja.md)を参照してください。既存のウェブ権限ポリシーとは別の契約です。

## Void Linuxパッケージprovider

既存8操作がPlatform.OsFamily=void/voidlinuxとPackageManager=xbps（省略時の既定）へ対応します。公開入力/応答/確認は維持し、読取/dry-runは索引更新を行いません。[契約](VOID_XBPS.ja.md)と[設定例](../../config_samples/servers/void.json)を参照してください。runitサービス操作は未対応です。

## Windows管理用トレイと利用者設定

`kelpiemcp tray`でトレイ常駐、`kelpiemcp settings`で設定画面を開きます。対話的な起動時の自動表示は`--no-tray`で抑止できます。サーバーはサインインしている利用者のプロセスとして動作し、起動・停止に管理者権限は不要です。起動・更新・配信元の利用者設定を導入先別のLocalApplicationDataへ保存し、SSHの信頼設定やMCPツールの権限は変更しません。[管理仕様](MCP_MANAGEMENT.ja.md)に設定キー・初期値・更新の失敗条件を記載しています。
