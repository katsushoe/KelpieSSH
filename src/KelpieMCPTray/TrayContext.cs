using KelpieSSH.Application.Management;

namespace KelpieMCPTray;

internal sealed class TrayContext : ApplicationContext
{
    private const string Title = "KelpieMCPServer";
    private readonly TrayEnvironment environment;
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;
    private readonly ToolStripMenuItem serverMenu = new("MCPサーバー");
    private readonly ToolStripMenuItem serverStatusItem = new("状態: 未確認") { Enabled = false };
    private readonly ToolStripMenuItem serverStartItem = new("起動");
    private readonly ToolStripMenuItem serverStopItem = new("停止");
    private readonly System.Windows.Forms.Timer timer;
    private readonly EventWaitHandle settingsSignal;
    private readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(20) };
    private SettingsForm? settingsForm;
    private AboutForm? aboutForm;
    private bool busy;
    private bool firstTick = true;
    private readonly bool showSettings;
    private readonly bool skipUpdate;
    private readonly bool skipServer;

    internal TrayContext(TrayEnvironment environment, EventWaitHandle settingsSignal, bool showSettings, bool skipUpdate, bool skipServer)
    {
        this.environment = environment; this.showSettings = showSettings; this.skipUpdate = skipUpdate; this.skipServer = skipServer;

        // Same layout as the Itoguruma and Moyai trays: commands, then an "MCP server" submenu, then exit.
        menu = new ContextMenuStrip();
        menu.Items.Add("設定...", null, (_, _) => OpenSettings());
        menu.Items.Add("更新を確認", null, async (_, _) => await CheckUpdate(manual: true));
        menu.Items.Add("ログフォルダーを開く", null, (_, _) => { try { environment.OpenLogs(); } catch (Exception e) { environment.Report(e); } });
        menu.Items.Add("バージョン情報...", null, (_, _) => OpenAbout());
        menu.Items.Add(new ToolStripSeparator());
        var checkItem = new ToolStripMenuItem("状態を確認");
        checkItem.Click += async (_, _) => await RefreshStatus(notify: true);
        serverStartItem.Click += async (_, _) => await Control("start", "--no-tray");
        serverStopItem.Click += async (_, _) => await Control("stop");
        serverMenu.DropDownItems.AddRange([serverStatusItem, new ToolStripSeparator(), checkItem, serverStartItem, serverStopItem]);
        serverMenu.DropDownOpening += async (_, _) => await RefreshStatus(notify: false);
        menu.Items.Add(serverMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("トレイを終了（サーバーは継続）", null, (_, _) => ExitThread());

        icon = new NotifyIcon { Text = Title, Icon = TrayIcons.For(McpServerState.Unknown), ContextMenuStrip = menu, Visible = true };
        icon.DoubleClick += (_, _) => OpenSettings();
        this.settingsSignal = settingsSignal;
        timer = new System.Windows.Forms.Timer { Interval = 500 };
        timer.Tick += async (_, _) =>
        {
            if (settingsSignal.WaitOne(0)) OpenSettings();
            if (!firstTick) return;
            firstTick = false;
            if (showSettings) OpenSettings();
            TrayPreferences preferences;
            try { preferences = TrayPreferences.Load(environment.PreferencesPath); }
            catch (Exception e) { environment.Report(e); OpenSettings(); return; }
            if (!skipUpdate && preferences.CheckUpdatesOnStartup && await CheckUpdate(manual: false)) return;
            if (!skipServer && preferences.AutoStartServer) await Control("start", "--no-tray");
            else await RefreshStatus(notify: false);
        };
        timer.Start();
    }

    private void OpenAbout()
    {
        if (aboutForm is null || aboutForm.IsDisposed)
            aboutForm = new AboutForm(environment.InstallRoot);

        if (!aboutForm.Visible) aboutForm.Show();
        aboutForm.Activate();
    }

    private void OpenSettings()
    {
        try
        {
            if (settingsForm is null || settingsForm.IsDisposed)
                settingsForm = new SettingsForm(environment, TrayPreferences.Load(environment.PreferencesPath));
            if (!settingsForm.Visible) settingsForm.Show();
            if (settingsForm.WindowState == FormWindowState.Minimized) settingsForm.WindowState = FormWindowState.Normal;
            settingsForm.Activate();
        }
        catch (Exception e) { environment.Report(e); }
    }

    private async Task RefreshStatus(bool notify)
    {
        if (busy) return;
        busy = true;
        try
        {
            serverStatusItem.Text = "状態: 確認中...";
            var result = await environment.ControlAsync("status");
            var state = McpServerStatusText.Parse(result.ExitCode, result.Output);
            ShowState(state);
            if (notify) Notify(McpServerStatusText.Describe(state, result.Output), state == McpServerState.Running ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }
        catch (Exception e)
        {
            ShowState(McpServerState.Unknown);
            if (notify) environment.Report(e);
        }
        finally { busy = false; }
    }

    private async Task Control(params string[] args)
    {
        if (busy) return;
        busy = true;
        try
        {
            var result = await environment.ControlAsync(args);
            environment.Log("Control " + args[0] + " exit=" + result.ExitCode);
            Notify(result.ExitCode == 0 ? result.Output.Trim() : "操作を完了できませんでした。管理ログを確認してください。\n" + result.Output.Trim(),
                result.ExitCode == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }
        catch (Exception e) { environment.Report(e); }
        finally { busy = false; }

        // The server takes a moment to open its control pipe after a start request.
        if (args[0] == "start") await Task.Delay(1500);
        await RefreshStatus(notify: false);
    }

    private void ShowState(McpServerState state)
    {
        serverStatusItem.Text = McpServerStatusText.MenuLabel(state);
        serverStartItem.Enabled = state != McpServerState.Running;
        serverStopItem.Enabled = state != McpServerState.Stopped;
        icon.Icon = TrayIcons.For(state);
        icon.Text = state switch { McpServerState.Running => Title + ": 実行中", McpServerState.Stopped => Title + ": 停止中", _ => Title };
    }

    private void Notify(string text, ToolTipIcon kind)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        icon.BalloonTipTitle = Title;
        icon.BalloonTipText = text.Length > 500 ? text[..500] : text;
        icon.BalloonTipIcon = kind;
        icon.ShowBalloonTip(5000);
    }

    private async Task<bool> CheckUpdate(bool manual)
    {
        if (busy) return false;
        busy = true;
        try
        {
            var preferences = TrayPreferences.Load(environment.PreferencesPath);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var updater = new ReleaseUpdater(client);
            var release = await updater.CheckAsync(preferences.ReleaseApiUrl, environment.BundleVersion(), timeout.Token);
            if (release is null)
            {
                if (manual) MessageBox.Show("新しい更新はありません。", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            icon.Text = Title + ": 更新を取得中";
            var directory = Path.Combine(environment.UserDirectory, "updates", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var installer = Path.Combine(directory, "KelpieSSH-" + release.Version + "-x64.msi");
            await updater.DownloadAsync(release, installer, timeout.Token);
            UpdateHost.Start(environment, installer, release.Sha256, release.Size);
            ExitThread();
            return true;
        }
        catch (Exception e)
        {
            environment.Log("Update failed: " + e.GetType().Name + ": " + e.Message);
            if (manual) environment.Report(e);
            else Notify("自動更新を完了できませんでした。サーバーは通常どおり起動します。設定と管理ログを確認してください。", ToolTipIcon.Warning);
            return false;
        }
        finally { busy = false; if (icon.Visible) icon.Text = Title; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Stop(); timer.Dispose(); settingsForm?.Dispose(); aboutForm?.Dispose(); icon.Visible = false; icon.Dispose(); menu.Dispose(); client.Dispose(); }
        base.Dispose(disposing);
    }
}
