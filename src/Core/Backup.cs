using System;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace DesktopUPsetting.Core
{
    public class ItemBackup
    {
        public string BackupId = "";
        public string Time = "";
        public string Reason = "";
        public string ItemId = "";
        public string Name = "";
        public string Kind = "";
        public string CommandLine = "";
        public string WorkingDirectory = "";
        public string Description = "";
        // Registry Run
        public string Hive = "";
        public string SubKey = "";
        public string RegistryView = "64";
        public string ValueName = "";
        public string ValueKind = "";
        public string ValueData = "";
        // StartupApproved
        public bool HasApproved = false;
        public string ApprovedHive = "";
        public string ApprovedSubKey = "";
        public string ApprovedKind = "";
        public string ApprovedData = "";
        // Startup folder
        public string FilePath = "";
        public string LinkFile = "";
        // Scheduled task
        public string TaskPath = "";
        public string TaskXml = "";
        public bool TaskExists = false;
        // Service
        public string ServiceName = "";
        public bool ServiceExists = false;
        public string SvcImagePath = "";
        public int SvcStart = 3;
        public bool SvcDelayed = false;
        public string SvcDisplayName = "";
        public string SvcDescription = "";
        public string SvcObjectName = "";
        public string[] SvcDepend = new string[0];
        public bool SvcWasRunning = false;
    }

    public static class BackupManager
    {
        public static string DirOf(string backupId)
        {
            return Path.Combine(AppPaths.BackupsDir, backupId);
        }

        private static string NewId()
        {
            return DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        public static ItemBackup Capture(StartupItem item, string reason)
        {
            AppPaths.EnsureDirs();
            ItemBackup b = new ItemBackup();
            b.BackupId = NewId();
            b.Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            b.Reason = reason ?? "";
            b.ItemId = item.Id;
            b.Name = item.Name;
            b.Kind = ((int)item.Kind).ToString();
            b.CommandLine = item.CommandLine ?? "";
            b.WorkingDirectory = item.WorkingDirectory ?? "";
            b.Description = item.Description ?? "";

            switch (item.Kind)
            {
                case ItemKind.UserRun:
                case ItemKind.MachineRun:
                case ItemKind.MachineRun32:
                    CaptureRun(item, b);
                    break;
                case ItemKind.UserStartupFolder:
                case ItemKind.CommonStartupFolder:
                    CaptureFolder(item, b);
                    break;
                case ItemKind.ScheduledTask:
                    CaptureTask(item, b);
                    break;
                case ItemKind.Service:
                    CaptureService(item, b);
                    break;
            }

            string dir = DirOf(b.BackupId);
            Directory.CreateDirectory(dir);
            Save(b);
            return b;
        }

        public static void Save(ItemBackup b)
        {
            string dir = DirOf(b.BackupId);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "backup.json"), Json.Serialize(b), new UTF8Encoding(false));
        }

        public static ItemBackup Load(string backupId)
        {
            if (string.IsNullOrEmpty(backupId)) return null;
            try
            {
                string file = Path.Combine(DirOf(backupId), "backup.json");
                if (!File.Exists(file)) return null;
                return Json.Deserialize<ItemBackup>(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                Logger.Error("LoadBackup " + backupId + " failed: " + ex.Message);
                return null;
            }
        }

        private static void CaptureRun(StartupItem item, ItemBackup b)
        {
            b.Hive = item.Hive;
            b.SubKey = item.SubKey;
            b.RegistryView = item.RegistryView;
            b.ValueName = item.ValueName;
            using (RegistryKey baseKey = Reg.OpenBase(item.Hive, item.RegistryView, false))
            using (RegistryKey key = baseKey.OpenSubKey(item.SubKey, false))
            {
                if (key == null) throw new Exception("\u6CE8\u518C\u8868\u542F\u52A8\u9879\u6240\u5728\u952E\u4E0D\u5B58\u5728");
                object val = key.GetValue(item.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (val == null) throw new Exception("\u6CE8\u518C\u8868\u542F\u52A8\u9879\u4E0D\u5B58\u5728");
                RegistryValueKind kind = key.GetValueKind(item.ValueName);
                b.ValueKind = ((int)kind).ToString();
                b.ValueData = RegValueCodec.Encode(val, kind);
            }
            string ah, asub;
            if (Approved.Locate(item.Kind, out ah, out asub))
            {
                byte[] data;
                if (Approved.TryRead(ah, asub, item.ValueName, out data))
                {
                    b.HasApproved = true;
                    b.ApprovedHive = ah;
                    b.ApprovedSubKey = asub;
                    b.ApprovedKind = ((int)RegistryValueKind.Binary).ToString();
                    b.ApprovedData = Convert.ToBase64String(data);
                }
            }
        }

        private static void CaptureFolder(StartupItem item, ItemBackup b)
        {
            b.FilePath = item.FilePath;
            if (!File.Exists(item.FilePath)) throw new Exception("\u542F\u52A8\u6587\u4EF6\u5939\u4E2D\u7684\u5FEB\u6377\u65B9\u5F0F\u4E0D\u5B58\u5728");
            string dir = DirOf(b.BackupId);
            Directory.CreateDirectory(dir);
            b.LinkFile = "link.lnk";
            File.Copy(item.FilePath, Path.Combine(dir, b.LinkFile), true);
            string ah, asub;
            if (Approved.Locate(item.Kind, out ah, out asub))
            {
                byte[] data;
                string leaf = Path.GetFileName(item.FilePath);
                if (Approved.TryRead(ah, asub, leaf, out data))
                {
                    b.HasApproved = true;
                    b.ApprovedHive = ah;
                    b.ApprovedSubKey = asub;
                    b.ApprovedKind = ((int)RegistryValueKind.Binary).ToString();
                    b.ApprovedData = Convert.ToBase64String(data);
                }
            }
        }

        private static void CaptureTask(StartupItem item, ItemBackup b)
        {
            b.TaskPath = item.TaskPath;
            string xml = "";
            try { xml = TaskManager.GetXml(item.TaskPath); } catch { xml = ""; }
            if (string.IsNullOrEmpty(xml)) xml = item.TaskXml ?? "";
            if (string.IsNullOrEmpty(xml)) throw new Exception("\u65E0\u6CD5\u8BFB\u53D6\u8BA1\u5212\u4EFB\u52A1\u5B9A\u4E49 XML");
            b.TaskXml = xml;
            b.TaskExists = true;
        }

        private static void CaptureService(StartupItem item, ItemBackup b)
        {
            b.ServiceName = item.ServiceName;
            ServiceInfo s = ServiceManager.Read(item.ServiceName);
            if (s == null) throw new Exception("\u670D\u52A1\u4E0D\u5B58\u5728");
            b.ServiceExists = true;
            b.SvcImagePath = s.ImagePath;
            b.SvcStart = s.Start;
            b.SvcDelayed = s.Delayed;
            b.SvcDisplayName = s.DisplayName;
            b.SvcDescription = s.Description;
            b.SvcObjectName = s.ObjectName;
            b.SvcDepend = s.DependOnService ?? new string[0];
            b.SvcWasRunning = ServiceManager.IsRunning(item.ServiceName);
        }
    }
}
