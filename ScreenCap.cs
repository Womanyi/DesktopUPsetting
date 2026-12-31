using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Small DPI-aware window capture helper used to produce README screenshots.
// Usage: ScreenCap.exe <out.png> [processName]
class ScreenCap
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    static IntPtr _hwnd = IntPtr.Zero;

    struct RECT { public int Left, Top, Right, Bottom; }
    struct POINT { public int X, Y; }

    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.WriteLine("usage: ScreenCap.exe <out.png> [processName]"); return 2; }
        SetProcessDPIAware();
        int x = 0, y = 0, w = 0, h = 0;
        if (args.Length >= 2)
        {
            Process[] ps = Process.GetProcessesByName(args[1]);
            IntPtr hwnd = IntPtr.Zero;
            foreach (Process p in ps)
            {
                if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle.Length > 0) { hwnd = p.MainWindowHandle; break; }
            }
            if (hwnd == IntPtr.Zero) { Console.WriteLine("window not found for " + args[1]); return 3; }
            _hwnd = hwnd;
            RECT wr;
            GetWindowRect(hwnd, out wr);
            x = wr.Left; y = wr.Top; w = wr.Right - wr.Left; h = wr.Bottom - wr.Top;
        }
        else
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            x = b.X; y = b.Y; w = b.Width; h = b.Height;
        }
        if (w <= 0 || h <= 0) { Console.WriteLine("bad bounds"); return 4; }
        using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            bool rendered = false;
            if (_hwnd != IntPtr.Zero)
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try { rendered = PrintWindow(_hwnd, hdc, 2); }
                    finally { g.ReleaseHdc(hdc); }
                }
            }
            if (!rendered)
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(x, y, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                }
            }
            string dir = Path.GetDirectoryName(Path.GetFullPath(args[0]));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            bmp.Save(args[0], ImageFormat.Png);
        }
        Console.WriteLine("captured " + w + "x" + h + " at (" + x + "," + y + ") -> " + args[0]);
        return 0;
    }
}
