using System.Xml.Linq;

namespace PcMeters.Core.Startup;

/// <summary>
/// A Task Scheduler definition for "run at logon, after a delay". The defaults that would hurt a
/// laptop tray app (AC power only, killed after 3 days, below-normal priority) are overridden.
/// </summary>
public static class StartupTaskXml
{
    public static string Build(string userId_, string exePath_, int delaySeconds_)
    {
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        var task = new XElement(ns + "Task", new XAttribute("version", "1.2"),
            new XElement(ns + "Triggers",
                new XElement(ns + "LogonTrigger",
                    new XElement(ns + "Enabled", true),
                    new XElement(ns + "UserId", userId_),
                    new XElement(ns + "Delay", $"PT{delaySeconds_}S"))),
            new XElement(ns + "Principals",
                new XElement(ns + "Principal", new XAttribute("id", "Author"),
                    new XElement(ns + "UserId", userId_),
                    new XElement(ns + "LogonType", "InteractiveToken"),
                    new XElement(ns + "RunLevel", "LeastPrivilege"))),
            new XElement(ns + "Settings",
                new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
                new XElement(ns + "DisallowStartIfOnBatteries", false),
                new XElement(ns + "StopIfGoingOnBatteries", false),
                new XElement(ns + "ExecutionTimeLimit", "PT0S"),
                new XElement(ns + "Priority", 5)),
            new XElement(ns + "Actions", new XAttribute("Context", "Author"),
                new XElement(ns + "Exec",
                    new XElement(ns + "Command", exePath_))));

        return task.ToString();
    }
}
