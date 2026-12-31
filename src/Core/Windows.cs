using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.ServiceProcess;
using System.Xml;
using Microsoft.Win32;

namespace DesktopUPsetting.Core
{
    /// <summary>Reads / writes Windows StartupApproved records (the same store Task Manager uses).</summary>
    public static class Approved
    {
        public static bool Locate(ItemKind kind, out string hive, out string subKey)
        {
            hive = "";
            subKey = "";
            switch (kind)
            {
                case ItemKind.UserRun:
                    hive = "HKCU";
                    subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
                    return true;
                case ItemKind.MachineRun:
                    hive = "HKLM";
                    subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
                    return true;
                case ItemKind.MachineRun32:
                    hive = "HKLM";
                    subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
                    return true;
                case ItemKind.UserStartupFolder:
                    hive = "HKCU";
                    subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
                    return true;
                case ItemKind.CommonStartupFolder:
                    hive = "HKLM";
                    subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
                    return true;
            }
            return false;
        }

        public static bool TryRead(string hive, string subKey, string valueName, out byte[] data)
        {
            data = null;
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase(hive, "64", false))
                using (RegistryKey key = baseKey.OpenSubKey(subKey, false))
                {
                    if (key == null) return false;
                    object v = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (v == null) return false;
                    data = v as byte[];
                    if (data == null)
                    {
                        string s = v as string;
                        if (s == null) return false;
                        data = System.Text.Encoding.Default.GetBytes(s);
                    }
                    return true;
                }
            }
            catch { return false; }
        }

        public static bool IsEnabled(byte[] data)
        {
            if (data == null || data.Length == 0) return true;
            byte b = data[0];
            return b == 0x02 || b == 0x00 || b == 0x01;
        }

        public static void SetState(string hive, string subKey, string valueName, bool enabled)
        {
            using (RegistryKey baseKey = Reg.OpenBase(hive, "64", true))
            using (RegistryKey key = baseKey.CreateSubKey(subKey))
            {
                byte[] data = null;
                object cur = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                byte[] curBytes = cur as byte[];
                if (curBytes != null && curBytes.Length >= 12) data = (byte[])curBytes.Clone();
                else
                {
                    data = new byte[12];
                    if (enabled) data[0] = 0x02; else data[0] = 0x03;
                }
                if (enabled) data[0] = 0x02; else
                {
                    data[0] = 0x03;
                    // keep the rest zeroed: Windows accepts a zero FILETIME
                    for (int i = 1; i < 4; i++) data[i] = 0;
                }
                if (!enabled)
                {
                    // Windows stores the disable time as FILETIME after the 4-byte header
                    byte[] ft = BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc());
                    if (data.Length < 12) { byte[] n = new byte[12]; Array.Copy(data, n, data.Length); data = n; }
                    Array.Copy(ft, 0, data, 4, 8);
                }
                key.SetValue(valueName, data, RegistryValueKind.Binary);
            }
        }

        public static void WriteRaw(string hive, string subKey, string valueName, byte[] data)
        {
            using (RegistryKey baseKey = Reg.OpenBase(hive, "64", true))
            using (RegistryKey key = baseKey.CreateSubKey(subKey))
            {
                key.SetValue(valueName, data, RegistryValueKind.Binary);
            }
        }

        public static void DeleteValue(string hive, string subKey, string valueName)
        {
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase(hive, "64", true))
                using (RegistryKey key = baseKey.OpenSubKey(subKey, true))
                {
                    if (key != null) key.DeleteValue(valueName, false);
                }
            }
            catch { }
        }
    }

    public static class ShortcutManager
    {
        public static string UserStartupFolder
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.Startup); }
        }

        public static string CommonStartupFolder
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup); }
        }

        public static bool ReadShortcut(string lnkPath, out string target, out string args, out string workdir, out string description)
        {
            target = "";
            args = "";
            workdir = "";
            description = "";
            object sh = null;
            object sc = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return false;
                sh = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
                Type sct = sc.GetType();
                target = Convert.ToString(sct.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null));
                args = Convert.ToString(sct.InvokeMember("Arguments", BindingFlags.GetProperty, null, sc, null));
                workdir = Convert.ToString(sct.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, sc, null));
                description = Convert.ToString(sct.InvokeMember("Description", BindingFlags.GetProperty, null, sc, null));
                return true;
            }
            catch { return false; }
            finally
            {
                Release(sc);
                Release(sh);
            }
        }

        public static bool CreateShortcut(string lnkPath, string target, string args, string workdir, string description, out string error)
        {
            error = "";
            object sh = null;
            object sc = null;
            try
            {
                string dir = Path.GetDirectoryName(lnkPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) { error = "WScript.Shell \u4E0D\u53EF\u7528"; return false; }
                sh = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
                Type sct = sc.GetType();
                sct.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target ?? "" });
                sct.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args ?? "" });
                sct.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workdir ?? "" });
                sct.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description ?? "" });
                sct.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                Release(sc);
                Release(sh);
            }
        }

        private static void Release(object o)
        {
            if (o != null)
            {
                try { Marshal.FinalReleaseComObject(o); } catch { }
            }
        }
    }

    public class TaskEntry
    {
        public string Path = "";
        public string Name = "";
        public bool Enabled = true;
        public bool IsSystem = false;
        public string TriggerSummary = "";
        public string Command = "";
        public string Arguments = "";
        public string WorkingDirectory = "";
        public string UserId = "";
        public string RunLevel = "";
        public string Author = "";
        public string Description = "";
        public string Xml = "";
        public int TaskMode = 0;
    }

    public class TaskSpec
    {
        public string Name = "";
        public string Executable = "";
        public string Arguments = "";
        public string WorkingDirectory = "";
        public string Description = "";
        public int Mode = 0; // 0 login least, 1 login highest, 2 boot SYSTEM
        public int DelaySeconds = 0;
    }

    public static class TaskManager
    {
        private const string Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        private static dynamic Connect()
        {
            Type t = Type.GetTypeFromProgID("Schedule.Service");
            if (t == null) throw new Exception("\u65E0\u6CD5\u521B\u5EFA\u8BA1\u5212\u4EFB\u52A1\u670D\u52A1 COM \u5BF9\u8C61");
            dynamic svc = Activator.CreateInstance(t);
            svc.Connect();
            return svc;
        }

        private static void Release(object o)
        {
            if (o != null)
            {
                try { Marshal.FinalReleaseComObject(o); } catch { }
            }
        }

        private static void SplitPath(string taskPath, out string folderPath, out string name)
        {
            string p = taskPath.StartsWith("\\") ? taskPath : "\\" + taskPath;
            int idx = p.LastIndexOf('\\');
            name = p.Substring(idx + 1);
            folderPath = idx <= 0 ? "\\" : p.Substring(0, idx);
        }

        public static List<TaskEntry> Scan(bool includeMicrosoft)
        {
            List<TaskEntry> list = new List<TaskEntry>();
            dynamic svc = Connect();
            try
            {
                dynamic root = svc.GetFolder("\\");
                try { Walk(root, includeMicrosoft, list); }
                finally { Release(root); }
            }
            finally { Release(svc); }
            return list;
        }

        private static void Walk(dynamic folder, bool includeMicrosoft, List<TaskEntry> list)
        {
            dynamic tasks = null;
            try
            {
                tasks = folder.GetTasks(1);
                int n = Convert.ToInt32(tasks.Count);
                for (int i = 1; i <= n; i++)
                {
                    dynamic task = null;
                    try
                    {
                        task = tasks.Item(i);
                        TaskEntry e = ParseTask(task);
                        if (e != null && (includeMicrosoft || !e.IsSystem)) list.Add(e);
                    }
                    catch { }
                    finally { Release(task); }
                }
            }
            catch { }
            finally { Release(tasks); }

            dynamic folders = null;
            try
            {
                folders = folder.GetFolders(0);
                int fn = Convert.ToInt32(folders.Count);
                for (int j = 1; j <= fn; j++)
                {
                    dynamic sub = null;
                    try
                    {
                        sub = folders.Item(j);
                        Walk(sub, includeMicrosoft, list);
                    }
                    catch { }
                    finally { Release(sub); }
                }
            }
            catch { }
            finally { Release(folders); }
        }

        private static TaskEntry ParseTask(dynamic task)
        {
            string xml = Convert.ToString(task.Xml);
            if (string.IsNullOrEmpty(xml)) return null;
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(xml);
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("t", Ns);

            string triggerSummary = "";
            bool hasLogon = false, hasBoot = false;
            XmlNodeList triggers = doc.SelectNodes("//t:Triggers/*", ns);
            if (triggers != null)
            {
                foreach (XmlNode tn in triggers)
                {
                    string ln = tn.LocalName;
                    if (ln == "LogonTrigger") hasLogon = true;
                    else if (ln == "BootTrigger") hasBoot = true;
                }
            }
            if (!hasLogon && !hasBoot) return null;
            if (hasLogon && hasBoot) triggerSummary = "\u767B\u5F55 + \u5F00\u673A\u89E6\u53D1";
            else if (hasLogon) triggerSummary = "\u767B\u5F55\u65F6\u89E6\u53D1";
            else triggerSummary = "\u5F00\u673A\u65F6\u89E6\u53D1";

            TaskEntry e = new TaskEntry();
            e.Path = Convert.ToString(task.Path);
            e.Name = Convert.ToString(task.Name);
            e.Enabled = Convert.ToBoolean(task.Enabled);
            e.Xml = xml;
            e.TriggerSummary = triggerSummary;
            e.IsSystem = e.Path.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase);
            e.Author = Text(doc, "//t:RegistrationInfo/t:Author", ns);
            e.Description = Text(doc, "//t:RegistrationInfo/t:Description", ns);

            XmlNode exec = doc.SelectSingleNode("//t:Actions/t:Exec", ns);
            if (exec != null)
            {
                e.Command = CommandLineUtil.Expand(Text(exec, "t:Command", ns));
                e.Arguments = Text(exec, "t:Arguments", ns);
                e.WorkingDirectory = CommandLineUtil.Expand(Text(exec, "t:WorkingDirectory", ns));
            }

            e.UserId = Text(doc, "//t:Principals/t:Principal/t:UserId", ns);
            string groupId = Text(doc, "//t:Principals/t:Principal/t:GroupId", ns);
            if (string.IsNullOrEmpty(e.UserId) && !string.IsNullOrEmpty(groupId)) e.UserId = groupId;
            e.RunLevel = Text(doc, "//t:Principals/t:Principal/t:RunLevel", ns);
            string logonType = Text(doc, "//t:Principals/t:Principal/t:LogonType", ns);
            bool isSystemAccount = string.Equals(e.UserId, "S-1-5-18", StringComparison.OrdinalIgnoreCase)
                || string.Equals(logonType, "ServiceAccount", StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(e.Author) && e.IsSystem) e.Author = "Microsoft";
            if (hasBoot || (isSystemAccount && !hasLogon)) e.TaskMode = 2;
            else if (string.Equals(e.RunLevel, "HighestAvailable", StringComparison.OrdinalIgnoreCase)) e.TaskMode = 1;
            else e.TaskMode = 0;
            return e;
        }

        private static string Text(XmlNode parent, string xpath, XmlNamespaceManager ns)
        {
            XmlNode n = parent.SelectSingleNode(xpath, ns);
            return n == null ? "" : (n.InnerText ?? "").Trim();
        }

        public static string GetXml(string taskPath)
        {
            dynamic svc = Connect();
            try
            {
                string folderPath, name;
                SplitPath(taskPath, out folderPath, out name);
                dynamic folder = svc.GetFolder(folderPath);
                try
                {
                    dynamic task = folder.GetTask(name);
                    try { return Convert.ToString(task.Xml); }
                    finally { Release(task); }
                }
                finally { Release(folder); }
            }
            finally { Release(svc); }
        }

        public static bool Exists(string taskPath)
        {
            dynamic svc = null;
            dynamic folder = null;
            dynamic task = null;
            try
            {
                svc = Connect();
                string folderPath, name;
                SplitPath(taskPath, out folderPath, out name);
                folder = svc.GetFolder(folderPath);
                task = folder.GetTask(name);
                return task != null;
            }
            catch { return false; }
            finally
            {
                Release(task);
                Release(folder);
                Release(svc);
            }
        }

        public static void SetEnabled(string taskPath, bool enabled)
        {
            dynamic svc = Connect();
            try
            {
                string folderPath, name;
                SplitPath(taskPath, out folderPath, out name);
                dynamic folder = svc.GetFolder(folderPath);
                try
                {
                    dynamic task = folder.GetTask(name);
                    try { task.Enabled = enabled; }
                    finally { Release(task); }
                }
                finally { Release(folder); }
            }
            finally { Release(svc); }
        }

        public static void Delete(string taskPath)
        {
            dynamic svc = Connect();
            try
            {
                string folderPath, name;
                SplitPath(taskPath, out folderPath, out name);
                dynamic folder = svc.GetFolder(folderPath);
                try { folder.DeleteTask(name, 0); }
                finally { Release(folder); }
            }
            finally { Release(svc); }
        }

        public static void Register(string taskPath, string xml, bool systemAccount)
        {
            dynamic svc = Connect();
            try
            {
                dynamic root = svc.GetFolder("\\");
                try
                {
                    int logonType = systemAccount ? 5 : 3; // TASK_LOGON_SERVICE_ACCOUNT / TASK_LOGON_INTERACTIVE_TOKEN
                    dynamic task = root.RegisterTask(taskPath, xml, 6, null, null, logonType, null);
                    Release(task);
                }
                finally { Release(root); }
            }
            finally { Release(svc); }
        }

        public static bool IsSystemAccountXml(string xml)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.LoadXml(xml);
                XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
                ns.AddNamespace("t", Ns);
                string userId = Text(doc, "//t:Principals/t:Principal/t:UserId", ns);
                string logonType = Text(doc, "//t:Principals/t:Principal/t:LogonType", ns);
                return string.Equals(userId, "S-1-5-18", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(logonType, "ServiceAccount", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static string DelayXml(int seconds)
        {
            if (seconds <= 0) return "";
            if (seconds > 86400) seconds = 86400;
            return "<Delay>PT" + seconds + "S</Delay>";
        }

        public static string BuildXml(TaskSpec spec)
        {
            string user = WindowsIdentity.GetCurrent().Name;
            string triggerXml;
            string principalXml;
            if (spec.Mode == 2)
            {
                triggerXml = "<BootTrigger><Enabled>true</Enabled>" + DelayXml(spec.DelaySeconds) + "</BootTrigger>";
                // SYSTEM tasks in Task Scheduler 1.2 omit LogonType entirely
                principalXml = "<Principal id=\"Author\"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal>";
            }
            else
            {
                triggerXml = "<LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(user) + "</UserId>" + DelayXml(spec.DelaySeconds) + "</LogonTrigger>";
                string runLevel = spec.Mode == 1 ? "HighestAvailable" : "LeastPrivilege";
                principalXml = "<Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>" + runLevel + "</RunLevel></Principal>";
            }
            string desc = SecurityElement.Escape(spec.Description ?? "");
            string author = SecurityElement.Escape(AppInfo.Author);
            string command = SecurityElement.Escape(spec.Executable ?? "");
            string arguments = SecurityElement.Escape(spec.Arguments ?? "");
            string workDir = SecurityElement.Escape(spec.WorkingDirectory ?? "");
            string nl = "\r\n";
            string descLine = desc.Length > 0 ? "    <Description>" + desc + "</Description>" + nl : "";
            string argsLine = arguments.Length > 0 ? "      <Arguments>" + arguments + "</Arguments>" + nl : "";
            string workLine = workDir.Length > 0 ? "      <WorkingDirectory>" + workDir + "</WorkingDirectory>" + nl : "";
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>" + nl +
                "<Task version=\"1.2\" xmlns=\"" + Ns + "\">" + nl +
                "  <RegistrationInfo>" + nl +
                descLine +
                "    <Author>" + author + "</Author>" + nl +
                "  </RegistrationInfo>" + nl +
                "  <Triggers>" + triggerXml + "</Triggers>" + nl +
                "  <Principals>" + principalXml + "</Principals>" + nl +
                "  <Settings>" + nl +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" + nl +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" + nl +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" + nl +
                "    <AllowHardTerminate>true</AllowHardTerminate>" + nl +
                "    <StartWhenAvailable>false</StartWhenAvailable>" + nl +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>" + nl +
                "    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>" + nl +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>" + nl +
                "    <Enabled>true</Enabled>" + nl +
                "    <Hidden>false</Hidden>" + nl +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>" + nl +
                "    <WakeToRun>false</WakeToRun>" + nl +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>" + nl +
                "    <Priority>7</Priority>" + nl +
                "  </Settings>" + nl +
                "  <Actions Context=\"Author\">" + nl +
                "    <Exec>" + nl +
                "      <Command>" + command + "</Command>" + nl +
                argsLine +
                workLine +
                "    </Exec>" + nl +
                "  </Actions>" + nl +
                "</Task>";
        }

        public static string ModifyXmlActions(string xml, string command, string args, string workdir)
        {
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(xml);
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("t", Ns);
            XmlNode exec = doc.SelectSingleNode("//t:Actions/t:Exec", ns);
            if (exec == null) throw new Exception("\u8BE5\u4EFB\u52A1\u6CA1\u6709\u53EF\u7F16\u8F91\u7684 Exec \u64CD\u4F5C");
            SetChild(exec, "Command", command ?? "", ns, false);
            SetChild(exec, "Arguments", args ?? "", ns, true);
            SetChild(exec, "WorkingDirectory", workdir ?? "", ns, true);
            return doc.OuterXml;
        }

        private static void SetChild(XmlNode parent, string localName, string value, XmlNamespaceManager ns, bool removeWhenEmpty)
        {
            XmlNode n = parent.SelectSingleNode("t:" + localName, ns);
            if (removeWhenEmpty && string.IsNullOrEmpty(value))
            {
                if (n != null) parent.RemoveChild(n);
                return;
            }
            if (n == null)
            {
                XmlElement el = parent.OwnerDocument.CreateElement(localName, Ns);
                parent.AppendChild(el);
                n = el;
            }
            n.InnerText = value;
        }
    }

    public class ServiceInfo
    {
        public string Name = "";
        public string DisplayName = "";
        public string Description = "";
        public string ImagePath = "";
        public string ObjectName = "";
        public int Start = 3;
        public int Type = 0;
        public bool Delayed = false;
        public string[] DependOnService = new string[0];
    }

    public static class ServiceManager
    {
        private const string ServicesKey = @"SYSTEM\CurrentControlSet\Services";

        public static ServiceInfo Read(string name)
        {
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase("HKLM", "64", false))
                using (RegistryKey key = baseKey.OpenSubKey(ServicesKey + "\\" + name, false))
                {
                    if (key == null) return null;
                    ServiceInfo s = new ServiceInfo();
                    s.Name = name;
                    s.ImagePath = Convert.ToString(key.GetValue("ImagePath", ""));
                    s.Start = ToInt(key.GetValue("Start", 3));
                    s.Type = ToInt(key.GetValue("Type", 0));
                    s.Delayed = ToInt(key.GetValue("DelayedAutostart", 0)) == 1;
                    s.ObjectName = Convert.ToString(key.GetValue("ObjectName", "")) ?? "";
                    s.DisplayName = Convert.ToString(key.GetValue("DisplayName", "")) ?? "";
                    if (string.IsNullOrEmpty(s.DisplayName)) s.DisplayName = name;
                    if (s.DisplayName.StartsWith("@"))
                    {
                        try
                        {
                            using (ServiceController sc = new ServiceController(name))
                            {
                                string dn = sc.DisplayName;
                                if (!string.IsNullOrEmpty(dn)) s.DisplayName = dn;
                            }
                        }
                        catch { s.DisplayName = name; }
                    }
                    string desc = Convert.ToString(key.GetValue("Description", "")) ?? "";
                    s.Description = desc.StartsWith("@") ? "" : desc;
                    object dep = key.GetValue("DependOnService", null);
                    s.DependOnService = dep as string[] ?? new string[0];
                    return s;
                }
            }
            catch { return null; }
        }

        private static int ToInt(object o)
        {
            try { return Convert.ToInt32(o); } catch { return 0; }
        }

        public static List<ServiceInfo> Enumerate()
        {
            List<ServiceInfo> list = new List<ServiceInfo>();
            List<string> names = new List<string>();
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase("HKLM", "64", false))
                using (RegistryKey key = baseKey.OpenSubKey(ServicesKey, false))
                {
                    if (key == null) return list;
                    names.AddRange(key.GetSubKeyNames());
                }
            }
            catch { return list; }
            foreach (string n in names)
            {
                ServiceInfo s = Read(n);
                if (s == null) continue;
                if ((s.Type & 0x30) == 0) continue; // only Win32 own/share process services, not drivers
                if (s.Start < 2) continue;
                list.Add(s);
            }
            return list;
        }

        public static bool Exists(string name)
        {
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase("HKLM", "64", false))
                using (RegistryKey key = baseKey.OpenSubKey(ServicesKey + "\\" + name, false))
                {
                    return key != null;
                }
            }
            catch { return false; }
        }

        public static bool IsRunning(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    return sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending;
                }
            }
            catch { return false; }
        }

        public static bool Stop(string name, int timeoutMs)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status == ServiceControllerStatus.Stopped) return true;
                    if (sc.Status != ServiceControllerStatus.StopPending) sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromMilliseconds(timeoutMs));
                    return true;
                }
            }
            catch { return false; }
        }

        public static bool Start(string name, int timeoutMs)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status == ServiceControllerStatus.Running) return true;
                    if (sc.Status != ServiceControllerStatus.StartPending) sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromMilliseconds(timeoutMs));
                    return true;
                }
            }
            catch { return false; }
        }

        public static bool ApplyStart(string name, int start, bool delayed, out string error)
        {
            error = "";
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase("HKLM", "64", true))
                using (RegistryKey key = baseKey.OpenSubKey(ServicesKey + "\\" + name, true))
                {
                    if (key == null) { error = "\u670D\u52A1\u4E0D\u5B58\u5728"; return false; }
                    key.SetValue("Start", start, RegistryValueKind.DWord);
                    if (start == 2) key.SetValue("DelayedAutostart", delayed ? 1 : 0, RegistryValueKind.DWord);
                    else { try { key.DeleteValue("DelayedAutostart", false); } catch { } }
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static bool ApplyDelayFlag(string name, bool delayed)
        {
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase("HKLM", "64", true))
                using (RegistryKey key = baseKey.OpenSubKey(ServicesKey + "\\" + name, true))
                {
                    if (key == null) return false;
                    key.SetValue("DelayedAutostart", delayed ? 1 : 0, RegistryValueKind.DWord);
                    return true;
                }
            }
            catch { return false; }
        }

        private static string ScExe
        {
            get { return Path.Combine(Environment.SystemDirectory, "sc.exe"); }
        }

        private static string StartScName(int start)
        {
            if (start == 2) return "auto";
            if (start == 4) return "disabled";
            return "demand";
        }

        public static bool Delete(string name, out string error)
        {
            error = "";
            string output;
            int code = Proc.Run(ScExe, "delete " + Proc.QuoteArg(name), 20000, out output);
            if (code != 0) { error = "sc delete \u5931\u8D25 (" + code + "): " + output; return false; }
            return true;
        }

        /// <summary>Create a new service through sc.exe, then apply delayed-auto flag if needed.</summary>
        public static bool CreateService(string name, string imagePath, int start, bool delayed, string displayName, string description, string objectName, string[] depend, out string error)
        {
            error = "";
            string args = "create " + Proc.QuoteArg(name)
                + " binPath= " + Proc.QuoteArg(imagePath)
                + " start= " + StartScName(start);
            if (!string.IsNullOrEmpty(displayName)) args += " DisplayName= " + Proc.QuoteArg(displayName);
            if (!string.IsNullOrEmpty(objectName)) args += " obj= " + Proc.QuoteArg(objectName);
            if (depend != null && depend.Length > 0) args += " depend= " + Proc.QuoteArg(string.Join("/", depend));
            string output;
            int code = Proc.Run(ScExe, args, 20000, out output);
            if (code != 0) { error = "sc create \u5931\u8D25 (" + code + "): " + output; return false; }
            if (!string.IsNullOrEmpty(description))
            {
                string out2;
                Proc.Run(ScExe, "description " + Proc.QuoteArg(name) + " " + Proc.QuoteArg(description), 15000, out out2);
            }
            if (start == 2 && delayed) ApplyDelayFlag(name, true);
            return true;
        }

        public static bool RestoreExisting(string name, string imagePath, int start, bool delayed, string displayName, string description, string objectName, string[] depend, out string error)
        {
            error = "";
            try
            {
                using (RegistryKey baseKey = Reg.OpenBase("HKLM", "64", true))
                using (RegistryKey key = baseKey.OpenSubKey(ServicesKey + "\\" + name, true))
                {
                    if (key == null) { error = "\u670D\u52A1\u5DF2\u4E0D\u5B58\u5728"; return false; }
                    if (imagePath != null) key.SetValue("ImagePath", imagePath, RegistryValueKind.ExpandString);
                    key.SetValue("Start", start, RegistryValueKind.DWord);
                    if (start == 2) key.SetValue("DelayedAutostart", delayed ? 1 : 0, RegistryValueKind.DWord);
                    else { try { key.DeleteValue("DelayedAutostart", false); } catch { } }
                    if (!string.IsNullOrEmpty(displayName)) key.SetValue("DisplayName", displayName, RegistryValueKind.String);
                    if (description != null)
                    {
                        if (description.Length > 0) key.SetValue("Description", description, RegistryValueKind.String);
                        else { try { key.DeleteValue("Description", false); } catch { } }
                    }
                    if (objectName != null && objectName.Length > 0) key.SetValue("ObjectName", objectName, RegistryValueKind.String);
                    if (depend != null)
                    {
                        if (depend.Length > 0) key.SetValue("DependOnService", depend, RegistryValueKind.MultiString);
                        else { try { key.DeleteValue("DependOnService", false); } catch { } }
                    }
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static bool RecreateFromBackup(ItemBackup b, out string error)
        {
            string objectName = string.IsNullOrEmpty(b.SvcObjectName) ? "LocalSystem" : b.SvcObjectName;
            bool ok = CreateService(b.ServiceName, b.SvcImagePath, b.SvcStart, b.SvcDelayed, b.SvcDisplayName, b.SvcDescription, objectName, b.SvcDepend, out error);
            if (ok && b.SvcStart == 2 && b.SvcDelayed) ApplyDelayFlag(b.ServiceName, true);
            return ok;
        }
    }
}
