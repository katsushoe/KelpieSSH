using System.Diagnostics;
using System.Globalization;
using KelpieSSH.Application.Management;

namespace KelpieMCPTray;

internal sealed class TrayContext : ApplicationContext
{
    private const string Title = "KelpieMCPServer";
    private readonly TrayEnvironment environment;
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;
    private readonly ToolStripMenuItem restartItem = new("MCPサーバーを再起動");
    private readonly ToolStripMenuItem autostartItem = new("Windowsログオン時に自動起動");
    private readonly ToolStripMenuItem statusItem = new("サーバーの状態を表示");
    private readonly ToolStripMenuItem settingsItem = new("設定");
    private readonly ToolStripMenuItem configurationItem = new(McpServerStatusText.ConfigurationLabel(McpConfigurationState.Unknown)) { Enabled = false };
    private readonly ToolStripMenuItem aboutItem = new("バージョン情報");
    private readonly ToolStripMenuItem serverMenu = new("MCPサーバー");
    private readonly ToolStripMenuItem serverStatusItem = new() { Name = StatusMenuRenderer.StatusItemName, Enabled = false };
    private readonly ToolStripMenuItem serverCheckItem = new("状態を確認");
    private readonly ToolStripMenuItem serverStartItem = new("起動");
    private readonly ToolStripMenuItem serverStopItem = new("停止");
    private readonly ToolStripMenuItem exitItem = new("トレイを終了（サーバーは継続）");
    private readonly System.Windows.Forms.Timer timer;
    private readonly EventWaitHandle settingsSignal;
    private readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(20) };
    // Periodic status check, as in the Itoguruma and Moyai trays: a short /health probe keeps the light current
    // even after a check fails once, without starting the management command every time.
    private readonly System.Windows.Forms.Timer pollTimer = new() { Interval = (int)McpServerHealth.PollInterval.TotalMilliseconds };
    private readonly HttpClient healthClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
    { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 65536 };
    private bool pollInFlight;
    private int statusRevision;
    private string? lastPollFailure;
    private SettingsForm? settingsForm;
    private AboutForm? aboutForm;
    private StatusForm? statusForm;
    private bool busy;
    private bool firstTick = true;
    private readonly bool showSettings;
    private readonly bool skipUpdate;
    private readonly bool skipServer;

    internal TrayContext(TrayEnvironment environment, EventWaitHandle settingsSignal, bool showSettings, bool skipUpdate, bool skipServer)
    {
        this.environment = environment; this.showSettings = showSettings; this.skipUpdate = skipUpdate; this.skipServer = skipServer;

        // Same layout as the Moyai tray: restart, preferences and information, the MCP server submenu, then exit.
        menu = new ContextMenuStrip { Renderer = new StatusMenuRenderer() };
        restartItem.Click += async (_, _) => await Restart();
        autostartItem.Click += (_, _) => ToggleLogon();
        statusItem.Click += async (_, _) => await RefreshStatus(notify: false, showDetails: true);
        settingsItem.Click += (_, _) => OpenSettings();
        aboutItem.Click += (_, _) => OpenAbout();
        serverCheckItem.Click += async (_, _) => await RefreshStatus(notify: true);
        serverStartItem.Click += async (_, _) => await Control("start", "--no-tray");
        serverStopItem.Click += async (_, _) => await Control("stop");
        exitItem.Click += (_, _) => ExitThread();
        serverMenu.DropDownItems.AddRange([serverStatusItem, new ToolStripSeparator(), serverCheckItem, serverStartItem, serverStopItem]);
        serverMenu.DropDown.Renderer = menu.Renderer;
        serverMenu.DropDownOpening += async (_, _) => await RefreshStatus(notify: false);
        menu.Items.AddRange([restartItem, new ToolStripSeparator(), autostartItem, statusItem, settingsItem, configurationItem, aboutItem,
            serverMenu, new ToolStripSeparator(), exitItem]);
        menu.Opening += (_, _) => autostartItem.Checked = environment.IsLogonRegistered();
        ShowState(McpServerState.Unknown, McpConfigurationState.Unknown);

        icon = new NotifyIcon { Text = Title, Icon = TrayIcons.For(McpServerState.Unknown), ContextMenuStrip = menu, Visible = true };
        icon.DoubleClick += (_, _) => OpenSettings();
        this.settingsSignal = settingsSignal;
        pollTimer.Tick += async (_, _) => await PollStatus();
        timer = new System.Windows.Forms.Timer { Interval = 500 };
        timer.Tick += async (_, _) =>
        {
            if (settingsSignal.WaitOne(0)) OpenSettings();
            if (!firstTick) return;
            firstTick = false;
            // Start polling first, so a startup check that fails once is corrected by the next poll.
            pollTimer.Start();
            if (showSettings) OpenSettings();
            TrayPreferences preferences;
            try { preferences = TrayPreferences.Load(environment.PreferencesPath); }
            catch (Exception e) { environment.Report(e); OpenSettings(); return; }
            if (!skipUpdate && preferences.CheckUpdatesOnStartup && await CheckUpdate()) return;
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

    private void ToggleLogon()
    {
        // Same persistence as the settings window: the logon task and tray.json change together or not at all.
        var wasRegistered = environment.IsLogonRegistered();
        try
        {
            var preferences = TrayPreferences.Load(environment.PreferencesPath) with { StartAtLogon = !wasRegistered };
            environment.SetLogon(!wasRegistered);
            try { preferences.Save(environment.PreferencesPath); }
            catch { environment.SetLogon(wasRegistered); throw; }
            autostartItem.Checked = !wasRegistered;
        }
        catch (Exception e) { environment.Report(e); }
    }

    private async Task RefreshStatus(bool notify, bool showDetails = false)
    {
        if (busy) return;
        busy = true;
        statusRevision++;
        try
        {
            serverStatusItem.Text = "MCPサーバー: 確認中...";
            var result = await environment.ControlAsync("status");
            var state = McpServerStatusText.Parse(result.ExitCode, result.Output);
            var started = ServerStartedUtc();
            var configuration = McpServerStatusText.Configuration(state, started, ConfigurationWrittenUtc());
            ShowState(state, configuration);
            if (notify) Notify(McpServerStatusText.Describe(state, result.Output), state == McpServerState.Running ? ToolTipIcon.Info : ToolTipIcon.Warning);
            if (showDetails) ShowDetails(state, configuration, started, result);
        }
        catch (Exception e)
        {
            ShowState(McpServerState.Unknown, McpConfigurationState.Unknown);
            environment.Log("Status: " + e.GetType().Name);
            if (notify || showDetails) environment.Report(e);
        }
        finally { busy = false; }
    }

    private async Task PollStatus()
    {
        if (busy || pollInFlight) return;
        pollInFlight = true;
        var revision = statusRevision;
        try
        {
            var state = await ProbeHealth();
            // A menu action or an explicit check started meanwhile owns the display; drop this result.
            if (busy || revision != statusRevision) return;
            ShowState(state, McpServerStatusText.Configuration(state, ServerStartedUtc(), ConfigurationWrittenUtc()));
            lastPollFailure = null;
        }
        catch (Exception e)
        {
            // Log a repeated failure only once until the poll succeeds or fails differently.
            var failure = e.GetType().Name;
            if (failure != lastPollFailure) environment.Log("Status poll: " + failure);
            lastPollFailure = failure;
        }
        finally { pollInFlight = false; }
    }

    private async Task<McpServerState> ProbeHealth()
    {
        var uri = McpServerHealth.HealthUri;
        using var timeout = new CancellationTokenSource(McpServerHealth.ProbeTimeout);
        try
        {
            using var response = await healthClient.GetAsync(uri, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            return McpServerHealth.Classify((int)response.StatusCode, body, ServerStartedUtc() is not null);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return McpServerHealth.Classify(null, null, ServerStartedUtc() is not null);
        }
    }

    private void ShowDetails(McpServerState state, McpConfigurationState configuration, DateTimeOffset? started, CommandOutcome result)
    {
        var lines = new List<string> { McpServerStatusText.ServerLabel(state, ServerVersion()), McpServerStatusText.ConfigurationLabel(configuration) };
        if (started is { } time) lines.Add("起動時刻: " + time.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
        lines.Add("導入先: " + environment.InstallRoot);
        lines.Add("設定ファイル: " + ConfigurationPath);
        lines.Add(string.Empty);
        lines.Add(result.Output.Trim());
        if (statusForm is null || statusForm.IsDisposed) statusForm = new StatusForm();
        statusForm.ShowDetails(string.Join(Environment.NewLine, lines));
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

    private async Task Restart()
    {
        if (busy) return;
        busy = true;
        try
        {
            restartItem.Enabled = false;
            var status = await environment.ControlAsync("status");
            if (McpServerStatusText.Parse(status.ExitCode, status.Output) == McpServerState.Running)
            {
                var stop = await environment.ControlAsync("stop");
                if (stop.ExitCode != 0) throw new InvalidOperationException("サーバーを停止できませんでした。" + stop.Output.Trim());
                var deadline = DateTime.UtcNow.AddSeconds(30);
                while (true)
                {
                    await Task.Delay(500);
                    var current = await environment.ControlAsync("status");
                    var state = McpServerStatusText.Parse(current.ExitCode, current.Output);
                    if (state == McpServerState.Stopped) break;
                    if (state == McpServerState.Unknown) throw new InvalidOperationException("サーバーの停止を確認できませんでした。");
                    if (DateTime.UtcNow > deadline) throw new TimeoutException("サーバーの停止が時間内に完了しませんでした。");
                }
            }

            var start = await environment.ControlAsync("start", "--no-tray");
            environment.Log("Control restart exit=" + start.ExitCode);
            Notify(start.ExitCode == 0 ? "MCPサーバーを再起動しました。" : "サーバーを起動できませんでした。管理ログを確認してください。",
                start.ExitCode == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }
        catch (Exception e) { environment.Report(e); }
        finally { busy = false; restartItem.Enabled = true; }

        await Task.Delay(1500);
        await RefreshStatus(notify: false);
    }

    private void ShowState(McpServerState state, McpConfigurationState configuration)
    {
        serverStatusItem.Text = McpServerStatusText.ServerLabel(state, ServerVersion());
        serverStatusItem.Image = TrayIcons.Led(state);
        serverMenu.Image = TrayIcons.Led(state);
        serverStartItem.Enabled = state != McpServerState.Running;
        serverStopItem.Enabled = state != McpServerState.Stopped;
        configurationItem.Text = McpServerStatusText.ConfigurationLabel(configuration);
        if (icon is null) return;
        icon.Icon = TrayIcons.For(state);
        icon.Text = state switch { McpServerState.Running => Title + ": 稼働中", McpServerState.Stopped => Title + ": 停止中", _ => Title };
    }

    private string ServerExecutable => Path.Combine(environment.InstallRoot, "bin", "mcp", "KelpieMCPServer.exe");

    // The installed layout keeps kelpiemcp.json in <install root>\config; directory overrides are not read here.
    private string ConfigurationPath => Path.Combine(environment.InstallRoot, "config", "kelpiemcp.json");

    private string? ServerVersion()
    {
        try { return File.Exists(ServerExecutable) ? FileVersionInfo.GetVersionInfo(ServerExecutable).FileVersion : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private DateTimeOffset? ConfigurationWrittenUtc()
    {
        var path = ConfigurationPath;
        return File.Exists(path) ? new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero) : null;
    }

    private DateTimeOffset? ServerStartedUtc()
    {
        // Only the server process of this installation counts; another installation may run its own server.
        foreach (var process in Process.GetProcessesByName("KelpieMCPServer"))
        {
            using (process)
            {
                try
                {
                    if (string.Equals(process.MainModule?.FileName, ServerExecutable, StringComparison.OrdinalIgnoreCase))
                        return new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
        }

        return null;
    }

    private void Notify(string text, ToolTipIcon kind)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        icon.BalloonTipTitle = Title;
        icon.BalloonTipText = text.Length > 500 ? text[..500] : text;
        icon.BalloonTipIcon = kind;
        icon.ShowBalloonTip(5000);
    }

    private async Task<bool> CheckUpdate()
    {
        if (busy) return false;
        busy = true;
        try
        {
            var preferences = TrayPreferences.Load(environment.PreferencesPath);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var updater = new ReleaseUpdater(client);
            var release = await updater.CheckAsync(preferences.ReleaseApiUrl, environment.BundleVersion(), timeout.Token);
            if (release is null) return false;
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
            Notify("自動更新を完了できませんでした。サーバーは通常どおり起動します。設定と管理ログを確認してください。", ToolTipIcon.Warning);
            return false;
        }
        finally { busy = false; if (icon.Visible) icon.Text = Title; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Stop(); timer.Dispose(); pollTimer.Stop(); pollTimer.Dispose(); healthClient.Dispose(); settingsForm?.Dispose(); aboutForm?.Dispose(); statusForm?.Dispose(); icon.Visible = false; icon.Dispose(); menu.Dispose(); client.Dispose(); }
        base.Dispose(disposing);
    }
}
