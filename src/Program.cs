using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using DesktopUPsetting.Core;
using DesktopUPsetting.UI;

namespace DesktopUPsetting
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // Invoked by the Inno Setup uninstaller before files / data are removed:
            // put every Task-Manager-hidden item back to its original startup location and delete its hidden logon task.
            if (args != null && Array.IndexOf(args, "--uninstall-restore") >= 0)
            {
                try
                {
                    string summary = Store.RestoreAllStealthForUninstall();
                    Logger.Info("Uninstall restore: " + summary);
                }
                catch (Exception ex)
                {
                    try { Logger.Error("Uninstall restore failed: " + ex); } catch { }
                }
                return;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Global\\DesktopUPsetting_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("DesktopUPsetting 已经在运行。", "DesktopUPsetting", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                float dpiScale;
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    dpiScale = g.DpiX / 96f;
                }
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                // Never let the layout grow larger than the physical work area.
                float fit = Math.Min(wa.Width / 1280f, wa.Height / 740f);
                float scale = Math.Min(dpiScale, fit);
                if (scale < 0.70f) scale = 0.70f;
                if (scale > 3f) scale = 3f;
                Theme.Init(scale);

                AppPaths.EnsureDirs();
                Logger.Info("App start v" + AppInfo.Version + " | user=" + Environment.UserName + " | dpiScale=" + dpiScale.ToString("0.00") + " | uiScale=" + scale.ToString("0.00") + " | workArea=" + wa.Width + "x" + wa.Height + " | data=" + AppPaths.DataDir);

                AppSettings settings = Store.LoadSettings();
                if (settings.AgreedVersion != AppInfo.Version)
                {
                    using (AgreementDialog dlg = new AgreementDialog(true))
                    {
                        if (dlg.ShowDialog() != DialogResult.OK)
                        {
                            Logger.Info("User declined agreement, exit");
                            return;
                        }
                    }
                    settings.AgreedVersion = AppInfo.Version;
                    Store.SaveSettings(settings);
                }

                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    Logger.Error("Unhandled UI exception: " + e.Exception);
                    try { MessageBox.Show("发生未处理的异常：\r\n" + e.Exception.Message, "DesktopUPsetting", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                    catch { }
                };

                Application.Run(new MainForm(settings));
            }
        }
    }
}
