namespace KelpieSSH.Application.Management;

/// <summary>Accesses the scheduled task of one installation and user.</summary>
public interface ITrayLogonTaskStore
{
    /// <summary>Returns the registered definition, or null when the task does not exist.</summary>
    string? Read();
    /// <summary>Creates or replaces the task.</summary>
    void Register(string xml);
    /// <summary>Deletes the task.</summary>
    void Delete();
}

/// <summary>Accesses the Run key value that earlier versions registered.</summary>
public interface ITrayLogonRunStore
{
    /// <summary>Returns the registered value, or null when it does not exist.</summary>
    string? Read();
    /// <summary>Reports whether the user turned the entry off in Windows startup settings.</summary>
    bool IsTurnedOff();
    /// <summary>Deletes the value.</summary>
    void Delete();
}

/// <summary>Registers the tray at logon with Task Scheduler and takes over the earlier Run key registration.</summary>
public sealed class TrayLogonRegistration
{
    private readonly TrayLogonTask _task;
    private readonly ITrayLogonTaskStore _tasks;
    private readonly ITrayLogonRunStore _run;
    private readonly Action<string> _log;

    /// <summary>Creates the registration over the supplied stores.</summary>
    public TrayLogonRegistration(TrayLogonTask task, ITrayLogonTaskStore tasks, ITrayLogonRunStore run, Action<string> log)
    {
        _task = task;
        _tasks = tasks;
        _run = run;
        _log = log;
    }

    /// <summary>Reports whether this installation's tray starts at logon, by either method.</summary>
    public bool IsRegistered() => _task.IsActive(_tasks.Read()) || IsLegacyActive();

    /// <summary>Registers or removes this installation's tray at logon.</summary>
    public void Set(bool enabled)
    {
        if (enabled) Enable();
        else Disable();
    }

    /// <summary>Replaces an active Run key registration with the task. An entry the user turned off stays as it is.</summary>
    public void MigrateLegacy()
    {
        if (!IsLegacyActive()) return;
        Enable();
        _log("Logon registration moved from the Run key to Task Scheduler.");
    }

    private void Enable()
    {
        if (!_task.IsActive(_tasks.Read())) _tasks.Register(_task.BuildXml());
        // Remove the old entry only after the task exists, so a failure never leaves the tray without a logon start.
        if (IsLegacyOwn(_run.Read())) _run.Delete();
    }

    private void Disable()
    {
        var task = _tasks.Read();
        var legacy = _run.Read();
        if (task is null && legacy is null) { _log("Logon registration not present."); return; }

        if (_task.IsOwn(task)) { _tasks.Delete(); _log("Logon task removed."); }
        else if (task is not null) _log("Logon task kept: it does not start this installation. Expected=" + _task.LegacyRunValue);

        if (IsLegacyOwn(legacy)) { _run.Delete(); _log("Logon Run key entry removed."); }
        else if (legacy is not null) _log("Logon Run key entry kept: value differs from this installation. Expected=" + _task.LegacyRunValue + " Actual=" + legacy);
    }

    private bool IsLegacyActive() => IsLegacyOwn(_run.Read()) && !_run.IsTurnedOff();

    private bool IsLegacyOwn(string? value) => string.Equals(value, _task.LegacyRunValue, StringComparison.Ordinal);
}
