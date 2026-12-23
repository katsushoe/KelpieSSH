using System.Xml;
using System.Xml.Linq;

namespace KelpieSSH.Application.Management;

/// <summary>Defines the Task Scheduler entry that starts one installation's tray when its user signs in.</summary>
public sealed class TrayLogonTask
{
    private static readonly XNamespace Schema = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private readonly string _installRoot;
    private readonly string _userSid;

    /// <summary>Creates the definition for an installation and the user that owns the entry.</summary>
    public TrayLogonTask(string installRoot, string userSid)
    {
        _installRoot = ManagementPaths.NormalizeInstallRoot(installRoot);
        _userSid = userSid;
    }

    /// <summary>Gets the task name. Task names are machine-wide, so the user is part of the name.</summary>
    public string Name => "KelpieMCPTray-" + ManagementPaths.Identity(_installRoot) + "-" + _userSid;

    /// <summary>Gets the tray executable of this installation.</summary>
    public string Command => Path.Combine(_installRoot, "bin", "KelpieMCPTray.exe");

    /// <summary>Gets the arguments passed to the tray.</summary>
    public string Arguments => "--install-root \"" + _installRoot + "\"";

    /// <summary>Gets the value that earlier versions stored in the user's Run key.</summary>
    public string LegacyRunValue => "\"" + Command + "\" " + Arguments;

    /// <summary>Gets the security descriptor: LocalSystem, Administrators and the owning user.</summary>
    public string SecurityDescriptor => "D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;" + _userSid + ")";

    /// <summary>Builds the task definition. The task runs without elevation and has no time or battery limit.</summary>
    public string BuildXml() => new XElement(Schema + "Task", new XAttribute("version", "1.2"),
        Element("RegistrationInfo", Element("Description", "Starts the KelpieSSH management tray when the user signs in.")),
        Element("Triggers", Element("LogonTrigger", Element("Enabled", "true"), Element("UserId", _userSid))),
        Element("Principals", new XElement(Schema + "Principal", new XAttribute("id", "Author"),
            Element("UserId", _userSid), Element("LogonType", "InteractiveToken"), Element("RunLevel", "LeastPrivilege"))),
        Element("Settings",
            Element("MultipleInstancesPolicy", "IgnoreNew"),
            Element("DisallowStartIfOnBatteries", "false"),
            Element("StopIfGoingOnBatteries", "false"),
            Element("Enabled", "true"),
            Element("ExecutionTimeLimit", "PT0S"),
            // The scheduler default (7) would run the tray and the server it starts below normal priority.
            Element("Priority", "5")),
        new XElement(Schema + "Actions", new XAttribute("Context", "Author"),
            Element("Exec", Element("Command", Command), Element("Arguments", Arguments),
                Element("WorkingDirectory", Path.Combine(_installRoot, "bin"))))).ToString();

    /// <summary>Reports whether a registered definition starts this installation's tray.</summary>
    public bool IsOwn(string? xml)
    {
        var exec = Parse(xml)?.Element(Schema + "Actions")?.Element(Schema + "Exec");
        return exec is not null
            && string.Equals(exec.Element(Schema + "Command")?.Value, Command, StringComparison.OrdinalIgnoreCase)
            && string.Equals(exec.Element(Schema + "Arguments")?.Value, Arguments, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reports whether a registered definition is this installation's and starts it at logon.</summary>
    public bool IsActive(string? xml)
    {
        if (!IsOwn(xml)) return false;
        var root = Parse(xml)!;
        // The scheduler omits elements that hold their default value, so a missing Enabled means enabled.
        return IsEnabled(root.Element(Schema + "Settings"))
            && root.Element(Schema + "Triggers")?.Elements(Schema + "LogonTrigger").Any(IsEnabled) == true;
    }

    private static bool IsEnabled(XElement? parent) =>
        !string.Equals(parent?.Element(Schema + "Enabled")?.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);

    private static XElement? Parse(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml)) return null;
        try { return XDocument.Parse(xml).Root; }
        catch (XmlException) { return null; }
    }

    private static XElement Element(string name, params object[] content) => new(Schema + name, content);
}
