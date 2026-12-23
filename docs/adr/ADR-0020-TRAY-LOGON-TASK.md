# ADR-0020: Start the Tray at Logon with Task Scheduler

Status: requested by the user on 2026-12-23.

## Context

The tray was registered in the current user's Run key, which Explorer processes after sign-in. On 2026-12-23 `explorer.exe` crashed immediately after sign-in. Windows recorded no Run key processing for that sign-in, so the tray and KelpieMCPServer did not start.

## Decision

Register the tray as a Task Scheduler task with a logon trigger for the current user. Task Scheduler is a Windows service and does not depend on Explorer.

- The task runs in the user's interactive session without elevation. Registering and removing it needs no administrator rights. ADR-0017 is unchanged: the server remains a process of the signed-in user.
- The task name contains the installation identity and the user SID, because task names are shared by all users of the computer. Access is limited to LocalSystem, Administrators and the owning user.
- The task has no time limit, runs on battery power, uses normal priority and does not start a second instance.
- When a tray of this version starts and finds an active Run key entry of its own installation, it registers the task first and then removes the entry. If registration fails, the entry stays and the reason is written to the management log. An entry that the user turned off in Windows startup settings is left unchanged.
- Removing the registration, including MSI uninstall, removes both the task and an earlier Run key entry when they belong to this installation.

## Alternatives

- Keep the Run key and add a watchdog: rejected because the watchdog would need its own logon start.
- Register both the Run key and the task: rejected because the state shown to the user would have two sources.
- Use a Windows Service: rejected by ADR-0017.
- Call `schtasks.exe`: rejected because its output depends on the console code page; the Task Scheduler COM interface is used instead.

## Migration and compatibility

`--register-logon`, `--unregister-logon`, `AUTOSTART`, the tray menu and the settings window keep their meaning. After an upgrade, the entry moves when the tray next starts. The task appears in Task Scheduler, not in the Windows startup apps list. Before returning to KelpieMCPTray 0.1.5.0 or earlier, turn logon startup off, because those versions do not know the task.

## Validation

Tests cover the definition, state detection, registration, removal, migration, failure during migration and entries that belong to something else. The task is also registered, started and removed on Windows without elevation.
