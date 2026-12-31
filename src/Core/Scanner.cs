using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DesktopUPsetting.Core
{
    public static class Scanner
    {
        private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static List<StartupItem> Scan(AppSettings settings, out List<string> errors)
        {
            errors = new List<string>();
            List<StartupItem> items = new List<StartupItem>();

            try { ScanRun(items, ItemKind.UserRun, "HKCU", "64", Environment.UserName); }
            catch (Exception ex) { errors.Add("UserRun: " + ex.Message); }
            try { ScanRun(items, ItemKind.MachineRun, "HKLM", "64", "\u6240\u6709\u7528\u6237"); }
            catch (Exception ex) { errors.Add("MachineRun: " + ex.Message); }
            try { ScanRun(items, ItemKind.MachineRun32, "HKLM", "32", "\u6240\u6709\u7528\u6237"); }
            catch (Exception ex) { errors.Add("MachineRun32: " + ex.Message); }
            try { ScanFolder(items, ItemKind.UserStartupFolder, ShortcutManager.UserStartupFolder, Environment.UserName); }
            catch (Exception ex) { errors.Add("UserStartupFolder: " + ex.Message); }
            try { ScanFolder(items, ItemKind.CommonStartupFolder, ShortcutManager.CommonStartupFolder, "\u6240\u6709\u7528\u6237"); }
            catch (Exception ex) { errors.Add("CommonStartupFolder: " + ex.Message); }

            try
            {
                List<TaskEntry> tasks = TaskManager.Scan(settings != null && settings.ShowAllTasks);
                foreach (TaskEntry t in tasks)
                {
                    try { items.Add(FromTask(t)); }
                    catch (Exception ex) { errors.Add("Task " + t.Path + ": " + ex.Message); }
                }
            }
            catch (Exception ex) { errors.Add("ScheduledTask: " + ex.Message); }

            if (settings != null && settings.IncludeServices)
            {
                try
                {
                    List<ServiceInfo> svcs = ServiceManager.Enumerate();
                    foreach (ServiceInfo sv in svcs)
                    {
                        try { items.Add(FromService(sv)); }
                        catch (Exception ex) { errors.Add("Service " + sv.Name + ": " + ex.Message); }
                    }
                }
                catch (Exception ex) { errors.Add("Service: " + ex.Message); }
            }

            return items;
        }

        private static void ScanRun(List<StartupItem> items, ItemKind kind, string hive, string view, string user)
        {
            List<string> names = new List<string>();
            List<string> values = new List<string>();
            using (RegistryKey baseKey = Reg.OpenBase(hive, view, false))
            using (RegistryKey key = baseKey.OpenSubKey(RunSubKey, false))
            {
                if (key == null) return;
                foreach (string n in key.GetValueNames())
                {
                    names.Add(n);
                    values.Add(Convert.ToString(key.GetValue(n, "", RegistryValueOptions.DoNotExpandEnvironmentNames)));
                }
            }
            string ah, asub;
            Approved.Locate(kind, out ah, out asub);
            for (int i = 0; i < names.Count; i++)
            {
                string valueName = names[i];
                StartupItem it = new StartupItem();
                it.Kind = kind;
                it.Id = "run|" + hive + "|" + view + "|" + valueName;
                it.Name = string.IsNullOrEmpty(valueName) ? "(\u9ED8\u8BA4)" : valueName;
                it.ValueName = valueName;
                it.Hive = hive;
                it.SubKey = RunSubKey;
                it.RegistryView = view;
                it.Location = hive + "\\" + RunSubKey;
                it.User = user;
                it.CommandLine = values[i] ?? "";
                string exe, args;
                CommandLineUtil.Split(it.CommandLine, out exe, out args);
                it.Executable = CommandLineUtil.NormalizeExePath(exe);
                it.Arguments = args;
                byte[] appr;
                if (Approved.TryRead(ah, asub, valueName, out appr))
                {
                    it.Enabled = Approved.IsEnabled(appr);
                }
                else it.Enabled = true;
                it.StateDetail = it.Enabled ? "\u5DF2\u542F\u7528" : "\u5DF2\u88AB\u4EFB\u52A1\u7BA1\u7406\u5668\u7981\u7528";
                FillExecutableInfo(it);
                it.IsSystem = LooksSystem(it.Executable, it.Publisher);
                items.Add(it);
            }
        }

        private static void ScanFolder(List<StartupItem> items, ItemKind kind, string folder, string user)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            string ah, asub;
            Approved.Locate(kind, out ah, out asub);
            string[] files = Directory.GetFiles(folder, "*.lnk", SearchOption.TopDirectoryOnly);
            foreach (string file in files)
            {
                string leaf = Path.GetFileName(file);
                StartupItem it = new StartupItem();
                it.Kind = kind;
                it.Id = "folder|" + (kind == ItemKind.UserStartupFolder ? "user" : "common") + "|" + leaf;
                it.FilePath = file;
                it.Name = Path.GetFileNameWithoutExtension(leaf);
                it.Location = folder;
                it.User = user;
                string target, args, workdir, desc;
                ShortcutManager.ReadShortcut(file, out target, out args, out workdir, out desc);
                it.Executable = CommandLineUtil.NormalizeExePath(target);
                it.Arguments = args ?? "";
                it.WorkingDirectory = workdir ?? "";
                it.Description = desc ?? "";
                it.CommandLine = string.IsNullOrEmpty(it.Executable) ? file : CommandLineUtil.BuildCommand(it.Executable, it.Arguments);
                byte[] appr;
                if (Approved.TryRead(ah, asub, leaf, out appr)) it.Enabled = Approved.IsEnabled(appr);
                else it.Enabled = true;
                it.StateDetail = it.Enabled ? "\u5DF2\u542F\u7528" : "\u5DF2\u88AB\u4EFB\u52A1\u7BA1\u7406\u5668\u7981\u7528";
                FillExecutableInfo(it);
                it.IsSystem = LooksSystem(it.Executable, it.Publisher);
                items.Add(it);
            }
        }

        public static StartupItem FromTask(TaskEntry t)
        {
            StartupItem it = new StartupItem();
            it.Kind = ItemKind.ScheduledTask;
            it.Id = "task|" + t.Path;
            it.Name = t.Name;
            it.TaskPath = t.Path;
            it.TaskXml = t.Xml;
            it.TaskMode = t.TaskMode;
            it.Location = t.Path;
            it.Arguments = t.Arguments ?? "";
            it.WorkingDirectory = t.WorkingDirectory ?? "";
            it.Description = t.Description ?? "";
            it.ExtraInfo = t.Author ?? "";
            it.ScheduleInfo = t.TriggerSummary + (t.TaskMode == 1 ? " \u00B7 \u6700\u9AD8\u6743\u9650" : (t.TaskMode == 2 ? " \u00B7 SYSTEM" : ""));
            if (!string.IsNullOrEmpty(t.Command))
            {
                string exe, inlineArgs;
                CommandLineUtil.Split(t.Command, out exe, out inlineArgs);
                it.Executable = CommandLineUtil.NormalizeExePath(exe);
                if (string.IsNullOrEmpty(it.Arguments) && !string.IsNullOrEmpty(inlineArgs)) it.Arguments = inlineArgs;
                it.CommandLine = CommandLineUtil.BuildCommand(it.Executable, it.Arguments);
            }
            it.Enabled = t.Enabled;
            it.User = DisplayUser(t.UserId);
            it.IsSystem = t.IsSystem;
            it.StateDetail = (t.Enabled ? "\u5DF2\u542F\u7528" : "\u5DF2\u7981\u7528") + " \u00B7 " + t.TriggerSummary + (t.TaskMode == 1 ? " \u00B7 \u63D0\u6743" : (t.TaskMode == 2 ? " \u00B7 SYSTEM" : ""));
            FillExecutableInfo(it);
            if (LooksSystem(it.Executable, it.Publisher)) it.IsSystem = true;
            return it;
        }

        public static StartupItem FromService(ServiceInfo sv)
        {
            StartupItem it = new StartupItem();
            it.Kind = ItemKind.Service;
            it.Id = "service|" + sv.Name;
            it.ServiceName = sv.Name;
            it.Name = string.IsNullOrEmpty(sv.DisplayName) ? sv.Name : sv.DisplayName;
            it.ExtraInfo = sv.Name;
            it.Location = "HKLM\\SYSTEM\\CurrentControlSet\\Services\\" + sv.Name;
            it.CommandLine = sv.ImagePath ?? "";
            it.Description = sv.Description ?? "";
            it.User = string.IsNullOrEmpty(sv.ObjectName) ? "LocalSystem" : sv.ObjectName;
            it.ServiceStart = sv.Start;
            it.ServiceDelayed = sv.Delayed;
            string exe, args;
            CommandLineUtil.Split(it.CommandLine, out exe, out args);
            it.Executable = CommandLineUtil.NormalizeExePath(exe);
            it.Arguments = args;
            it.Enabled = sv.Start != 4;
            string st = sv.Start == 2 ? (sv.Delayed ? "\u81EA\u52A8\uFF08\u5EF6\u8FDF\uFF09" : "\u81EA\u52A8") : (sv.Start == 3 ? "\u624B\u52A8" : "\u5DF2\u7981\u7528");
            it.StateDetail = "\u542F\u52A8\u7C7B\u578B\uFF1A" + st;
            FillExecutableInfo(it);
            it.IsSystem = LooksSystem(it.Executable, it.Publisher) || (it.Executable.IndexOf("svchost.exe", StringComparison.OrdinalIgnoreCase) >= 0);
            return it;
        }

        public static void FillExecutableInfo(StartupItem it)
        {
            it.Publisher = "";
            it.ProductVersion = "";
            it.FileDescription = "";
            it.SignatureChecked = false;
            it.SignatureValid = false;
            it.FileExists = false;
            if (string.IsNullOrEmpty(it.Executable)) return;
            string exe = it.Executable;
            try
            {
                it.FileExists = File.Exists(exe);
                if (!it.FileExists) return;
                try
                {
                    FileVersionInfo vi = FileVersionInfo.GetVersionInfo(exe);
                    it.Publisher = (vi.CompanyName ?? "").Trim();
                    it.ProductVersion = (vi.ProductVersion ?? vi.FileVersion ?? "").Trim();
                    it.FileDescription = (vi.FileDescription ?? vi.ProductName ?? "").Trim();
                }
                catch { }
                it.SignatureChecked = true;
                try
                {
                    X509Certificate cert = X509Certificate.CreateFromSignedFile(exe);
                    it.SignatureValid = cert != null;
                    if (it.SignatureValid && string.IsNullOrEmpty(it.Publisher))
                    {
                        Match m = Regex.Match(cert.Subject ?? "", @"CN=([^,]+)");
                        if (m.Success) it.Publisher = m.Groups[1].Value.Trim();
                    }
                }
                catch { it.SignatureValid = false; }
            }
            catch { it.FileExists = false; }
        }

        public static bool LooksSystem(string exe, string publisher)
        {
            if (!string.IsNullOrEmpty(publisher) && publisher.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(exe))
            {
                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (!string.IsNullOrEmpty(win) && exe.StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static string DisplayUser(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return "\u5F53\u524D\u7528\u6237";
            if (string.Equals(userId, "S-1-5-18", StringComparison.OrdinalIgnoreCase)) return "SYSTEM";
            if (string.Equals(userId, "S-1-5-19", StringComparison.OrdinalIgnoreCase)) return "LOCAL SERVICE";
            if (string.Equals(userId, "S-1-5-20", StringComparison.OrdinalIgnoreCase)) return "NETWORK SERVICE";
            if (userId.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    SecurityIdentifier sid = new SecurityIdentifier(userId);
                    return sid.Translate(typeof(NTAccount)).Value;
                }
                catch { return userId; }
            }
            return userId;
        }
    }
}
