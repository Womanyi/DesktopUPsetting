using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using Microsoft.Win32;

namespace DesktopUPsetting.Core
{
    public class OpResult
    {
        public bool Success;
        public string Message = "";
        public string RecordId = "";

        public static OpResult Ok(string message)
        {
            OpResult r = new OpResult();
            r.Success = true;
            r.Message = message;
            return r;
        }

        public static OpResult Fail(string message)
        {
            OpResult r = new OpResult();
            r.Success = false;
            r.Message = message;
            return r;
        }
    }

    public static class Store
    {
        private static readonly object Sync = new object();
        private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        // ------------------------------------------------------------------ settings
        public static AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                {
                    AppSettings s = Json.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8));
                    if (s != null) return s;
                }
            }
            catch { }
            return new AppSettings();
        }

        public static void SaveSettings(AppSettings s)
        {
            try
            {
                AppPaths.EnsureDirs();
                File.WriteAllText(AppPaths.SettingsFile, Json.Serialize(s), new UTF8Encoding(false));
            }
            catch { }
        }

        // ------------------------------------------------------------------ ledger
        public static List<LedgerRecord> LoadLedger()
        {
            List<LedgerRecord> list = new List<LedgerRecord>();
            try
            {
                if (!File.Exists(AppPaths.LedgerFile)) return list;
                foreach (string line in File.ReadAllLines(AppPaths.LedgerFile, Encoding.UTF8))
                {
                    if (line.Trim().Length == 0) continue;
                    try
                    {
                        LedgerRecord r = Json.Deserialize<LedgerRecord>(line);
                        if (r != null) list.Add(r);
                    }
                    catch { }
                }
            }
            catch { }
            return list;
        }

        private static void AppendLedger(LedgerRecord r)
        {
            AppPaths.EnsureDirs();
            File.AppendAllText(AppPaths.LedgerFile, Json.Serialize(r) + "\n", new UTF8Encoding(false));
        }

        private static void SaveLedger(List<LedgerRecord> list)
        {
            AppPaths.EnsureDirs();
            StringBuilder sb = new StringBuilder();
            foreach (LedgerRecord r in list) sb.AppendLine(Json.Serialize(r));
            File.WriteAllText(AppPaths.LedgerFile, sb.ToString(), new UTF8Encoding(false));
        }

        private static LedgerRecord Rec(string action, StartupItem item, string backupId, string detail, bool canUndo)
        {
            LedgerRecord r = new LedgerRecord();
            r.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            r.Time = Now();
            r.Action = action;
            r.ItemId = item.Id;
            r.ItemName = item.Name;
            r.KindLabel = Labels.Kind(item.Kind);
            r.Detail = detail ?? "";
            r.BackupId = backupId ?? "";
            r.CanUndo = canUndo;
            r.Undone = false;
            return r;
        }

        // ------------------------------------------------------------------ hidden records
        public static List<HiddenRecord> LoadHidden()
        {
            try
            {
                if (File.Exists(AppPaths.HiddenFile))
                {
                    List<HiddenRecord> l = Json.Deserialize<List<HiddenRecord>>(File.ReadAllText(AppPaths.HiddenFile, Encoding.UTF8));
                    if (l != null) return l;
                }
            }
            catch { }
            return new List<HiddenRecord>();
        }

        private static void SaveHiddenList(List<HiddenRecord> list)
        {
            AppPaths.EnsureDirs();
            File.WriteAllText(AppPaths.HiddenFile, Json.Serialize(list), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ stealth records (Task Manager hidden)
        public static List<StealthRecord> LoadStealth()
        {
            try
            {
                if (File.Exists(AppPaths.StealthFile))
                {
                    List<StealthRecord> l = Json.Deserialize<List<StealthRecord>>(File.ReadAllText(AppPaths.StealthFile, Encoding.UTF8));
                    if (l != null) return l;
                }
            }
            catch { }
            return new List<StealthRecord>();
        }

        private static void SaveStealthList(List<StealthRecord> list)
        {
            AppPaths.EnsureDirs();
            File.WriteAllText(AppPaths.StealthFile, Json.Serialize(list), new UTF8Encoding(false));
        }

        private static StartupItem BuildStealthItem(StealthRecord sr)
        {
            ItemBackup b = BackupManager.Load(sr.BackupId);
            StartupItem it = new StartupItem();
            it.TaskManagerHidden = true;
            it.Hidden = false;
            it.Id = sr.ItemId;
            it.Name = sr.Name;
            it.Kind = (ItemKind)int.Parse(sr.Kind);
            it.Location = "登录计划任务 " + sr.TaskPath + "（原位置：" + sr.Location + "）";
            it.ExtraInfo = sr.Location;
            it.TaskPath = sr.TaskPath;
            it.StealthTaskPath = sr.TaskPath;
            it.BackupId = sr.BackupId;
            it.User = Environment.UserName;
            string cmd = "";
            if (b != null)
            {
                cmd = b.CommandLine ?? "";
                it.Description = b.Description ?? "";
                it.WorkingDirectory = b.WorkingDirectory ?? "";
                it.FilePath = b.FilePath ?? "";
                it.ValueName = b.ValueName ?? "";
                it.Hive = b.Hive ?? "";
                it.SubKey = b.SubKey ?? "";
                it.RegistryView = b.RegistryView ?? "64";
            }
            it.CommandLine = cmd;
            string exe, args;
            CommandLineUtil.Split(cmd, out exe, out args);
            it.Executable = CommandLineUtil.NormalizeExePath(exe);
            it.Arguments = args;
            it.Enabled = TaskManager.Exists(sr.TaskPath);
            it.StateDetail = it.Enabled
                ? "任务管理器隐藏 · 已转换为登录计划任务，仍会随登录自动启动（不在任务管理器 / 设置启动应用列表中显示）"
                : "任务管理器隐藏 · 隐藏任务已被外部移除，不再自启动（可点击「取消任务管理器隐藏」恢复原启动项）";
            Scanner.FillExecutableInfo(it);
            return it;
        }

        // ------------------------------------------------------------------ listing
        public static List<StartupItem> GetActiveItems(AppSettings settings, out List<string> errors)
        {
            List<StartupItem> items = Scanner.Scan(settings, out errors);
            HashSet<string> hiddenIds = new HashSet<string>();
            foreach (HiddenRecord h in LoadHidden()) hiddenIds.Add(h.ItemId);
            if (hiddenIds.Count > 0) items.RemoveAll(delegate(StartupItem it) { return hiddenIds.Contains(it.Id); });

            // Items converted to "Task Manager hidden" live as logon tasks under \DesktopUPsetting\Hidden;
            // hide the raw task rows and present them as their original startup kind with a special state.
            List<StealthRecord> stealth = LoadStealth();
            if (stealth.Count > 0)
            {
                HashSet<string> stealthTaskIds = new HashSet<string>();
                foreach (StealthRecord sr in stealth) stealthTaskIds.Add("task|" + sr.TaskPath);
                items.RemoveAll(delegate(StartupItem it) { return stealthTaskIds.Contains(it.Id); });
                foreach (StealthRecord sr in stealth) items.Add(BuildStealthItem(sr));
            }
            items.Sort(CompareDefault);
            return items;
        }

        private static int CompareDefault(StartupItem a, StartupItem b)
        {
            int c = ((int)a.Kind).CompareTo((int)b.Kind);
            if (c != 0) return c;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }

        public static List<StartupItem> GetHiddenItems()
        {
            List<StartupItem> list = new List<StartupItem>();
            foreach (HiddenRecord h in LoadHidden())
            {
                ItemBackup b = BackupManager.Load(h.BackupId);
                StartupItem it = new StartupItem();
                it.Hidden = true;
                it.Enabled = false;
                it.BackupId = h.BackupId;
                it.HiddenAt = h.HiddenAt;
                it.Id = h.ItemId;
                it.Name = h.Name;
                it.Location = h.Location;
                it.Kind = (ItemKind)int.Parse(h.Kind);
                string cmd = "";
                if (b != null)
                {
                    cmd = b.CommandLine ?? "";
                    it.Description = b.Description ?? "";
                    it.WorkingDirectory = b.WorkingDirectory ?? "";
                    it.TaskPath = b.TaskPath ?? "";
                    it.TaskXml = b.TaskXml ?? "";
                    it.ServiceName = b.ServiceName ?? "";
                    it.ServiceStart = b.SvcStart;
                    it.ServiceDelayed = b.SvcDelayed;
                    it.FilePath = b.FilePath ?? "";
                    it.ValueName = b.ValueName ?? "";
                    it.Hive = b.Hive ?? "";
                    it.SubKey = b.SubKey ?? "";
                    it.RegistryView = b.RegistryView ?? "64";
                    if (it.Kind == ItemKind.Service && !string.IsNullOrEmpty(b.SvcImagePath)) cmd = b.SvcImagePath;
                }
                it.CommandLine = cmd;
                string exe, args;
                CommandLineUtil.Split(cmd, out exe, out args);
                it.Executable = CommandLineUtil.NormalizeExePath(exe);
                it.Arguments = args;
                if (it.Kind == ItemKind.ScheduledTask)
                {
                    it.User = "\u8BA1\u5212\u4EFB\u52A1";
                    it.StateDetail = "\u5DF2\u9690\u85CF \u00B7 \u4EFB\u52A1\u5DF2\u6CE8\u9500\uFF0CXML \u5DF2\u5907\u4EFD";
                }
                else if (it.Kind == ItemKind.Service)
                {
                    it.User = b != null ? (string.IsNullOrEmpty(b.SvcObjectName) ? "LocalSystem" : b.SvcObjectName) : "";
                    it.StateDetail = "\u5DF2\u9690\u85CF \u00B7 \u670D\u52A1\u5DF2\u505C\u6B62\u5E76\u7981\u7528";
                    it.ExtraInfo = it.ServiceName;
                }
                else
                {
                    it.User = "";
                    it.StateDetail = "\u5DF2\u9690\u85CF \u00B7 \u5DF2\u4ECE\u542F\u52A8\u5165\u53E3\u79FB\u51FA\uFF08\u53EF\u6062\u590D\uFF09";
                }
                Scanner.FillExecutableInfo(it);
                list.Add(it);
            }
            return list;
        }

        // ------------------------------------------------------------------ hide / restore
        public static OpResult Hide(StartupItem item)
        {
            lock (Sync)
            {
                try
                {
                    if (item != null && item.TaskManagerHidden) return OpResult.Fail("该项处于任务管理器隐藏状态，请先点击「取消任务管理器隐藏」恢复后再操作。");
                    AppPaths.EnsureDirs();
                    ItemBackup b = BackupManager.Capture(item, "\u9690\u85CF\u524D\u5907\u4EFD");
                    string detail = RemoveEntry(item);
                    HiddenRecord h = new HiddenRecord();
                    h.BackupId = b.BackupId;
                    h.ItemId = item.Id;
                    h.Name = item.Name;
                    h.Kind = ((int)item.Kind).ToString();
                    h.Location = item.Location;
                    h.HiddenAt = Now();
                    h.Note = detail;
                    List<HiddenRecord> hidden = LoadHidden();
                    hidden.RemoveAll(delegate(HiddenRecord x) { return x.ItemId == item.Id; });
                    hidden.Insert(0, h);
                    SaveHiddenList(hidden);
                    LedgerRecord r = Rec("\u9690\u85CF", item, b.BackupId, detail, true);
                    AppendLedger(r);
                    Logger.Info("HIDE | " + item.Kind + " | " + item.Name + " | " + detail);
                    return OpResult.Ok("\u5DF2\u9690\u85CF\u300C" + item.Name + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("HIDE failed: " + ex);
                    return OpResult.Fail("\u9690\u85CF\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        private static string RemoveEntry(StartupItem item)
        {
            switch (item.Kind)
            {
                case ItemKind.UserRun:
                case ItemKind.MachineRun:
                case ItemKind.MachineRun32:
                    {
                        using (RegistryKey baseKey = Reg.OpenBase(item.Hive, item.RegistryView, true))
                        using (RegistryKey key = baseKey.OpenSubKey(item.SubKey, true))
                        {
                            if (key != null) key.DeleteValue(item.ValueName, false);
                        }
                        string ah, asub;
                        if (Approved.Locate(item.Kind, out ah, out asub)) Approved.DeleteValue(ah, asub, item.ValueName);
                        return "\u5DF2\u4ECE\u6CE8\u518C\u8868 Run \u79FB\u51FA\uFF08\u539F\u503C\u4E0E StartupApproved \u5DF2\u5907\u4EFD\uFF09";
                    }
                case ItemKind.UserStartupFolder:
                case ItemKind.CommonStartupFolder:
                    {
                        if (File.Exists(item.FilePath)) File.Delete(item.FilePath);
                        string ah, asub;
                        if (Approved.Locate(item.Kind, out ah, out asub)) Approved.DeleteValue(ah, asub, Path.GetFileName(item.FilePath));
                        return "\u5FEB\u6377\u65B9\u5F0F\u5DF2\u79FB\u5165\u5907\u4EFD\u5E93";
                    }
                case ItemKind.ScheduledTask:
                    {
                        if (TaskManager.Exists(item.TaskPath)) TaskManager.Delete(item.TaskPath);
                        return "\u8BA1\u5212\u4EFB\u52A1\u5DF2\u6CE8\u9500\uFF08XML \u5DF2\u5907\u4EFD\uFF0C\u53EF\u539F\u6837\u6062\u590D\uFF09";
                    }
                case ItemKind.Service:
                    {
                        bool stopped = ServiceManager.Stop(item.ServiceName, 6000);
                        string err;
                        if (!ServiceManager.ApplyStart(item.ServiceName, 4, false, out err)) throw new Exception(err);
                        return stopped ? "\u670D\u52A1\u5DF2\u505C\u6B62\u5E76\u8BBE\u4E3A\u7981\u7528" : "\u670D\u52A1\u5DF2\u8BBE\u4E3A\u7981\u7528\uFF08\u505C\u6B62\u672A\u5728\u8D85\u65F6\u5185\u5B8C\u6210\uFF0C\u91CD\u542F\u540E\u751F\u6548\uFF09";
                    }
            }
            throw new Exception("\u4E0D\u652F\u6301\u7684\u542F\u52A8\u9879\u7C7B\u578B");
        }

        public static OpResult RestoreHidden(StartupItem hiddenItem)
        {
            lock (Sync)
            {
                try
                {
                    List<HiddenRecord> hidden = LoadHidden();
                    HiddenRecord rec = null;
                    foreach (HiddenRecord h in hidden) if (h.BackupId == hiddenItem.BackupId) { rec = h; break; }
                    if (rec == null) return OpResult.Fail("\u627E\u4E0D\u5230\u5BF9\u5E94\u7684\u9690\u85CF\u8BB0\u5F55\uFF08\u53EF\u80FD\u5DF2\u6062\u590D\uFF09");
                    ItemBackup b = BackupManager.Load(rec.BackupId);
                    if (b == null) return OpResult.Fail("\u5907\u4EFD\u6570\u636E\u7F3A\u5931\uFF0C\u65E0\u6CD5\u6062\u590D\uFF1A" + rec.BackupId);
                    string msg;
                    RestoreBackup(b, out msg);
                    hidden.Remove(rec);
                    SaveHiddenList(hidden);
                    StartupItem stub = new StartupItem();
                    stub.Id = b.ItemId;
                    stub.Name = b.Name;
                    stub.Kind = (ItemKind)int.Parse(b.Kind);
                    LedgerRecord r = Rec("\u6062\u590D\u9690\u85CF\u9879", stub, "", "\u5DF2\u6062\u590D\u5230\u539F\u542F\u52A8\u4F4D\u7F6E\uFF1A" + msg, false);
                    AppendLedger(r);
                    Logger.Info("RESTORE | " + b.Name + " | " + msg);
                    return OpResult.Ok("\u5DF2\u6062\u590D\u300C" + b.Name + "\u300D\uFF1A" + msg);
                }
                catch (Exception ex)
                {
                    Logger.Error("RESTORE failed: " + ex);
                    return OpResult.Fail("\u6062\u590D\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        public static void RestoreBackup(ItemBackup b, out string message)
        {
            ItemKind kind = (ItemKind)int.Parse(b.Kind);
            switch (kind)
            {
                case ItemKind.UserRun:
                case ItemKind.MachineRun:
                case ItemKind.MachineRun32:
                    {
                        using (RegistryKey baseKey = Reg.OpenBase(b.Hive, b.RegistryView, true))
                        using (RegistryKey key = baseKey.CreateSubKey(b.SubKey))
                        {
                            RegistryValueKind vk = (RegistryValueKind)int.Parse(b.ValueKind);
                            key.SetValue(b.ValueName, RegValueCodec.Decode(b.ValueData, vk), vk);
                        }
                        RestoreApproved(b, kind);
                        message = "\u5DF2\u5199\u56DE " + b.Hive + "\\" + b.SubKey + "\\" + b.ValueName;
                        return;
                    }
                case ItemKind.UserStartupFolder:
                case ItemKind.CommonStartupFolder:
                    {
                        string src = Path.Combine(BackupManager.DirOf(b.BackupId), b.LinkFile);
                        if (!File.Exists(src)) throw new Exception("\u5FEB\u6377\u65B9\u5F0F\u5907\u4EFD\u6587\u4EF6\u7F3A\u5931");
                        string dir = Path.GetDirectoryName(b.FilePath);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                        File.Copy(src, b.FilePath, true);
                        RestoreApproved(b, kind);
                        message = "\u5FEB\u6377\u65B9\u5F0F\u5DF2\u653E\u56DE " + b.FilePath;
                        return;
                    }
                case ItemKind.ScheduledTask:
                    {
                        if (!b.TaskExists || string.IsNullOrEmpty(b.TaskXml)) throw new Exception("\u4EFB\u52A1 XML \u5907\u4EFD\u7F3A\u5931");
                        TaskManager.Register(b.TaskPath, b.TaskXml, TaskManager.IsSystemAccountXml(b.TaskXml));
                        message = "\u8BA1\u5212\u4EFB\u52A1\u5DF2\u91CD\u65B0\u6CE8\u518C " + b.TaskPath;
                        return;
                    }
                case ItemKind.Service:
                    {
                        RestoreService(b);
                        message = "\u670D\u52A1\u914D\u7F6E\u5DF2\u6062\u590D " + b.ServiceName + "\uFF08\u542F\u52A8\u7C7B\u578B " + b.SvcStart + "\uFF09";
                        return;
                    }
            }
            throw new Exception("\u672A\u77E5\u7684\u5907\u4EFD\u7C7B\u578B");
        }

        private static void RestoreApproved(ItemBackup b, ItemKind kind)
        {
            string ah, asub;
            if (!Approved.Locate(kind, out ah, out asub)) return;
            string leaf = (kind == ItemKind.UserStartupFolder || kind == ItemKind.CommonStartupFolder) ? Path.GetFileName(b.FilePath) : b.ValueName;
            if (b.HasApproved)
            {
                byte[] data = Convert.FromBase64String(b.ApprovedData);
                Approved.WriteRaw(ah, asub, leaf, data);
            }
            else
            {
                Approved.DeleteValue(ah, asub, leaf);
            }
        }

        private static void RestoreService(ItemBackup b)
        {
            if (ServiceManager.Exists(b.ServiceName))
            {
                string err;
                if (!ServiceManager.RestoreExisting(b.ServiceName, b.SvcImagePath, b.SvcStart, b.SvcDelayed, b.SvcDisplayName, b.SvcDescription, b.SvcObjectName, b.SvcDepend, out err)) throw new Exception(err);
                if (b.SvcWasRunning) ServiceManager.Start(b.ServiceName, 12000);
            }
            else
            {
                string err;
                if (!ServiceManager.RecreateFromBackup(b, out err)) throw new Exception(err);
                if (b.SvcWasRunning) ServiceManager.Start(b.ServiceName, 12000);
            }
        }

        // ------------------------------------------------------------------ Task Manager hidden (stealth) conversion
        /// <summary>
        /// Converts an enabled Run / startup-folder item into a per-user logon scheduled task under
        /// \DesktopUPsetting\Hidden. The program still starts at sign-in, but Task Manager (and Settings > Apps >
        /// Startup, which share the same Run + Startup folder enumeration) no longer lists it. Fully reversible.
        /// </summary>
        public static OpResult HideFromTaskManager(StartupItem item)
        {
            lock (Sync)
            {
                try
                {
                    if (item == null) return OpResult.Fail("未选择启动项");
                    if (item.TaskManagerHidden) return OpResult.Fail("该项已经是任务管理器隐藏状态");
                    if (item.Hidden) return OpResult.Fail("该项已彻底隐藏，不参与任务管理器隐藏转换");
                    if (!item.Enabled) return OpResult.Fail("该项当前处于禁用状态。任务管理器隐藏不会改变它自启动的行为，请先启用后再转换。");
                    bool isRun = item.Kind == ItemKind.UserRun || item.Kind == ItemKind.MachineRun || item.Kind == ItemKind.MachineRun32;
                    bool isFolder = item.Kind == ItemKind.UserStartupFolder || item.Kind == ItemKind.CommonStartupFolder;
                    if (!isRun && !isFolder) return OpResult.Fail("仅注册表 Run 项与启动文件夹快捷方式可转换为任务管理器隐藏；计划任务与服务本身不会出现在任务管理器的启动页中。");
                    if (string.IsNullOrEmpty(item.Executable)) return OpResult.Fail("无法解析目标程序，不能转换为任务管理器隐藏。");

                    AppPaths.EnsureDirs();
                    ItemBackup b = BackupManager.Capture(item, "任务管理器隐藏前备份");

                    // 1) create the logon task that keeps the program autostarting
                    string baseName = NameUtil.SanitizeFileName(item.Name);
                    if (baseName.Length == 0) baseName = "HiddenStartup";
                    if (baseName.Length > 60) baseName = baseName.Substring(0, 60);
                    string taskPath = "\\DesktopUPsetting\\Hidden\\" + baseName;
                    int suffix = 2;
                    while (TaskManager.Exists(taskPath))
                    {
                        taskPath = "\\DesktopUPsetting\\Hidden\\" + baseName + "-" + suffix;
                        suffix++;
                    }
                    string workDir = isFolder ? (item.WorkingDirectory ?? "") : "";
                    TaskSpec ts = new TaskSpec();
                    ts.Name = baseName;
                    ts.Executable = item.Executable;
                    ts.Arguments = item.Arguments ?? "";
                    ts.WorkingDirectory = workDir;
                    ts.Description = "DesktopUPsetting 任务管理器隐藏项（原 " + Labels.Kind(item.Kind) + "：" + item.Name + "）";
                    ts.Mode = 0; // current user, logon trigger, normal token
                    ts.DelaySeconds = 0;
                    string xml = TaskManager.BuildXml(ts);
                    TaskManager.Register(taskPath, xml, false);

                    // 2) remove the original startup entry (roll the task back if this fails)
                    try
                    {
                        RemoveEntry(item);
                    }
                    catch (Exception exRemove)
                    {
                        try { TaskManager.Delete(taskPath); } catch { }
                        throw new Exception("移除原启动入口失败，已回滚：" + exRemove.Message);
                    }

                    // 3) remember the mapping for display, restore and undo
                    StealthRecord sr = new StealthRecord();
                    sr.BackupId = b.BackupId;
                    sr.TaskPath = taskPath;
                    sr.ItemId = item.Id;
                    sr.Name = item.Name;
                    sr.Kind = ((int)item.Kind).ToString();
                    sr.Location = item.Location;
                    sr.CommandLine = item.CommandLine ?? "";
                    sr.CreatedAt = Now();
                    List<StealthRecord> stealth = LoadStealth();
                    stealth.Add(sr);
                    SaveStealthList(stealth);

                    string detail = "已转换为登录计划任务 " + taskPath + "：登录后仍会自动启动，但不再显示在任务管理器 / 设置启动应用列表中；原始入口已备份";
                    LedgerRecord r = Rec("任务管理器隐藏", item, b.BackupId, detail, true);
                    AppendLedger(r);
                    Logger.Info("STEALTH | " + item.Kind + " | " + item.Name + " | " + taskPath);
                    return OpResult.Ok("已将「" + item.Name + "」转换为任务管理器隐藏：仍会随登录自动启动，但不会出现在任务管理器的启动页中。选中带「任务管理器隐藏」标记的项后点击「取消任务管理器隐藏」即可恢复。");
                }
                catch (Exception ex)
                {
                    Logger.Error("STEALTH failed: " + ex);
                    return OpResult.Fail("转换失败：" + ex.Message);
                }
            }
        }

        /// <summary>Restores a Task Manager hidden item: removes the hidden logon task and writes the original startup entry back.</summary>
        public static OpResult RestoreFromStealth(StartupItem stealthItem)
        {
            lock (Sync)
            {
                try
                {
                    if (stealthItem == null || !stealthItem.TaskManagerHidden) return OpResult.Fail("未选择任务管理器隐藏项");
                    List<StealthRecord> stealth = LoadStealth();
                    StealthRecord rec = null;
                    foreach (StealthRecord s in stealth)
                    {
                        if (s.TaskPath == stealthItem.StealthTaskPath && s.BackupId == stealthItem.BackupId) { rec = s; break; }
                    }
                    if (rec == null) return OpResult.Fail("找不到对应的任务管理器隐藏记录（可能已恢复）");
                    ItemBackup b = BackupManager.Load(rec.BackupId);
                    if (b == null) return OpResult.Fail("备份数据缺失，无法恢复：" + rec.BackupId);

                    if (TaskManager.Exists(rec.TaskPath)) TaskManager.Delete(rec.TaskPath);
                    string msg;
                    try
                    {
                        RestoreBackup(b, out msg);
                    }
                    catch (Exception exRestore)
                    {
                        // keep the stealth task alive so the user does not lose the item
                        if (!TaskManager.Exists(rec.TaskPath))
                        {
                            try
                            {
                                string cexe, cargs;
                                CommandLineUtil.Split(rec.CommandLine ?? "", out cexe, out cargs);
                                TaskSpec ts = new TaskSpec();
                                ts.Name = rec.Name;
                                ts.Executable = CommandLineUtil.NormalizeExePath(cexe);
                                ts.Arguments = cargs;
                                ts.WorkingDirectory = rec.Kind == ((int)ItemKind.UserStartupFolder).ToString() || rec.Kind == ((int)ItemKind.CommonStartupFolder).ToString() ? (b.WorkingDirectory ?? "") : "";
                                ts.Description = "DesktopUPsetting 任务管理器隐藏项：" + rec.Name;
                                ts.Mode = 0;
                                TaskManager.Register(rec.TaskPath, TaskManager.BuildXml(ts), false);
                            }
                            catch { }
                        }
                        throw new Exception("恢复原启动入口失败：" + exRestore.Message);
                    }
                    stealth.Remove(rec);
                    SaveStealthList(stealth);

                    StartupItem stub = new StartupItem();
                    stub.Id = b.ItemId;
                    stub.Name = b.Name;
                    stub.Kind = (ItemKind)int.Parse(b.Kind);
                    LedgerRecord r = Rec("取消任务管理器隐藏", stub, "", "已恢复原启动入口：" + msg + "；重新出现在任务管理器启动页中", false);
                    AppendLedger(r);
                    Logger.Info("UNSTEALTH | " + rec.Name + " | " + rec.TaskPath + " -> " + rec.Location);
                    return OpResult.Ok("已取消任务管理器隐藏「" + rec.Name + "」：原启动项已恢复，重新在任务管理器启动页中可见。");
                }
                catch (Exception ex)
                {
                    Logger.Error("UNSTEALTH failed: " + ex);
                    return OpResult.Fail("取消任务管理器隐藏失败：" + ex.Message);
                }
            }
        }

        /// <summary>
        /// Called by the uninstaller (--uninstall-restore): writes every converted item back to its original
        /// startup entry and removes the helper logon tasks, so nothing is left behind and no backup is orphaned.
        /// </summary>
        public static string RestoreAllStealthForUninstall()
        {
            lock (Sync)
            {
                List<StealthRecord> stealth = LoadStealth();
                if (stealth.Count == 0) return "restored=0 failed=0 (nothing to restore)";
                int restored = 0, failed = 0;
                List<StealthRecord> remaining = new List<StealthRecord>();
                foreach (StealthRecord sr in stealth)
                {
                    try
                    {
                        ItemBackup b = BackupManager.Load(sr.BackupId);
                        if (b == null) throw new Exception("备份数据缺失：" + sr.BackupId);
                        string msg;
                        RestoreBackup(b, out msg);
                        if (TaskManager.Exists(sr.TaskPath)) TaskManager.Delete(sr.TaskPath);
                        restored++;
                        Logger.Info("UNINSTALL-RESTORE | " + sr.Name + " | " + msg);
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        remaining.Add(sr);
                        Logger.Error("UNINSTALL-RESTORE failed | " + sr.Name + " | " + ex.Message);
                    }
                }
                SaveStealthList(remaining);
                return "restored=" + restored + " failed=" + failed;
            }
        }

        // ------------------------------------------------------------------ disable / enable
        public static OpResult Disable(StartupItem item)
        {
            lock (Sync)
            {
                try
                {
                    if (item != null && item.TaskManagerHidden) return OpResult.Fail("该项处于任务管理器隐藏状态，请先点击「取消任务管理器隐藏」恢复后再操作。");
                    if (item.Kind == ItemKind.UserStartupFolder || item.Kind == ItemKind.CommonStartupFolder)
                        return OpResult.Fail("\u542F\u52A8\u6587\u4EF6\u5939\u9879\u4E0D\u652F\u6301\u539F\u751F\u7981\u7528\uFF0C\u8BF7\u4F7F\u7528\u300C\u9690\u85CF\u300D");
                    AppPaths.EnsureDirs();
                    ItemBackup b = BackupManager.Capture(item, "\u7981\u7528\u524D\u5907\u4EFD");
                    string detail;
                    if (item.Kind == ItemKind.Service)
                    {
                        bool stopped = ServiceManager.Stop(item.ServiceName, 6000);
                        string err;
                        if (!ServiceManager.ApplyStart(item.ServiceName, 4, false, out err)) throw new Exception(err);
                        detail = stopped ? "\u670D\u52A1\u5DF2\u505C\u6B62\u5E76\u8BBE\u4E3A\u7981\u7528" : "\u670D\u52A1\u5DF2\u8BBE\u4E3A\u7981\u7528\uFF08\u505C\u6B62\u672A\u5728\u8D85\u65F6\u5185\u5B8C\u6210\uFF0C\u91CD\u542F\u540E\u751F\u6548\uFF09";
                    }
                    else if (item.Kind == ItemKind.ScheduledTask)
                    {
                        TaskManager.SetEnabled(item.TaskPath, false);
                        detail = "\u8BA1\u5212\u4EFB\u52A1\u5DF2\u7981\u7528";
                    }
                    else
                    {
                        string ah, asub;
                        Approved.Locate(item.Kind, out ah, out asub);
                        Approved.SetState(ah, asub, item.ValueName, false);
                        detail = "\u5DF2\u5199\u5165 StartupApproved \u7981\u7528\u6807\u8BB0\uFF08\u4E0E\u4EFB\u52A1\u7BA1\u7406\u5668\u540C\u6B65\uFF0C\u7CFB\u7EDF\u5217\u8868\u4E2D\u4ECD\u53EF\u89C1\uFF09";
                    }
                    LedgerRecord r = Rec("\u7981\u7528", item, b.BackupId, detail, true);
                    AppendLedger(r);
                    Logger.Info("DISABLE | " + item.Kind + " | " + item.Name + " | " + detail);
                    return OpResult.Ok("\u5DF2\u7981\u7528\u300C" + item.Name + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("DISABLE failed: " + ex);
                    return OpResult.Fail("\u7981\u7528\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        public static OpResult Enable(StartupItem item)
        {
            lock (Sync)
            {
                try
                {
                    if (item != null && item.TaskManagerHidden) return OpResult.Fail("该项处于任务管理器隐藏状态，请先点击「取消任务管理器隐藏」恢复后再操作。");
                    if (item.Kind == ItemKind.UserStartupFolder || item.Kind == ItemKind.CommonStartupFolder)
                        return OpResult.Fail("\u542F\u52A8\u6587\u4EF6\u5939\u9879\u4E0D\u652F\u6301\u539F\u751F\u542F\u7528\uFF0C\u8BF7\u4F7F\u7528\u300C\u9690\u85CF/\u6062\u590D\u300D");
                    AppPaths.EnsureDirs();
                    ItemBackup b = BackupManager.Capture(item, "\u542F\u7528\u524D\u5907\u4EFD");
                    string detail;
                    if (item.Kind == ItemKind.Service)
                    {
                        string err;
                        if (!ServiceManager.ApplyStart(item.ServiceName, 2, false, out err)) throw new Exception(err);
                        detail = "\u670D\u52A1\u542F\u52A8\u7C7B\u578B\u5DF2\u8BBE\u4E3A\u81EA\u52A8";
                    }
                    else if (item.Kind == ItemKind.ScheduledTask)
                    {
                        TaskManager.SetEnabled(item.TaskPath, true);
                        detail = "\u8BA1\u5212\u4EFB\u52A1\u5DF2\u542F\u7528";
                    }
                    else
                    {
                        string ah, asub;
                        Approved.Locate(item.Kind, out ah, out asub);
                        Approved.SetState(ah, asub, item.ValueName, true);
                        detail = "\u5DF2\u5199\u5165 StartupApproved \u542F\u7528\u6807\u8BB0\uFF08\u4E0E\u4EFB\u52A1\u7BA1\u7406\u5668\u540C\u6B65\uFF09";
                    }
                    LedgerRecord r = Rec("\u542F\u7528", item, b.BackupId, detail, true);
                    AppendLedger(r);
                    Logger.Info("ENABLE | " + item.Kind + " | " + item.Name + " | " + detail);
                    return OpResult.Ok("\u5DF2\u542F\u7528\u300C" + item.Name + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("ENABLE failed: " + ex);
                    return OpResult.Fail("\u542F\u7528\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        // ------------------------------------------------------------------ delete
        public static OpResult Delete(StartupItem item)
        {
            lock (Sync)
            {
                try
                {
                    if (item != null && item.TaskManagerHidden) return OpResult.Fail("该项处于任务管理器隐藏状态，请先点击「取消任务管理器隐藏」恢复后再操作。");
                    AppPaths.EnsureDirs();
                    ItemBackup b = BackupManager.Capture(item, "\u5220\u9664\u524D\u5907\u4EFD");
                    string detail = DeleteEntry(item);
                    LedgerRecord r = Rec("\u5220\u9664", item, b.BackupId, detail, true);
                    AppendLedger(r);
                    Logger.Info("DELETE | " + item.Kind + " | " + item.Name + " | " + detail);
                    return OpResult.Ok("\u5DF2\u5220\u9664\u300C" + item.Name + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("DELETE failed: " + ex);
                    return OpResult.Fail("\u5220\u9664\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        private static string DeleteEntry(StartupItem item)
        {
            switch (item.Kind)
            {
                case ItemKind.UserRun:
                case ItemKind.MachineRun:
                case ItemKind.MachineRun32:
                    {
                        using (RegistryKey baseKey = Reg.OpenBase(item.Hive, item.RegistryView, true))
                        using (RegistryKey key = baseKey.OpenSubKey(item.SubKey, true))
                        {
                            if (key != null) key.DeleteValue(item.ValueName, false);
                        }
                        string ah, asub;
                        if (Approved.Locate(item.Kind, out ah, out asub)) Approved.DeleteValue(ah, asub, item.ValueName);
                        return "\u5DF2\u5220\u9664\u6CE8\u518C\u8868 Run \u503C\uFF08\u539F\u503C\u4E0E StartupApproved \u5DF2\u5907\u4EFD\uFF0C\u53EF\u64A4\u9500\uFF09";
                    }
                case ItemKind.UserStartupFolder:
                case ItemKind.CommonStartupFolder:
                    {
                        if (File.Exists(item.FilePath)) File.Delete(item.FilePath);
                        string ah, asub;
                        if (Approved.Locate(item.Kind, out ah, out asub)) Approved.DeleteValue(ah, asub, Path.GetFileName(item.FilePath));
                        return "\u5DF2\u5220\u9664\u542F\u52A8\u6587\u4EF6\u5939\u5FEB\u6377\u65B9\u5F0F\uFF08\u539F\u6587\u4EF6\u5DF2\u5907\u4EFD\uFF0C\u53EF\u64A4\u9500\uFF09";
                    }
                case ItemKind.ScheduledTask:
                    {
                        TaskManager.Delete(item.TaskPath);
                        return "\u5DF2\u6CE8\u9500\u8BA1\u5212\u4EFB\u52A1 " + item.TaskPath + "\uFF08XML \u5DF2\u5907\u4EFD\uFF0C\u53EF\u64A4\u9500\uFF09";
                    }
                case ItemKind.Service:
                    {
                        ServiceManager.Stop(item.ServiceName, 5000);
                        string err;
                        if (!ServiceManager.Delete(item.ServiceName, out err)) throw new Exception(err);
                        return "\u5DF2\u5220\u9664\u670D\u52A1 " + item.ServiceName + "\uFF08\u914D\u7F6E\u5DF2\u5907\u4EFD\uFF0C\u53EF\u64A4\u9500\u91CD\u5EFA\uFF09";
                    }
            }
            throw new Exception("\u4E0D\u652F\u6301\u7684\u542F\u52A8\u9879\u7C7B\u578B");
        }

        // ------------------------------------------------------------------ add
        public static OpResult Add(NewItemSpec spec)
        {
            lock (Sync)
            {
                try
                {
                    AppPaths.EnsureDirs();
                    string name = (spec.Name ?? "").Trim();
                    string exe = (spec.Executable ?? "").Trim().Trim('"');
                    if (name.Length == 0) return OpResult.Fail("\u8BF7\u586B\u5199\u540D\u79F0");
                    if (exe.Length == 0) return OpResult.Fail("\u8BF7\u586B\u5199\u76EE\u6807\u7A0B\u5E8F");
                    string args = (spec.Arguments ?? "").Trim();
                    string workdir = (spec.WorkingDirectory ?? "").Trim();
                    string desc = (spec.Description ?? "").Trim();
                    string command = CommandLineUtil.BuildCommand(exe, args);
                    string itemId = "";
                    string detail = "";
                    string displayName = name;
                    ItemKind kind = spec.Kind;

                    switch (kind)
                    {
                        case ItemKind.UserRun:
                        case ItemKind.MachineRun:
                        case ItemKind.MachineRun32:
                            {
                                string hive = kind == ItemKind.UserRun ? "HKCU" : "HKLM";
                                string view = kind == ItemKind.MachineRun32 ? "32" : "64";
                                using (RegistryKey baseKey = Reg.OpenBase(hive, view, true))
                                using (RegistryKey key = baseKey.CreateSubKey(RunSubKey))
                                {
                                    if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) != null)
                                        return OpResult.Fail("\u5DF2\u5B58\u5728\u540C\u540D\u542F\u52A8\u9879\uFF1A" + name);
                                    key.SetValue(name, command, RegistryValueKind.ExpandString);
                                }
                                string ah, asub;
                                Approved.Locate(kind, out ah, out asub);
                                Approved.DeleteValue(ah, asub, name);
                                itemId = "run|" + hive + "|" + view + "|" + name;
                                detail = "\u5DF2\u6DFB\u52A0\u5230 " + hive + "\\" + RunSubKey + "\uFF08\u503C\u540D\uFF1A" + name + "\uFF09";
                                break;
                            }
                        case ItemKind.UserStartupFolder:
                        case ItemKind.CommonStartupFolder:
                            {
                                string folder = kind == ItemKind.UserStartupFolder ? ShortcutManager.UserStartupFolder : ShortcutManager.CommonStartupFolder;
                                string safe = NameUtil.SanitizeFileName(name);
                                if (safe.Length == 0) return OpResult.Fail("\u540D\u79F0\u65E0\u6548");
                                string lnk = Path.Combine(folder, safe + ".lnk");
                                if (File.Exists(lnk)) return OpResult.Fail("\u542F\u52A8\u6587\u4EF6\u5939\u4E2D\u5DF2\u5B58\u5728\u540C\u540D\u5FEB\u6377\u65B9\u5F0F\uFF1A" + safe + ".lnk");
                                string err;
                                if (!ShortcutManager.CreateShortcut(lnk, exe, args, workdir, desc, out err)) return OpResult.Fail("\u521B\u5EFA\u5FEB\u6377\u65B9\u5F0F\u5931\u8D25\uFF1A" + err);
                                string ah, asub;
                                Approved.Locate(kind, out ah, out asub);
                                Approved.DeleteValue(ah, asub, safe + ".lnk");
                                itemId = "folder|" + (kind == ItemKind.UserStartupFolder ? "user" : "common") + "|" + safe + ".lnk";
                                displayName = safe;
                                detail = "\u5DF2\u521B\u5EFA\u5FEB\u6377\u65B9\u5F0F " + lnk;
                                break;
                            }
                        case ItemKind.ScheduledTask:
                            {
                                string safeTask = NameUtil.SanitizeFileName(name);
                                if (safeTask.Length == 0) return OpResult.Fail("\u540D\u79F0\u65E0\u6548");
                                string taskPath = "\\DesktopUPsetting\\" + safeTask;
                                if (TaskManager.Exists(taskPath)) return OpResult.Fail("\u8BA1\u5212\u4EFB\u52A1\u5DF2\u5B58\u5728\uFF1A" + taskPath);
                                TaskSpec ts = new TaskSpec();
                                ts.Name = safeTask;
                                ts.Executable = exe;
                                ts.Arguments = args;
                                ts.WorkingDirectory = workdir;
                                ts.Description = desc;
                                ts.Mode = spec.TaskMode;
                                ts.DelaySeconds = spec.DelaySeconds;
                                string xml = TaskManager.BuildXml(ts);
                                TaskManager.Register(taskPath, xml, spec.TaskMode == 2);
                                itemId = "task|" + taskPath;
                                displayName = safeTask;
                                detail = "\u5DF2\u521B\u5EFA\u8BA1\u5212\u4EFB\u52A1 " + taskPath + "\uFF08" + Labels.TaskModeLabel(spec.TaskMode) + (spec.DelaySeconds > 0 ? "\uFF0C\u5EF6\u8FDF " + spec.DelaySeconds + " \u79D2" : "") + "\uFF09";
                                break;
                            }
                        case ItemKind.Service:
                            {
                                string svcName = NameUtil.SanitizeServiceName(name);
                                if (ServiceManager.Exists(svcName)) return OpResult.Fail("\u670D\u52A1\u5DF2\u5B58\u5728\uFF1A" + svcName);
                                int start = spec.ServiceStart == 3 ? 3 : 2;
                                string err;
                                if (!ServiceManager.CreateService(svcName, command, start, false, name, desc, "LocalSystem", null, out err)) return OpResult.Fail("\u521B\u5EFA\u670D\u52A1\u5931\u8D25\uFF1A" + err);
                                itemId = "service|" + svcName;
                                detail = "\u5DF2\u521B\u5EFA Windows \u670D\u52A1 " + svcName + "\uFF08\u542F\u52A8\u7C7B\u578B\uFF1A" + (start == 2 ? "\u81EA\u52A8" : "\u624B\u52A8") + "\uFF0C\u8D26\u6237\uFF1ALocalSystem\uFF09";
                                break;
                            }
                    }

                    Logger.Info("ADD | " + kind + " | " + displayName + " | " + command + " | " + detail);
                    LedgerRecord r = new LedgerRecord();
                    r.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
                    r.Time = Now();
                    r.Action = "\u6DFB\u52A0";
                    r.ItemId = itemId;
                    r.ItemName = displayName;
                    r.KindLabel = Labels.Kind(kind);
                    r.Detail = detail;
                    r.BackupId = "";
                    r.CanUndo = true;
                    r.Undone = false;
                    AppendLedger(r);
                    return OpResult.Ok("\u5DF2\u6DFB\u52A0\u300C" + displayName + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("ADD failed: " + ex);
                    return OpResult.Fail("\u6DFB\u52A0\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        // ------------------------------------------------------------------ edit
        public static OpResult Edit(StartupItem item, NewItemSpec spec)
        {
            lock (Sync)
            {
                try
                {
                    if (item != null && item.TaskManagerHidden) return OpResult.Fail("该项处于任务管理器隐藏状态，请先点击「取消任务管理器隐藏」恢复后再操作。");
                    string exe = (spec.Executable ?? "").Trim().Trim('"');
                    if (exe.Length == 0) return OpResult.Fail("\u8BF7\u586B\u5199\u76EE\u6807\u7A0B\u5E8F");
                    string args = (spec.Arguments ?? "").Trim();
                    string workdir = (spec.WorkingDirectory ?? "").Trim();
                    string desc = (spec.Description ?? "").Trim();
                    string command = CommandLineUtil.BuildCommand(exe, args);
                    AppPaths.EnsureDirs();
                    ItemBackup b = BackupManager.Capture(item, "\u4FEE\u6539\u524D\u5907\u4EFD");
                    string detail = "";
                    switch (item.Kind)
                    {
                        case ItemKind.UserRun:
                        case ItemKind.MachineRun:
                        case ItemKind.MachineRun32:
                            {
                                using (RegistryKey baseKey = Reg.OpenBase(item.Hive, item.RegistryView, true))
                                using (RegistryKey key = baseKey.OpenSubKey(item.SubKey, true))
                                {
                                    if (key == null) throw new Exception("\u6CE8\u518C\u8868\u952E\u4E0D\u5B58\u5728");
                                    RegistryValueKind oldKind = (RegistryValueKind)int.Parse(b.ValueKind);
                                    RegistryValueKind newKind = (oldKind == RegistryValueKind.String || oldKind == RegistryValueKind.ExpandString) ? oldKind : RegistryValueKind.ExpandString;
                                    key.SetValue(item.ValueName, command, newKind);
                                }
                                detail = "\u547D\u4EE4\u884C\u5DF2\u66F4\u65B0\u4E3A\uFF1A" + command;
                                break;
                            }
                        case ItemKind.UserStartupFolder:
                        case ItemKind.CommonStartupFolder:
                            {
                                string err;
                                string newDesc = desc.Length > 0 ? desc : item.Description;
                                if (!ShortcutManager.CreateShortcut(item.FilePath, exe, args, workdir, newDesc, out err)) throw new Exception("\u66F4\u65B0\u5FEB\u6377\u65B9\u5F0F\u5931\u8D25\uFF1A" + err);
                                detail = "\u5FEB\u6377\u65B9\u5F0F\u76EE\u6807\u5DF2\u66F4\u65B0\uFF1A" + command;
                                break;
                            }
                        case ItemKind.ScheduledTask:
                            {
                                string currentXml = "";
                                try { currentXml = TaskManager.GetXml(item.TaskPath); } catch { currentXml = item.TaskXml; }
                                if (string.IsNullOrEmpty(currentXml)) throw new Exception("\u65E0\u6CD5\u8BFB\u53D6\u4EFB\u52A1\u5B9A\u4E49 XML");
                                bool sys = TaskManager.IsSystemAccountXml(currentXml);
                                string newXml;
                                string newDesc = desc.Length > 0 ? desc : item.Description;
                                if (spec.TaskMode != item.TaskMode)
                                {
                                    TaskSpec ts = new TaskSpec();
                                    ts.Name = item.Name;
                                    ts.Executable = exe;
                                    ts.Arguments = args;
                                    ts.WorkingDirectory = workdir;
                                    ts.Description = newDesc;
                                    ts.Mode = spec.TaskMode;
                                    ts.DelaySeconds = spec.DelaySeconds;
                                    newXml = TaskManager.BuildXml(ts);
                                    sys = spec.TaskMode == 2;
                                }
                                else
                                {
                                    newXml = TaskManager.ModifyXmlActions(currentXml, exe, args, workdir);
                                    if (newDesc != (item.Description ?? "")) newXml = SetTaskDescription(newXml, newDesc);
                                }
                                TaskManager.Register(item.TaskPath, newXml, sys);
                                detail = "\u8BA1\u5212\u4EFB\u52A1\u5DF2\u66F4\u65B0\uFF1A" + command + (spec.TaskMode != item.TaskMode ? "\uFF08\u542F\u52A8\u65B9\u5F0F\uFF1A" + Labels.TaskModeLabel(spec.TaskMode) + "\uFF09" : "");
                                break;
                            }
                        case ItemKind.Service:
                            {
                                string err;
                                string newDisplay = spec.Name.Trim().Length > 0 ? spec.Name.Trim() : item.Name;
                                string newDesc = desc.Length > 0 ? desc : item.Description;
                                int start = item.ServiceStart < 0 ? 3 : item.ServiceStart;
                                if (!ServiceManager.RestoreExisting(item.ServiceName, command, start, item.ServiceDelayed, newDisplay, newDesc, null, null, out err)) throw new Exception(err);
                                detail = "\u670D\u52A1 ImagePath/\u663E\u793A\u540D/\u63CF\u8FF0\u5DF2\u66F4\u65B0\uFF1A" + command;
                                break;
                            }
                        default:
                            return OpResult.Fail("\u4E0D\u652F\u6301\u7F16\u8F91\u8BE5\u7C7B\u578B");
                    }
                    LedgerRecord r = Rec("\u7F16\u8F91", item, b.BackupId, detail, true);
                    AppendLedger(r);
                    Logger.Info("EDIT | " + item.Kind + " | " + item.Name + " | " + detail);
                    return OpResult.Ok("\u5DF2\u66F4\u65B0\u300C" + item.Name + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("EDIT failed: " + ex);
                    return OpResult.Fail("\u7F16\u8F91\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        private static string SetTaskDescription(string xml, string desc)
        {
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(xml);
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("t", "http://schemas.microsoft.com/windows/2004/02/mit/task");
            XmlNode reg = doc.SelectSingleNode("//t:RegistrationInfo", ns);
            if (reg != null)
            {
                XmlNode dn = reg.SelectSingleNode("t:Description", ns);
                if (dn == null)
                {
                    XmlElement el = doc.CreateElement("Description", "http://schemas.microsoft.com/windows/2004/02/mit/task");
                    reg.AppendChild(el);
                    dn = el;
                }
                dn.InnerText = desc ?? "";
            }
            return doc.OuterXml;
        }

        // ------------------------------------------------------------------ undo
        public static OpResult Undo(string recordId)
        {
            lock (Sync)
            {
                try
                {
                    List<LedgerRecord> ledger = LoadLedger();
                    LedgerRecord rec = null;
                    foreach (LedgerRecord x in ledger) if (x.Id == recordId) { rec = x; break; }
                    if (rec == null) return OpResult.Fail("\u627E\u4E0D\u5230\u64CD\u4F5C\u8BB0\u5F55");
                    if (!rec.CanUndo || rec.Undone) return OpResult.Fail("\u8BE5\u8BB0\u5F55\u4E0D\u53EF\u64A4\u9500\u6216\u5DF2\u64A4\u9500");

                    string detail;
                    if (rec.Action == "\u6DFB\u52A0")
                    {
                        detail = UndoAdd(rec.ItemId);
                    }
                    else if (rec.Action == "任务管理器隐藏")
                    {
                        ItemBackup sb = BackupManager.Load(rec.BackupId);
                        if (sb == null) return OpResult.Fail("备份数据缺失，无法撤销");
                        List<StealthRecord> stealth = LoadStealth();
                        StealthRecord sr = null;
                        foreach (StealthRecord s in stealth) if (s.BackupId == rec.BackupId) { sr = s; break; }
                        if (sr != null && TaskManager.Exists(sr.TaskPath)) TaskManager.Delete(sr.TaskPath);
                        string smsg;
                        RestoreBackup(sb, out smsg);
                        if (sr != null) { stealth.Remove(sr); SaveStealthList(stealth); }
                        detail = "已取消任务管理器隐藏并恢复原启动项：" + smsg;
                    }
                    else
                    {
                        ItemBackup b = BackupManager.Load(rec.BackupId);
                        if (b == null) return OpResult.Fail("\u5907\u4EFD\u6570\u636E\u7F3A\u5931\uFF0C\u65E0\u6CD5\u64A4\u9500");
                        string msg;
                        RestoreBackup(b, out msg);
                        detail = msg;
                        if (rec.Action == "\u9690\u85CF")
                        {
                            List<HiddenRecord> hidden = LoadHidden();
                            hidden.RemoveAll(delegate(HiddenRecord x) { return x.BackupId == rec.BackupId; });
                            SaveHiddenList(hidden);
                        }
                    }

                    rec.Undone = true;
                    rec.UndoTime = Now();
                    SaveLedger(ledger);

                    LedgerRecord u = new LedgerRecord();
                    u.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
                    u.Time = Now();
                    u.Action = "\u64A4\u9500";
                    u.ItemId = rec.ItemId;
                    u.ItemName = rec.ItemName;
                    u.KindLabel = rec.KindLabel;
                    u.Detail = "\u64A4\u9500\u300C" + rec.Action + "\u300D\uFF1A" + detail;
                    u.CanUndo = false;
                    AppendLedger(u);
                    Logger.Info("UNDO | " + rec.Action + " | " + rec.ItemName + " | " + detail);
                    return OpResult.Ok("\u5DF2\u64A4\u9500\u300C" + rec.Action + " \u00B7 " + rec.ItemName + "\u300D\uFF1A" + detail);
                }
                catch (Exception ex)
                {
                    Logger.Error("UNDO failed: " + ex);
                    return OpResult.Fail("\u64A4\u9500\u5931\u8D25\uFF1A" + ex.Message);
                }
            }
        }

        private static string UndoAdd(string itemId)
        {
            if (itemId.StartsWith("run|"))
            {
                string[] p = itemId.Split(new char[] { '|' }, 4);
                if (p.Length < 4) throw new Exception("\u65E0\u6CD5\u89E3\u6790\u9879\u76EE\u6807\u8BC6");
                string hive = p[1], view = p[2], valueName = p[3];
                using (RegistryKey baseKey = Reg.OpenBase(hive, view, true))
                using (RegistryKey key = baseKey.OpenSubKey(RunSubKey, true))
                {
                    if (key != null) key.DeleteValue(valueName, false);
                }
                ItemKind kind = hive == "HKCU" ? ItemKind.UserRun : (view == "32" ? ItemKind.MachineRun32 : ItemKind.MachineRun);
                string ah, asub;
                if (Approved.Locate(kind, out ah, out asub)) Approved.DeleteValue(ah, asub, valueName);
                return "\u5DF2\u79FB\u9664\u65B0\u589E\u7684\u6CE8\u518C\u8868\u542F\u52A8\u9879";
            }
            if (itemId.StartsWith("folder|"))
            {
                string[] p = itemId.Split(new char[] { '|' }, 3);
                if (p.Length < 3) throw new Exception("\u65E0\u6CD5\u89E3\u6790\u9879\u76EE\u6807\u8BC6");
                ItemKind kind = p[1] == "user" ? ItemKind.UserStartupFolder : ItemKind.CommonStartupFolder;
                string dir = kind == ItemKind.UserStartupFolder ? ShortcutManager.UserStartupFolder : ShortcutManager.CommonStartupFolder;
                string file = Path.Combine(dir, p[2]);
                if (File.Exists(file)) File.Delete(file);
                string ah, asub;
                if (Approved.Locate(kind, out ah, out asub)) Approved.DeleteValue(ah, asub, p[2]);
                return "\u5DF2\u79FB\u9664\u65B0\u589E\u7684\u5FEB\u6377\u65B9\u5F0F";
            }
            if (itemId.StartsWith("task|"))
            {
                string path = itemId.Substring(5);
                if (TaskManager.Exists(path)) TaskManager.Delete(path);
                return "\u5DF2\u6CE8\u9500\u65B0\u589E\u7684\u8BA1\u5212\u4EFB\u52A1";
            }
            if (itemId.StartsWith("service|"))
            {
                string name = itemId.Substring(8);
                if (ServiceManager.Exists(name))
                {
                    ServiceManager.Stop(name, 4000);
                    string err;
                    if (!ServiceManager.Delete(name, out err)) throw new Exception(err);
                }
                return "\u5DF2\u5220\u9664\u65B0\u589E\u7684\u670D\u52A1";
            }
            throw new Exception("\u65E0\u6CD5\u8BC6\u522B\u7684\u9879\u76EE\u6807\u8BC6\uFF1A" + itemId);
        }
    }
}
