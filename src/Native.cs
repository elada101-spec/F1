using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Bua
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; public PT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SZ { public int W, H; public SZ(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT p, ref SZ s, IntPtr src, ref PT sp, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(PT p, int f);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);

        public static void DpiAware()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch { }
            try { SetProcessDPIAware(); } catch { }
        }
        public static float ScaleAt(Point p)
        {
            try { uint x, y; if (GetDpiForMonitor(MonitorFromPoint(new PT(p.X, p.Y), 2), 0, out x, out y) == 0 && x >= 72) return x / 96f; } catch { }
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }
        public static void Round(IntPtr h) { try { int v = 2; DwmSetWindowAttribute(h, 33, ref v, 4); } catch { } }
        public static void Flush() { try { DwmFlush(); DwmFlush(); } catch { } }
        public static void TopMost(IntPtr h) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }

        public static void SetLayered(Form f, Bitmap bmp, byte alpha)
        {
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0)); old = SelectObject(mem, hb);
                var size = new SZ(bmp.Width, bmp.Height); var src = new PT(0, 0); var pos = new PT(f.Left, f.Top);
                var b = new BLEND { Op = 0, Flags = 0, Alpha = alpha, Format = 1 };
                UpdateLayeredWindow(f.Handle, screen, ref pos, ref size, mem, ref src, 0, ref b, 2);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screen);
                if (hb != IntPtr.Zero) { SelectObject(mem, old); DeleteObject(hb); }
                DeleteDC(mem);
            }
        }
        public static Bitmap Capture(Rectangle r)
        {
            var b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            return b;
        }
    }

    static class Theme
    {
        public static readonly Color Ink = Color.FromArgb(24, 38, 48), Muted = Color.FromArgb(96, 112, 122), Line = Color.FromArgb(222, 228, 231),
            Back = Color.White, Soft = Color.FromArgb(243, 246, 247), Accent = Color.FromArgb(0, 110, 122), AccentSoft = Color.FromArgb(221, 240, 242), Bad = Color.FromArgb(170, 50, 30);
        public static Font F(float px, FontStyle s) { return new Font("Segoe UI", px, s, GraphicsUnit.Pixel); }
        public static Font F(float px) { return F(px, FontStyle.Regular); }
    }
}
