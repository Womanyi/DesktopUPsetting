using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DesktopUPsetting.Core
{
    public static class AppInfo
    {
        public const string AppName = "DesktopUPsetting";
        public const string AppTitle = "DesktopUPsetting \u00B7 \u661F\u542F";
        public const string AppNameZh = "\u661F\u542F \u00B7 \u5F00\u673A\u81EA\u542F\u52A8\u7BA1\u5BB6";
        public const string Version = "1.1.0";
        public const string Author = "ManYi\uFF08LuLu\uFF09";
        public const string AuthorShort = "LuLu";
        public const string Email = "womanyi2023@outlook.com";
        public const string License = "GPL-3.0";
        public const string GitHubUrl = "https://github.com/Womanyi/DesktopUPsetting";
    }

    public static class AppPaths
    {
        private static string _dataDir;

        public static string DataDir
        {
            get
            {
                if (_dataDir != null) return _dataDir;
                string overrideDir = Environment.GetEnvironmentVariable("DESKTOPUPSETTING_DATA");
                if (!string.IsNullOrEmpty(overrideDir))
                {
                    Directory.CreateDirectory(overrideDir);
                    _dataDir = overrideDir;
                    return _dataDir;
                }
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppInfo.AppName);
                try
                {
                    Directory.CreateDirectory(p);
                    _dataDir = p;
                    return _dataDir;
                }
                catch { }
                p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.AppName);
                Directory.CreateDirectory(p);
                _dataDir = p;
                return _dataDir;
            }
        }

        public static string BackupsDir { get { return Path.Combine(DataDir, "backups"); } }
        public static string LogsDir { get { return Path.Combine(DataDir, "logs"); } }
        public static string HiddenFile { get { return Path.Combine(DataDir, "hidden.json"); } }
        public static string StealthFile { get { return Path.Combine(DataDir, "stealth.json"); } }
        public static string LedgerFile { get { return Path.Combine(DataDir, "ledger.jsonl"); } }
        public static string SettingsFile { get { return Path.Combine(DataDir, "settings.json"); } }

        public static void EnsureDirs()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(BackupsDir);
            Directory.CreateDirectory(LogsDir);
        }
    }

    public static class Json
    {
        private static JavaScriptSerializer New()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            return s;
        }
        public static string Serialize(object o)
        {
            return New().Serialize(o);
        }
        public static T Deserialize<T>(string text)
        {
            return New().Deserialize<T>(text);
        }
    }

    public static class Logger
    {
        private static readonly object Sync = new object();

        public static void Log(string category, string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(AppPaths.LogsDir);
                    string file = Path.Combine(AppPaths.LogsDir, "app-" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + category + "] " + message + "\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void Info(string message) { Log("INFO", message); }
        public static void Error(string message) { Log("ERROR", message); }

        public static string ReadRecentLog(int maxLines)
        {
            try
            {
                string file = Path.Combine(AppPaths.LogsDir, "app-" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                if (!File.Exists(file)) return "";
                string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                int start = Math.Max(0, lines.Length - maxLines);
                StringBuilder sb = new StringBuilder();
                for (int i = start; i < lines.Length; i++) sb.AppendLine(lines[i]);
                return sb.ToString();
            }
            catch { return ""; }
        }
    }

    public static class Reg
    {
        public static RegistryHive HiveOf(string hive)
        {
            return string.Equals(hive, "HKCU", StringComparison.OrdinalIgnoreCase) ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
        }

        public static RegistryView ViewOf(string view)
        {
            return view == "32" ? RegistryView.Registry32 : RegistryView.Registry64;
        }

        public static RegistryKey OpenBase(string hive, string view, bool writable)
        {
            return RegistryKey.OpenBaseKey(HiveOf(hive), ViewOf(view));
        }
    }

    public static class RegValueCodec
    {
        public static string Encode(object value, RegistryValueKind kind)
        {
            if (value == null) return "";
            byte[] bytes;
            switch (kind)
            {
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString:
                    bytes = Encoding.Unicode.GetBytes(Convert.ToString(value));
                    break;
                case RegistryValueKind.MultiString:
                    bytes = Encoding.Unicode.GetBytes(string.Join("\0", (string[])value));
                    break;
                case RegistryValueKind.DWord:
                    bytes = BitConverter.GetBytes(Convert.ToInt32(value));
                    break;
                case RegistryValueKind.QWord:
                    bytes = BitConverter.GetBytes(Convert.ToInt64(value));
                    break;
                case RegistryValueKind.Binary:
                    bytes = (byte[])value;
                    break;
                default:
                    bytes = new byte[0];
                    break;
            }
            return Convert.ToBase64String(bytes);
        }

        public static object Decode(string base64, RegistryValueKind kind)
        {
            byte[] bytes = string.IsNullOrEmpty(base64) ? new byte[0] : Convert.FromBase64String(base64);
            switch (kind)
            {
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString:
                    return Encoding.Unicode.GetString(bytes);
                case RegistryValueKind.MultiString:
                    {
                        string s = Encoding.Unicode.GetString(bytes);
                        return s.Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
                    }
                case RegistryValueKind.DWord:
                    return bytes.Length >= 4 ? BitConverter.ToInt32(bytes, 0) : 0;
                case RegistryValueKind.QWord:
                    return bytes.Length >= 8 ? BitConverter.ToInt64(bytes, 0) : 0L;
                case RegistryValueKind.Binary:
                    return bytes;
                default:
                    return bytes;
            }
        }
    }

    public static class CommandLineUtil
    {
        public static string Expand(string s)
        {
            if (s == null) return "";
            try { return Environment.ExpandEnvironmentVariables(s); }
            catch { return s; }
        }

        public static void Split(string commandLine, out string exe, out string args)
        {
            exe = "";
            args = "";
            if (string.IsNullOrEmpty(commandLine)) return;
            string s = commandLine.Trim();
            if (s.StartsWith("\""))
            {
                int end = s.IndexOf('"', 1);
                if (end > 0)
                {
                    exe = s.Substring(1, end - 1);
                    args = s.Substring(end + 1).Trim();
                    return;
                }
                exe = s.Trim('"');
                return;
            }
            Match m = Regex.Match(s, @"^(.*?\.(?:exe|com|bat|cmd|lnk|scr|ps1|vbs|js|msi|hta))(?=\s|$)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                exe = m.Groups[1].Value;
                args = s.Substring(m.Length).Trim();
                return;
            }
            int sp = s.IndexOf(' ');
            if (sp > 0)
            {
                exe = s.Substring(0, sp);
                args = s.Substring(sp + 1).Trim();
            }
            else
            {
                exe = s;
            }
        }

        public static string BuildCommand(string exe, string args)
        {
            exe = (exe ?? "").Trim().Trim('"');
            if (exe.Length == 0) return (args ?? "").Trim();
            string q = exe.IndexOf(' ') >= 0 ? "\"" + exe + "\"" : exe;
            return string.IsNullOrEmpty(args) || args.Trim().Length == 0 ? q : q + " " + args.Trim();
        }

        public static string NormalizeExePath(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return "";
            string s = exe.Trim().Trim('"');
            if (s.StartsWith(@"\??\")) s = s.Substring(4);
            if (s.StartsWith(@"\\?\")) s = s.Substring(4);
            if (s.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
                s = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), s.Substring(@"\SystemRoot\".Length));
            s = Expand(s);
            return s;
        }
    }

    public static class Proc
    {
        public static int Run(string fileName, string arguments, int timeoutMs, out string output)
        {
            output = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(fileName, arguments);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.Default;
                psi.StandardErrorEncoding = Encoding.Default;
                using (Process p = Process.Start(psi))
                {
                    Task<string> so = p.StandardOutput.ReadToEndAsync();
                    Task<string> se = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        output = (so.IsCompleted ? so.Result : "") + (se.IsCompleted ? se.Result : "");
                        return -1;
                    }
                    p.WaitForExit();
                    output = (so.Result + se.Result).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                output = ex.Message;
                return -2;
            }
        }

        public static string QuoteArg(string value)
        {
            if (value == null) value = "";
            if (value.Length > 0 && value.IndexOfAny(new char[] { ' ', '\t', '"', '&', '^' }) < 0) return value;
            // Escape embedded quotes for CommandLineToArgvW / sc.exe parsing
            string escaped = value.Replace("\"", "\\\"");
            return "\"" + escaped + "\"";
        }
    }

    public static class NameUtil
    {
        public static string SanitizeFileName(string name)
        {
            if (name == null) return "";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            foreach (char c in name.Trim())
            {
                bool bad = false;
                foreach (char ic in invalid) if (ic == c) { bad = true; break; }
                if (c == '\\' || c == '/' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|' || c < 32) bad = true;
                sb.Append(bad ? '_' : c);
            }
            string r = sb.ToString().Trim().TrimEnd('.');
            return r;
        }

        public static string SanitizeServiceName(string name)
        {
            if (name == null) return "";
            string s = name.Trim();
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                if (char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-') sb.Append(c);
                else if (c == ' ') sb.Append('-');
                else sb.Append('_');
            }
            string r = sb.ToString().Trim('-', '_', '.');
            if (r.Length == 0) r = "AppService";
            if (r.Length > 60) r = r.Substring(0, 60);
            return r;
        }
    }
}
