using System;
using System.Collections.Generic;

namespace DesktopUPsetting.Core
{
    public enum ItemKind
    {
        UserRun = 0,
        MachineRun = 1,
        MachineRun32 = 2,
        UserStartupFolder = 3,
        CommonStartupFolder = 4,
        ScheduledTask = 5,
        Service = 6
    }

    public class StartupItem
    {
        public string Id = "";
        public string Name = "";
        public ItemKind Kind;
        public string Location = "";
        public string CommandLine = "";
        public string Executable = "";
        public string Arguments = "";
        public string WorkingDirectory = "";
        public string User = "";
        public string Description = "";
        public string Publisher = "";
        public string ProductVersion = "";
        public string FileDescription = "";
        public bool SignatureChecked = false;
        public bool SignatureValid = false;
        public bool FileExists = false;
        public bool IsSystem = false;
        public bool Hidden = false;
        public bool TaskManagerHidden = false;
        public string StealthTaskPath = "";
        public bool Enabled = true;
        public string StateDetail = "";
        public string ScheduleInfo = "";
        public string ExtraInfo = "";
        // Raw identity used for operations
        public string ValueName = "";
        public string Hive = "";
        public string SubKey = "";
        public string RegistryView = "64";
        public string FilePath = "";
        public string TaskPath = "";
        public string TaskXml = "";
        public string ServiceName = "";
        public int ServiceStart = -1;
        public bool ServiceDelayed = false;
        public int TaskMode = 0;
        public string BackupId = "";
        public string HiddenAt = "";

        public string KindLabel { get { return Labels.Kind(this.Kind); } }
        public string KindShortLabel { get { return Labels.KindShort(this.Kind); } }
        public string StateLabel
        {
            get
            {
                if (this.Hidden) return "\u5DF2\u9690\u85CF";
                if (this.TaskManagerHidden) return "\u4EFB\u52A1\u7BA1\u7406\u5668\u9690\u85CF";
                return this.Enabled ? "\u5DF2\u542F\u7528" : "\u5DF2\u7981\u7528";
            }
        }
    }

    public class NewItemSpec
    {
        public string Name = "";
        public ItemKind Kind = ItemKind.UserRun;
        public string Executable = "";
        public string Arguments = "";
        public string WorkingDirectory = "";
        public string Description = "";
        public int DelaySeconds = 0;
        public int TaskMode = 0;      // 0 login least, 1 login highest, 2 boot SYSTEM
        public int ServiceStart = 2;  // 2 auto, 3 demand
    }

    public class LedgerRecord
    {
        public string Id = "";
        public string Time = "";
        public string Action = "";
        public string ItemId = "";
        public string ItemName = "";
        public string KindLabel = "";
        public string Detail = "";
        public string BackupId = "";
        public bool CanUndo = false;
        public bool Undone = false;
        public string UndoTime = "";
    }

    public class HiddenRecord
    {
        public string BackupId = "";
        public string ItemId = "";
        public string Name = "";
        public string Kind = "";
        public string Location = "";
        public string HiddenAt = "";
        public string Note = "";
    }

    /// <summary>A registered startup item converted to a logon scheduled task so it keeps autostarting
    /// but no longer appears in Task Manager / Settings startup lists.</summary>
    public class StealthRecord
    {
        public string BackupId = "";
        public string TaskPath = "";
        public string ItemId = "";
        public string Name = "";
        public string Kind = "";
        public string Location = "";
        public string CommandLine = "";
        public string CreatedAt = "";
    }

    public class AppSettings
    {
        public string AgreedVersion = "";
        public bool TouchMode = false;
        public bool ShowAllTasks = false;
        public bool IncludeServices = false;
        public string LastView = "all";
        public int WindowX = -1;
        public int WindowY = -1;
        public int WindowW = 1280;
        public int WindowH = 800;
        public bool WindowMaximized = false;
        public bool SortAsc = true;
        public string SortColumn = "name";
    }

    public static class Labels
    {
        public static string Kind(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.UserRun: return "\u7528\u6237\u6CE8\u518C\u8868 Run";
                case ItemKind.MachineRun: return "\u7CFB\u7EDF\u6CE8\u518C\u8868 Run";
                case ItemKind.MachineRun32: return "\u7CFB\u7EDF\u6CE8\u518C\u8868 Run (32\u4F4D)";
                case ItemKind.UserStartupFolder: return "\u7528\u6237\u542F\u52A8\u6587\u4EF6\u5939";
                case ItemKind.CommonStartupFolder: return "\u516C\u5171\u542F\u52A8\u6587\u4EF6\u5939";
                case ItemKind.ScheduledTask: return "\u8BA1\u5212\u4EFB\u52A1";
                case ItemKind.Service: return "Windows \u670D\u52A1";
            }
            return "\u672A\u77E5";
        }

        public static string KindShort(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.UserRun: return "\u7528\u6237 Run";
                case ItemKind.MachineRun: return "\u7CFB\u7EDF Run";
                case ItemKind.MachineRun32: return "\u7CFB\u7EDF Run (32\u4F4D)";
                case ItemKind.UserStartupFolder: return "\u7528\u6237\u542F\u52A8\u76EE\u5F55";
                case ItemKind.CommonStartupFolder: return "\u516C\u5171\u542F\u52A8\u76EE\u5F55";
                case ItemKind.ScheduledTask: return "\u8BA1\u5212\u4EFB\u52A1";
                case ItemKind.Service: return "Windows \u670D\u52A1";
            }
            return "\u672A\u77E5";
        }

        public static string TaskModeLabel(int mode)
        {
            switch (mode)
            {
                case 0: return "\u8BA1\u5212\u4EFB\u52A1 \u00B7 \u767B\u5F55\u65F6\uFF08\u666E\u901A\u6743\u9650\uFF09";
                case 1: return "\u8BA1\u5212\u4EFB\u52A1 \u00B7 \u767B\u5F55\u65F6\uFF08\u7BA1\u7406\u5458\u63D0\u6743\uFF09";
                case 2: return "\u8BA1\u5212\u4EFB\u52A1 \u00B7 \u5F00\u673A\u65F6\uFF08SYSTEM \u9759\u9ED8\uFF09";
            }
            return "\u8BA1\u5212\u4EFB\u52A1";
        }
    }
}
