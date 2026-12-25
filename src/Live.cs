using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Bua
{
    // מסגרת דקה סביב האזור שבמעקב. לא מכסה אותו, והעכבר עובר דרכה
    class FrameForm : Form
    {
        public FrameForm(Rectangle area, float s)
        {
            int t = Math.Max(3, (int)(3 * s)); FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; BackColor = Color.FromArgb(200, 0, 0); Text = "מסגרת מעקב";
            Bounds = Rectangle.Inflate(area, t, t); var r = new Region(new Rectangle(0, 0, Width, Height)); r.Exclude(new Rectangle(t, t, area.Width, area.Height)); Region = r;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x8000000 | 0x80 | 0x8 | 0x20; return c; } }
    }

    static class LiveUtil
    {
        static byte[] Bytes(Bitmap b, out int stride)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); byte[] p = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); stride = d.Stride; b.UnlockBits(d); return p;
        }
        // האם משהו בתמונה השתנה באופן שיכול להיות טקסט חדש
        public static bool Changed(Bitmap a, Bitmap b)
        {
            if (a.Size != b.Size) return true; int s1, s2; byte[] p = Bytes(a, out s1), q = Bytes(b, out s2); int n = 0, need = Math.Max(12, a.Width * a.Height / 1500);
            for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) { int i = y * s1 + x * 3; if (Math.Abs(p[i] - q[i]) + Math.Abs(p[i + 1] - q[i + 1]) + Math.Abs(p[i + 2] - q[i + 2]) > 90 && ++n >= need) return true; }
            return false;
        }
        static string Letters(string s) { var b = new StringBuilder(); foreach (char c in s) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c)); return b.ToString(); }
        // אותו טקסט עם טעות קריאה קטנה אינו טקסט חדש
        public static bool Similar(string a, string b)
        {
            a = Letters(a); b = Letters(b); if (a == b) return true; int max = Math.Max(a.Length, b.Length), lim = max / 12; if (lim == 0 || Math.Abs(a.Length - b.Length) > lim || max > 1500) return false;
            var prev = new int[b.Length + 1]; for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++) { var cur = new int[b.Length + 1]; cur[0] = i; for (int j = 1; j <= b.Length; j++) cur[j] = Math.Min(Math.Min(cur[j - 1], prev[j]) + 1, prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)); prev = cur; }
            return prev[b.Length] <= lim;
        }
    }
}
