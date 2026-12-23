using System.Runtime.InteropServices;
using KelpieSSH.Application.Management;
using Microsoft.Win32;

namespace KelpieMCPTray;

/// <summary>Task Scheduler access through its COM interface; it needs no elevation for the user's own logon task.</summary>
internal sealed class TaskSchedulerLogonStore(TrayLogonTask task) : ITrayLogonTaskStore
{
    private const int CreateOrUpdate = 6;
    private const int InteractiveToken = 3;

    public string? Read() => Use<string?>(folder =>
    {
        try { return (string)folder.GetTask(task.Name).Xml; }
        catch (FileNotFoundException) { return null; }
    });

    public void Register(string xml) => Use<object?>(folder =>
    {
        folder.RegisterTask(task.Name, xml, CreateOrUpdate, null, null, InteractiveToken, task.SecurityDescriptor);
        return null;
    });

    public void Delete() => Use<object?>(folder =>
    {
        folder.DeleteTask(task.Name, 0);
        return null;
    });

    private static T Use<T>(Func<dynamic, T> action)
    {
        var type = Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!;
        dynamic service = Activator.CreateInstance(type) ?? throw new InvalidOperationException("Task Scheduler is unavailable.");
        try
        {
            service.Connect();
            return action(service.GetFolder("\\"));
        }
        finally { Marshal.FinalReleaseComObject(service); }
    }
}

/// <summary>The current user's Run key value, used up to KelpieMCPTray 0.1.5.0.</summary>
internal sealed class RunKeyLogonStore(string name) : ITrayLogonRunStore
{
    private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    private const string ApprovedKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run";

    public string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(name) as string;
    }

    public bool IsTurnedOff()
    {
        // Task Manager and Windows Settings mark an entry as turned off with an odd first byte.
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return key?.GetValue(name) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
    }

    public void Delete()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}
