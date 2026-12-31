using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using DesktopUPsetting.Core;

class TestRunner
{
    static int pass = 0, fail = 0;
    static string tag = "DUT" + DateTime.Now.ToString("HHmmss");
    static AppSettings settings = new AppSettings();
    static string testDataDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "testdata");

    static void Check(bool cond, string name, string detail = "")
    {
        if (cond) { pass++; Console.WriteLine("  [PASS] " + name); }
        else { fail++; Console.WriteLine("  [FAIL] " + name + (string.IsNullOrEmpty(detail) ? "" : " -- " + detail)); }
    }

    static List<StartupItem> Active()
    {
        List<string> errs;
        return Store.GetActiveItems(settings, out errs);
    }

    static StartupItem Find(ItemKind kind, string name)
    {
        foreach (StartupItem i in Active()) if (i.Kind == kind && i.Name == name) return i;
        return null;
    }

    static LedgerRecord LastRecord(string action, string itemName)
    {
        List<LedgerRecord> l = Store.LoadLedger();
        for (int i = l.Count - 1; i >= 0; i--)
            if (l[i].Action == action && l[i].ItemName == itemName) return l[i];
        return null;
    }

    static bool RunValuePresent(string hive, string view, string name)
    {
        using (RegistryKey bk = Reg.OpenBase(hive, view, false))
        using (RegistryKey k = bk.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
        {
            if (k == null) return false;
            return k.GetValue(name, null) != null;
        }
    }

    static bool ApprovedDisabled(ItemKind kind, string valueName)
    {
        string hive, sub;
        if (!Approved.Locate(kind, out hive, out sub)) return false;
        byte[] d;
        if (!Approved.TryRead(hive, sub, valueName, out d)) return false;
        return !Approved.IsEnabled(d);
    }

    static void CleanupRun(string hive, string view, string name, ItemKind kind)
    {
        try
        {
            using (RegistryKey bk = Reg.OpenBase(hive, view, true))
            using (RegistryKey k = bk.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (k != null) k.DeleteValue(name, false);
            }
        }
        catch { }
        string ah, asub;
        if (Approved.Locate(kind, out ah, out asub)) Approved.DeleteValue(ah, asub, name);
    }

    static void TestRunKind(ItemKind kind, string hive, string view, string suffix)
    {
        Console.WriteLine("== " + kind + " ==");
        string name = tag + "-" + suffix;
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = kind, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--arg" });
        Check(r.Success, "add", r.Message);
        StartupItem it = Find(kind, name);
        Check(it != null, "visible after add");
        if (it == null) return;
        Check(it.Enabled, "enabled after add");
        Check(it.Arguments == "--arg", "arguments parsed", it.Arguments);
        r = Store.Disable(it); Check(r.Success, "disable", r.Message);
        Check(ApprovedDisabled(kind, name), "StartupApproved disabled flag written");
        it = Find(kind, name);
        Check(it != null && !it.Enabled, "scan reports disabled");
        r = Store.Enable(it); Check(r.Success, "enable", r.Message);
        it = Find(kind, name);
        Check(it != null && it.Enabled, "scan reports enabled again");
        r = Store.Hide(it); Check(r.Success, "hide", r.Message);
        Check(Find(kind, name) == null, "hidden not in active list");
        Check(!RunValuePresent(hive, view, name), "registry value physically removed");
        StartupItem hs = Store.GetHiddenItems().FirstOrDefault(h => h.Name == name);
        Check(hs != null, "listed in hidden page");
        if (hs != null)
        {
            r = Store.RestoreHidden(hs); Check(r.Success, "restore hidden", r.Message);
            it = Find(kind, name);
            Check(it != null && it.Enabled, "restored and enabled");
        }
        r = Store.Delete(it); Check(r.Success, "delete", r.Message);
        Check(Find(kind, name) == null && !RunValuePresent(hive, view, name), "deleted");
        LedgerRecord rec = LastRecord("\u5220\u9664", name);
        r = Store.Undo(rec == null ? "" : rec.Id); Check(r.Success, "undo delete", r.Message);
        it = Find(kind, name);
        Check(it != null && it.Enabled, "item restored by undo");
        // undo add path
        string name2 = tag + "-" + suffix + "b";
        r = Store.Add(new NewItemSpec { Name = name2, Kind = kind, Executable = @"C:\Windows\System32\notepad.exe" });
        Check(r.Success, "add second", r.Message);
        LedgerRecord addRec = LastRecord("\u6DFB\u52A0", name2);
        r = Store.Undo(addRec == null ? "" : addRec.Id); Check(r.Success, "undo add", r.Message);
        Check(Find(kind, name2) == null && !RunValuePresent(hive, view, name2), "undo add removed entry");
        CleanupRun(hive, view, name, kind);
    }

    static void TestFolderKind(ItemKind kind, string suffix)
    {
        Console.WriteLine("== " + kind + " ==");
        string name = tag + "-" + suffix;
        string folder = kind == ItemKind.UserStartupFolder ? ShortcutManager.UserStartupFolder : ShortcutManager.CommonStartupFolder;
        string lnk = Path.Combine(folder, name + ".lnk");
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = kind, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--arg", Description = "test note" });
        Check(r.Success, "add", r.Message);
        Check(File.Exists(lnk), "lnk file created");
        StartupItem it = Find(kind, name);
        Check(it != null, "visible after add", lnk);
        if (it == null) { try { File.Delete(lnk); } catch { } return; }
        Check(it.Enabled, "enabled after add");
        Check(it.Arguments == "--arg", "shortcut args parsed", it.Arguments);
        Check(it.Description == "test note", "shortcut description read", it.Description);
        r = Store.Edit(it, new NewItemSpec { Name = name, Executable = @"C:\Windows\System32\calc.exe", Arguments = "--edited", Description = "edited note" });
        Check(r.Success, "edit", r.Message);
        it = Find(kind, name);
        Check(it != null && it.Executable.ToLower().Contains("calc.exe") && it.Arguments == "--edited", "edit reflected", it == null ? "" : it.CommandLine);
        r = Store.Hide(it); Check(r.Success, "hide", r.Message);
        Check(!File.Exists(lnk) && Find(kind, name) == null, "lnk physically removed from startup folder");
        StartupItem hs = Store.GetHiddenItems().FirstOrDefault(h => h.Name == name);
        Check(hs != null, "listed in hidden page");
        if (hs != null)
        {
            r = Store.RestoreHidden(hs); Check(r.Success, "restore hidden", r.Message);
            it = Find(kind, name);
            Check(it != null && File.Exists(lnk), "lnk restored");
            Check(it != null && it.Executable.ToLower().Contains("calc.exe"), "restored content intact");
        }
        r = Store.Delete(it); Check(r.Success && !File.Exists(lnk), "delete", r.Message);
        LedgerRecord rec = LastRecord("\u5220\u9664", name);
        r = Store.Undo(rec == null ? "" : rec.Id); Check(r.Success, "undo delete", r.Message);
        Check(File.Exists(lnk) && Find(kind, name) != null, "undo delete restored lnk");
        // undo add
        string name2 = tag + "-" + suffix + "b";
        r = Store.Add(new NewItemSpec { Name = name2, Kind = kind, Executable = @"C:\Windows\System32\notepad.exe" });
        Check(r.Success, "add second", r.Message);
        LedgerRecord addRec = LastRecord("\u6DFB\u52A0", name2);
        r = Store.Undo(addRec == null ? "" : addRec.Id); Check(r.Success, "undo add", r.Message);
        Check(!File.Exists(Path.Combine(folder, name2 + ".lnk")), "undo add removed lnk");
        try { File.Delete(lnk); } catch { }
        string ah, asub;
        if (Approved.Locate(kind, out ah, out asub)) { Approved.DeleteValue(ah, asub, name + ".lnk"); Approved.DeleteValue(ah, asub, name2 + ".lnk"); }
    }

    static void TestTask(long delayMs)
    {
        Console.WriteLine("== ScheduledTask ==");
        string name = tag + "-Task";
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = ItemKind.ScheduledTask, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--task-arg", WorkingDirectory = @"C:\Windows", Description = "task test", TaskMode = 0, DelaySeconds = 15 });
        Check(r.Success, "add login task", r.Message);
        StartupItem it = Find(ItemKind.ScheduledTask, name);
        Check(it != null, "task visible after add");
        if (it == null) return;
        string path = it.TaskPath;
        Check(path == "\\DesktopUPsetting\\" + name, "task path in own folder", path);
        Check(it.TaskMode == 0, "mode login least", it.TaskMode.ToString());
        Check(it.Enabled, "enabled after add");
        Check(it.Executable.ToLower().Contains("notepad.exe"), "task exe parsed", it.Executable);
        Check(it.Arguments == "--task-arg", "task args parsed", it.Arguments);
        Check(it.WorkingDirectory == @"C:\Windows", "task workdir parsed", it.WorkingDirectory);
        r = Store.Disable(it); Check(r.Success, "disable", r.Message);
        it = Find(ItemKind.ScheduledTask, name);
        Check(it != null && !it.Enabled, "task disabled reflected");
        r = Store.Enable(it); Check(r.Success, "enable", r.Message);
        it = Find(ItemKind.ScheduledTask, name);
        Check(it != null && it.Enabled, "task enabled reflected");
        r = Store.Edit(it, new NewItemSpec { Name = name, Executable = @"C:\Windows\System32\calc.exe", Arguments = "--edited", WorkingDirectory = @"C:\", Description = "edited task", TaskMode = 0, DelaySeconds = 15 });
        Check(r.Success, "edit task", r.Message);
        it = Find(ItemKind.ScheduledTask, name);
        Check(it != null && it.Executable.ToLower().Contains("calc.exe") && it.Arguments == "--edited" && it.WorkingDirectory == @"C:\", "edit reflected", it == null ? "" : it.CommandLine);
        Check(it != null && it.Description == "edited task", "description updated", it == null ? "" : it.Description);
        r = Store.Hide(it); Check(r.Success, "hide task", r.Message);
        Check(!TaskManager.Exists(path) && Find(ItemKind.ScheduledTask, name) == null, "task unregistered on hide");
        StartupItem hs = Store.GetHiddenItems().FirstOrDefault(h => h.Name == name);
        Check(hs != null, "hidden task listed");
        if (hs != null)
        {
            r = Store.RestoreHidden(hs); Check(r.Success, "restore hidden task", r.Message);
            it = Find(ItemKind.ScheduledTask, name);
            Check(it != null && TaskManager.Exists(path), "task re-registered on restore");
            Check(it != null && it.Enabled && it.Executable.ToLower().Contains("calc.exe") && it.Arguments == "--edited", "restored task content intact");
        }
        r = Store.Delete(it); Check(r.Success && !TaskManager.Exists(path), "delete task", r.Message);
        LedgerRecord rec = LastRecord("\u5220\u9664", name);
        r = Store.Undo(rec == null ? "" : rec.Id); Check(r.Success, "undo delete task", r.Message);
        Check(TaskManager.Exists(path) && Find(ItemKind.ScheduledTask, name) != null, "undo delete re-registered task");
        // undo add path
        string name2 = tag + "-TaskUndo";
        r = Store.Add(new NewItemSpec { Name = name2, Kind = ItemKind.ScheduledTask, Executable = @"C:\Windows\System32\notepad.exe", TaskMode = 0 });
        Check(r.Success, "add second task", r.Message);
        LedgerRecord addRec = LastRecord("\u6DFB\u52A0", name2);
        r = Store.Undo(addRec == null ? "" : addRec.Id); Check(r.Success, "undo add task", r.Message);
        Check(!TaskManager.Exists("\\DesktopUPsetting\\" + name2) && Find(ItemKind.ScheduledTask, name2) == null, "undo add unregistered task");
        try { TaskManager.Delete(path); } catch { }

        // Mode 1: login highest
        string nameE = tag + "-TaskElev";
        r = Store.Add(new NewItemSpec { Name = nameE, Kind = ItemKind.ScheduledTask, Executable = @"C:\Windows\System32\notepad.exe", TaskMode = 1 });
        Check(r.Success, "add elevated login task", r.Message);
        StartupItem itE = Find(ItemKind.ScheduledTask, nameE);
        Check(itE != null && itE.TaskMode == 1, "elevated mode parsed", itE == null ? "" : itE.TaskMode.ToString());
        if (itE != null)
        {
            r = Store.Disable(itE); Check(r.Success, "disable elevated task", r.Message);
            itE = Find(ItemKind.ScheduledTask, nameE);
            r = Store.Hide(itE); Check(r.Success, "hide disabled task", r.Message);
            StartupItem hsE = Store.GetHiddenItems().FirstOrDefault(h => h.Name == nameE);
            r = Store.RestoreHidden(hsE); Check(r.Success, "restore hidden disabled task", r.Message);
            itE = Find(ItemKind.ScheduledTask, nameE);
            Check(itE != null && !itE.Enabled, "restored task keeps disabled state");
            if (itE != null) { Store.Enable(itE); itE = Find(ItemKind.ScheduledTask, nameE); }
            // edit mode -> boot SYSTEM
            r = Store.Edit(itE, new NewItemSpec { Name = nameE, Executable = @"C:\Windows\System32\notepad.exe", TaskMode = 2, Description = "boot test", DelaySeconds = 20 });
            Check(r.Success, "edit task mode to SYSTEM boot", r.Message);
            StartupItem itB = Find(ItemKind.ScheduledTask, nameE);
            Check(itB != null && itB.TaskMode == 2, "boot SYSTEM mode parsed", itB == null ? "" : itB.TaskMode.ToString());
            try { TaskManager.Delete("\\DesktopUPsetting\\" + nameE); } catch { }
        }

        // Mode 2: boot SYSTEM
        string nameB = tag + "-TaskBoot";
        r = Store.Add(new NewItemSpec { Name = nameB, Kind = ItemKind.ScheduledTask, Executable = @"C:\Windows\System32\notepad.exe", TaskMode = 2, DelaySeconds = 30 });
        Check(r.Success, "add SYSTEM boot task", r.Message);
        StartupItem it2 = Find(ItemKind.ScheduledTask, nameB);
        Check(it2 != null && it2.TaskMode == 2, "SYSTEM boot mode parsed", it2 == null ? "" : it2.TaskMode.ToString());
        if (it2 != null)
        {
            r = Store.Hide(it2); Check(r.Success, "hide boot task", r.Message);
            StartupItem hs2 = Store.GetHiddenItems().FirstOrDefault(h => h.Name == nameB);
            r = Store.RestoreHidden(hs2); Check(r.Success, "restore boot task", r.Message);
            it2 = Find(ItemKind.ScheduledTask, nameB);
            Check(it2 != null && it2.TaskMode == 2 && it2.Enabled, "boot task restored intact");
            try { TaskManager.Delete("\\DesktopUPsetting\\" + nameB); } catch { }
        }
    }

    static void TestService()
    {
        Console.WriteLine("== Service ==");
        settings.IncludeServices = true;
        string name = tag + "-Svc";
        string svcName = NameUtil.SanitizeServiceName(name);
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = ItemKind.Service, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--svc-arg", Description = "service test", ServiceStart = 2 });
        Check(r.Success, "add service", r.Message);
        if (!r.Success) return;
        StartupItem it = null;
        foreach (StartupItem i in Active()) if (i.Kind == ItemKind.Service && i.ServiceName == svcName) { it = i; break; }
        Check(it != null, "service visible in scan");
        if (it == null) return;
        Check(it.Enabled && it.ServiceStart == 2, "service auto start", it.StateDetail);
        Check(it.Executable.ToLower().Contains("notepad.exe"), "service ImagePath parsed", it.Executable);
        Check(it.Description == "service test", "service description read", it.Description);
        r = Store.Disable(it); Check(r.Success, "disable service", r.Message);
        ServiceInfo si = ServiceManager.Read(svcName);
        Check(si != null && si.Start == 4, "service Start became disabled(4)", si == null ? "" : si.Start.ToString());
        foreach (StartupItem i in Active()) if (i.ServiceName == svcName) it = i;
        Check(it != null && !it.Enabled, "scan reports service disabled");
        r = Store.Enable(it); Check(r.Success, "enable service", r.Message);
        si = ServiceManager.Read(svcName);
        Check(si != null && si.Start == 2, "service Start became auto(2)", si == null ? "" : si.Start.ToString());
        foreach (StartupItem i in Active()) if (i.ServiceName == svcName) it = i;
        r = Store.Hide(it); Check(r.Success, "hide service", r.Message);
        bool stillListed = false;
        foreach (StartupItem i in Active()) if (i.ServiceName == svcName) stillListed = true;
        Check(!stillListed, "hidden service not in active list");
        si = ServiceManager.Read(svcName);
        Check(si != null && si.Start == 4 && ServiceManager.Exists(svcName), "hidden service stopped+disabled and key retained");
        StartupItem hs = Store.GetHiddenItems().FirstOrDefault(h => h.Name == name);
        Check(hs != null, "hidden service listed");
        if (hs != null)
        {
            r = Store.RestoreHidden(hs); Check(r.Success, "restore hidden service", r.Message);
            si = ServiceManager.Read(svcName);
            Check(si != null && si.Start == 2, "restored service Start auto(2)", si == null ? "" : si.Start.ToString());
            foreach (StartupItem i in Active()) if (i.ServiceName == svcName) it = i;
            Check(it != null && it.Enabled, "restored service active again");
        }
        r = Store.Edit(it, new NewItemSpec { Name = name + " Edited", Executable = @"C:\Windows\System32\calc.exe", Arguments = "--edited", Description = "edited svc" });
        Check(r.Success, "edit service", r.Message);
        si = ServiceManager.Read(svcName);
        Check(si != null && si.ImagePath.ToLower().Contains("calc.exe") && si.ImagePath.Contains("--edited"), "service ImagePath updated", si == null ? "" : si.ImagePath);
        Check(si != null && si.DisplayName == name + " Edited", "service display name updated", si == null ? "" : si.DisplayName);
        r = Store.Delete(it); Check(r.Success, "delete service", r.Message);
        Check(!ServiceManager.Exists(svcName), "service removed");
        LedgerRecord rec = LastRecord("\u5220\u9664", name);
        r = Store.Undo(rec == null ? "" : rec.Id); Check(r.Success, "undo delete service", r.Message);
        si = ServiceManager.Read(svcName);
        Check(si != null && si.Start == 2, "service recreated by undo", r.Message);
        if (si != null) Check(si.ImagePath.ToLower().Contains("calc.exe"), "recreated ImagePath intact", si.ImagePath);
        try { string e1; ServiceManager.Delete(svcName, out e1); } catch { }

        // undo add path
        string name2 = tag + "-Svc2";
        string svc2 = NameUtil.SanitizeServiceName(name2);
        r = Store.Add(new NewItemSpec { Name = name2, Kind = ItemKind.Service, Executable = @"C:\Windows\System32\notepad.exe", ServiceStart = 3 });
        Check(r.Success, "add second service", r.Message);
        LedgerRecord addRec = LastRecord("\u6DFB\u52A0", name2);
        r = Store.Undo(addRec == null ? "" : addRec.Id); Check(r.Success, "undo add service", r.Message);
        Check(!ServiceManager.Exists(svc2), "undo add removed service");
        settings.IncludeServices = false;
    }

    static void TestStealthRun(ItemKind kind, string hive, string view, string suffix)
    {
        Console.WriteLine("== TaskManagerHidden " + kind + " ==");
        string name = tag + "-" + suffix;
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = kind, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--stealth-arg" });
        Check(r.Success, "add item", r.Message);
        StartupItem it = Find(kind, name);
        Check(it != null && !it.TaskManagerHidden, "normal item before conversion");
        if (it == null) return;
        r = Store.HideFromTaskManager(it);
        Check(r.Success, "convert to Task Manager hidden", r.Message);
        if (r.Success)
        {
            StartupItem st = Find(kind, name);
            Check(st != null && st.TaskManagerHidden && st.Enabled, "visible as TaskManagerHidden and still enabled");
            Check(!RunValuePresent(hive, view, name), "original Run value removed (Task Manager startup list no longer enumerates it)");
            Check(st != null && TaskManager.Exists(st.StealthTaskPath), "logon task created under Hidden folder", st == null ? "" : st.StealthTaskPath);
            Check(st != null && st.StealthTaskPath.StartsWith("\\DesktopUPsetting\\Hidden\\"), "hidden task lives in own subfolder");
            bool rawTaskRow = false;
            foreach (StartupItem x in Active()) if (x.Kind == ItemKind.ScheduledTask && x.TaskPath == (st == null ? "" : st.StealthTaskPath)) rawTaskRow = true;
            Check(!rawTaskRow, "hidden task not exposed as a normal scheduled task row");
            OpResult g = Store.Disable(st); Check(!g.Success, "disable blocked while TaskManagerHidden");
            g = Store.Edit(st, new NewItemSpec { Name = name, Executable = @"C:\Windows\System32\calc.exe" }); Check(!g.Success, "edit blocked while TaskManagerHidden");
            string tp = st.StealthTaskPath;
            r = Store.RestoreFromStealth(st);
            Check(r.Success, "restore from stealth", r.Message);
            StartupItem back = Find(kind, name);
            Check(back != null && !back.TaskManagerHidden && back.Enabled, "item visible again and enabled");
            Check(RunValuePresent(hive, view, name), "original Run value written back");
            Check(!TaskManager.Exists(tp), "hidden logon task removed");
            Check(Store.LoadStealth().Count == 0, "stealth record removed");
            r = Store.HideFromTaskManager(back);
            Check(r.Success, "convert again for undo test", r.Message);
            LedgerRecord rec = LastRecord("任务管理器隐藏", name);
            r = Store.Undo(rec == null ? "" : rec.Id);
            Check(r.Success, "undo TaskManagerHidden", r.Message);
            back = Find(kind, name);
            Check(back != null && !back.TaskManagerHidden && back.Enabled && RunValuePresent(hive, view, name), "undo restored original Run item");
            Check(Store.LoadStealth().Count == 0 && !TaskManager.Exists(tp), "undo removed hidden task and stealth record");
        }
        CleanupRun(hive, view, name, kind);
    }

    static void TestStealthFolder(ItemKind kind, string suffix)
    {
        Console.WriteLine("== TaskManagerHidden " + kind + " ==");
        string name = tag + "-" + suffix;
        string folder = kind == ItemKind.UserStartupFolder ? ShortcutManager.UserStartupFolder : ShortcutManager.CommonStartupFolder;
        string lnk = Path.Combine(folder, name + ".lnk");
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = kind, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--lnk-arg", WorkingDirectory = @"C:\Windows", Description = "stealth folder test" });
        Check(r.Success, "add folder shortcut", r.Message);
        StartupItem it = Find(kind, name);
        Check(it != null, "shortcut visible");
        if (it != null)
        {
            r = Store.HideFromTaskManager(it);
            Check(r.Success, "convert shortcut to Task Manager hidden", r.Message);
            if (r.Success)
            {
                Check(!File.Exists(lnk), "shortcut removed from startup folder");
                StartupItem st = Find(kind, name);
                Check(st != null && st.TaskManagerHidden && st.Enabled, "listed as TaskManagerHidden shortcut");
                string tp = st == null ? "" : st.StealthTaskPath;
                Check(TaskManager.Exists(tp), "logon task exists for converted shortcut", tp);
                try
                {
                    string xml = TaskManager.GetXml(tp);
                    Check(xml.IndexOf("notepad.exe", StringComparison.OrdinalIgnoreCase) >= 0 && xml.IndexOf("--lnk-arg") >= 0 && xml.IndexOf("C:\\Windows") >= 0, "logon task preserves target, arguments and working directory");
                }
                catch (Exception ex) { Check(false, "read hidden task xml", ex.Message); }
                r = Store.RestoreFromStealth(st);
                Check(r.Success, "restore shortcut from stealth", r.Message);
                Check(File.Exists(lnk) && Find(kind, name) != null, "shortcut restored to startup folder");
                Check(!TaskManager.Exists(tp) && Store.LoadStealth().Count == 0, "hidden task removed after restore");
            }
        }
        try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
        string ah, asub;
        if (Approved.Locate(kind, out ah, out asub)) Approved.DeleteValue(ah, asub, name + ".lnk");
    }

    static void TestStealthRejectsDisabled()
    {
        Console.WriteLine("== TaskManagerHidden guards ==");
        string name = tag + "-Guard";
        OpResult r = Store.Add(new NewItemSpec { Name = name, Kind = ItemKind.UserRun, Executable = @"C:\Windows\System32\notepad.exe" });
        StartupItem it = Find(ItemKind.UserRun, name);
        if (it != null)
        {
            Store.Disable(it);
            it = Find(ItemKind.UserRun, name);
            r = Store.HideFromTaskManager(it);
            Check(!r.Success, "disabled item rejected for TaskManager hidden", r.Message);
            Check(Store.LoadStealth().Count == 0 && RunValuePresent("HKCU", "64", name), "rejected conversion leaves item untouched");
        }
        CleanupRun("HKCU", "64", name, ItemKind.UserRun);

        r = Store.Add(new NewItemSpec { Name = tag + "-GuardTask", Kind = ItemKind.ScheduledTask, Executable = @"C:\Windows\System32\notepad.exe", TaskMode = 0 });
        StartupItem t = Find(ItemKind.ScheduledTask, tag + "-GuardTask");
        if (t != null)
        {
            r = Store.HideFromTaskManager(t);
            Check(!r.Success, "scheduled task rejected (already not listed in Task Manager)", r.Message);
            try { TaskManager.Delete(t.TaskPath); } catch { }
        }
    }

    static void TestStealthUninstallRestore()
    {
        Console.WriteLine("== TaskManagerHidden uninstall restore ==");
        string nameR = tag + "-UninsRun";
        string nameF = tag + "-UninsFolder";
        string folder = ShortcutManager.UserStartupFolder;
        string lnk = Path.Combine(folder, nameF + ".lnk");
        OpResult r1 = Store.Add(new NewItemSpec { Name = nameR, Kind = ItemKind.UserRun, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--unins" });
        OpResult r2 = Store.Add(new NewItemSpec { Name = nameF, Kind = ItemKind.UserStartupFolder, Executable = @"C:\Windows\System32\notepad.exe", Arguments = "--unins-folder" });
        Check(r1.Success && r2.Success, "add two items for uninstall restore");
        StartupItem itR = Find(ItemKind.UserRun, nameR);
        StartupItem itF = Find(ItemKind.UserStartupFolder, nameF);
        if (itR != null && itF != null)
        {
            OpResult s1 = Store.HideFromTaskManager(itR);
            OpResult s2 = Store.HideFromTaskManager(itF);
            Check(s1.Success && s2.Success, "convert both to TaskManagerHidden");
            Check(!RunValuePresent("HKCU", "64", nameR) && !File.Exists(lnk) && Store.LoadStealth().Count == 2, "originals removed and two stealth records exist");
            string tpR = "", tpF = "";
            foreach (StartupItem x in Active())
            {
                if (x.TaskManagerHidden && x.Name == nameR) tpR = x.StealthTaskPath;
                if (x.TaskManagerHidden && x.Name == nameF) tpF = x.StealthTaskPath;
            }
            string summary = Store.RestoreAllStealthForUninstall();
            Check(summary.StartsWith("restored=2 failed=0"), "restore-all summary", summary);
            Check(RunValuePresent("HKCU", "64", nameR) && File.Exists(lnk), "both originals restored by uninstall helper");
            Check(!TaskManager.Exists(tpR) && !TaskManager.Exists(tpF), "both hidden logon tasks deleted");
            Check(Store.LoadStealth().Count == 0, "stealth records cleared");
            Check(Find(ItemKind.UserRun, nameR) != null && Find(ItemKind.UserStartupFolder, nameF) != null, "restored items visible in scan again");
        }
        CleanupRun("HKCU", "64", nameR, ItemKind.UserRun);
        try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
        string ah, asub;
        if (Approved.Locate(ItemKind.UserStartupFolder, out ah, out asub)) Approved.DeleteValue(ah, asub, nameF + ".lnk");
    }

    static int Main()
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        Environment.SetEnvironmentVariable("DESKTOPUPSETTING_DATA", testDataDir);
        Console.WriteLine("DesktopUPsetting core tests | tag=" + tag + " | data=" + testDataDir);
        try
        {
            Console.WriteLine("== Baseline scan ==");
            AppSettings def = new AppSettings();
            List<string> errs;
            List<StartupItem> baseItems = Store.GetActiveItems(def, out errs);
            int nRun = 0, nFolder = 0, nTask = 0;
            foreach (StartupItem i in baseItems) { if (i.Kind == ItemKind.ScheduledTask) nTask++; else if (i.Kind == ItemKind.UserStartupFolder || i.Kind == ItemKind.CommonStartupFolder) nFolder++; else nRun++; }
            Console.WriteLine("  active total=" + baseItems.Count + " run=" + nRun + " folder=" + nFolder + " tasks=" + nTask + " errors=" + errs.Count);
            foreach (string e in errs) Console.WriteLine("  scan error: " + e);
            Check(errs.Count == 0, "scan completed without errors", string.Join("; ", errs.ToArray()));
            Check(nRun > 0, "registry Run items discovered");
            foreach (StartupItem i in baseItems.Take(12)) Console.WriteLine("    - [" + i.Kind + "] " + i.Name + " | " + i.StateLabel + " | " + i.Executable + " " + i.Arguments);
            settings.IncludeServices = true;
            List<StartupItem> svcItems = Store.GetActiveItems(settings, out errs);
            int nSvc = svcItems.Count(delegate(StartupItem i) { return i.Kind == ItemKind.Service; });
            Console.WriteLine("  with services: total=" + svcItems.Count + " services=" + nSvc);
            Check(nSvc > 0, "services discovered when enabled");
            settings.IncludeServices = false;

            TestRunKind(ItemKind.UserRun, "HKCU", "64", "RunU");
            TestRunKind(ItemKind.MachineRun, "HKLM", "64", "RunM");
            TestRunKind(ItemKind.MachineRun32, "HKLM", "32", "RunM32");
            TestTask(0);
            TestFolderKind(ItemKind.UserStartupFolder, "FolderU");
            TestFolderKind(ItemKind.CommonStartupFolder, "FolderC");
            TestService();

            TestStealthRun(ItemKind.UserRun, "HKCU", "64", "StealthRunU");
            TestStealthRun(ItemKind.MachineRun, "HKLM", "64", "StealthRunM");
            TestStealthRun(ItemKind.MachineRun32, "HKLM", "32", "StealthRunM32");
            TestStealthFolder(ItemKind.UserStartupFolder, "StealthFolderU");
            TestStealthFolder(ItemKind.CommonStartupFolder, "StealthFolderC");
            TestStealthRejectsDisabled();
            TestStealthUninstallRestore();

            Console.WriteLine();
            Console.WriteLine("RESULT: pass=" + pass + " fail=" + fail);
        }
        catch (Exception ex)
        {
            Console.WriteLine("FATAL: " + ex);
            fail++;
        }
        finally
        {
            try { if (Directory.Exists(testDataDir)) Directory.Delete(testDataDir, true); } catch { }
        }
        return fail == 0 ? 0 : 1;
    }
}
