using System.Diagnostics;
using System.Security.Principal;
using KelpieSSH.Application.Management;

namespace KelpieMCPTray;

internal sealed class TrayEnvironment
{
    private readonly TrayLogonRegistration logon;
    internal string InstallRoot { get; }
    internal string Identity { get; }
    internal string UserDirectory { get; }
    internal string PreferencesPath => Path.Combine(UserDirectory, "tray.json");
    internal string Cli => Path.Combine(InstallRoot, "bin", "kelpiemcp.exe");
    internal string TrayExecutable => Path.Combine(InstallRoot, "bin", "KelpieMCPTray.exe");
    internal string LogDirectory => Path.Combine(InstallRoot, "logs");

    internal TrayEnvironment(string installRoot)
    {
        // The MSI passes "[INSTALLFOLDER]." while launchers pass the plain folder; the logon value must match for both.
        InstallRoot = ManagementPaths.NormalizeInstallRoot(installRoot);
        Identity = ManagementPaths.Identity(InstallRoot);
        UserDirectory = ManagementPaths.UserDirectory(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), InstallRoot);
        Directory.CreateDirectory(UserDirectory);
        using var user = WindowsIdentity.GetCurrent();
        var task = new TrayLogonTask(InstallRoot, user.User!.Value);
        logon = new TrayLogonRegistration(task, new TaskSchedulerLogonStore(task), new RunKeyLogonStore("KelpieMCPTray-" + Identity), Log);
    }

    internal bool IsLogonRegistered() => logon.IsRegistered();
    internal void SetLogon(bool enabled) => logon.Set(enabled);
    /// <summary>Moves a Run key registration of an earlier version to Task Scheduler; a failure keeps the old one.</summary>
    internal void MigrateLogon()
    {
        try { logon.MigrateLegacy(); }
        catch (Exception e) { Log("Logon registration not moved to Task Scheduler: " + e.GetType().Name + ": " + e.Message); }
    }

    internal Version BundleVersion()
    {
        var version = FileVersionInfo.GetVersionInfo(Path.Combine(InstallRoot, "bin", "kelpie.exe")).FileVersion;
        return Version.TryParse(version, out var parsed) ? parsed : throw new InvalidDataException("Installed bundle version is unavailable.");
    }

    internal async Task<CommandOutcome> ControlAsync(params string[] arguments)
    {
        return await RunAsync(Cli, arguments, TimeSpan.FromSeconds(35));
    }

    internal static async Task<CommandOutcome> RunAsync(string executable, IEnumerable<string> arguments, TimeSpan timeout, bool killOnTimeout = true)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException("Could not start the management command.");
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        using var cancellation = new CancellationTokenSource(timeout);
        try { await process.WaitForExitAsync(cancellation.Token); }
        catch (OperationCanceledException) { if (killOnTimeout) process.Kill(entireProcessTree: true); throw new TimeoutException("The operation timed out; its completion may be unknown."); }
        return new(process.ExitCode, await output, await error);
    }

    internal void OpenLogs()
    {
        Directory.CreateDirectory(LogDirectory);
        Process.Start(new ProcessStartInfo(LogDirectory) { UseShellExecute = true });
    }
    internal void Log(string text)
    {
        try { File.AppendAllText(Path.Combine(UserDirectory, "management.log"), DateTimeOffset.Now.ToString("O") + " " + text + Environment.NewLine); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Trace.TraceError("Management log failed: {0}", ex.GetType().Name); }
    }
    internal void Report(Exception ex)
    {
        Log(ex.GetType().Name + ": " + ex.Message);
        MessageBox.Show("操作を完了できませんでした。\n" + ex.Message + "\n管理ログ: " + UserDirectory, "KelpieMCPServer", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
internal sealed record CommandOutcome(int ExitCode, string Output, string Error);
