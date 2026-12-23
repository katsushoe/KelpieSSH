using System.Security.Principal;
using KelpieSSH.Application.Management;

namespace KelpieMCPTray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // The MSI calls these and waits for them: AUTOSTART=1 registers this installation at logon, AUTOSTART=0 and
        // uninstall remove it. They never show a window, so a failure cannot stall a silent installation.
        if (args.Contains("--register-logon")) { Environment.ExitCode = RunLogonCommand(args, enabled: true); return; }
        if (args.Contains("--unregister-logon")) { Environment.ExitCode = RunLogonCommand(args, enabled: false); return; }

        ApplicationConfiguration.Initialize();
        var root = InstallRootArgument(args);
        var environment = new TrayEnvironment(root);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => environment.Report(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => environment.Log("Unhandled: " + (e.ExceptionObject as Exception)?.GetType().Name);
        TaskScheduler.UnobservedTaskException += (_, e) => { environment.Log("Unobserved: " + e.Exception.GetType().Name); e.SetObserved(); };
        try
        {
            if (args.Contains("--install-update") || args.Contains("--install-update-elevated"))
            {
                using var context = new UpdateContext(environment, args);
                Application.Run(context);
                return;
            }
            if (args.Contains("--render-settings"))
            {
                using var form = new SettingsForm(environment, TrayPreferences.Load(environment.PreferencesPath));
                form.CreateControl();
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-20000, -20000);
                form.Show();
                using var image = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(image, new Rectangle(0, 0, form.Width, form.Height));
                image.Save(Argument(args, "--render-settings") ?? throw new ArgumentException("Image path missing."));
                form.Close();
                return;
            }
            using var user = WindowsIdentity.GetCurrent();
            var instanceName = "Local\\KelpieMCPTray-" + user.User!.Value;
            using var settingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + "-Settings");
            using var mutex = new Mutex(true, instanceName, out var first);
            if (!first)
            {
                if (args.Contains("--settings")) settingsSignal.Set();
                return;
            }

            environment.MigrateLogon();
            using var tray = new TrayContext(environment, settingsSignal, args.Contains("--settings"),
                args.Contains("--skip-update"), args.Contains("--skip-server"));
            Application.Run(tray);
        }
        catch (Exception ex) { environment.Report(ex); Environment.ExitCode = 1; }
    }

    private static string InstallRootArgument(string[] args) =>
        Argument(args, "--install-root") ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));

    private static int RunLogonCommand(string[] args, bool enabled)
    {
        TrayEnvironment environment;
        try { environment = new TrayEnvironment(InstallRootArgument(args)); }
        catch (Exception e)
        {
            // Without the per-user folder there is no management log; leave a trace and report through the exit code.
            System.Diagnostics.Trace.TraceError("Logon command could not prepare the tray environment: {0}", e.GetType().Name);
            return 1;
        }

        try
        {
            ApplyLogon(environment, enabled);
            return 0;
        }
        catch (Exception e)
        {
            environment.Log((enabled ? "Logon registration" : "Logon removal") + " failed: " + e.GetType().Name + ": " + e.Message);
            return 1;
        }
    }

    private static void ApplyLogon(TrayEnvironment environment, bool enabled)
    {
        environment.SetLogon(enabled);
        // Keep tray.json in step so the settings window shows the same state; a damaged file must not undo the registration.
        try
        {
            var preferences = TrayPreferences.Load(environment.PreferencesPath);
            if (preferences.StartAtLogon != enabled) (preferences with { StartAtLogon = enabled }).Save(environment.PreferencesPath);
        }
        catch (Exception e) { environment.Log("Logon preference not saved: " + e.GetType().Name); }
    }

    internal static string? Argument(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
