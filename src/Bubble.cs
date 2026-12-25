using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Bua
{
    // הבועה הצפה
    class BubbleForm : Form
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "BuatTirgum";
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer top = new System.Windows.Forms.Timer { Interval = 1500 };
        readonly System.Windows.Forms.Timer spin = new System.Windows.Forms.Timer { Interval = 40 };
        ContextMenuStrip menu; ResultForm result; SelectForm select;
        bool down, moved, hover, busy, hotkeyOk; Point grab, startAt; int px; float angle;

        public BubbleForm()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; Text = "בועת תרגום עצמאית"; Cursor = Cursors.Hand;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Point p = Settings.X == int.MinValue ? new Point(wa.Right - (int)(100 * Native.ScaleAt(wa.Location)), wa.Top + wa.Height / 2) : new Point(Settings.X, Settings.Y);
            px = (int)(Settings.Size * Native.ScaleAt(p));
            Size = new Size(px, px); Location = Clamp(p);
            Icon = MakeIcon(32);
            tray.Icon = MakeIcon(16); tray.Text = "בועת תרגום עצמאית"; tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) StartSelect(); };
            BuildMenu(); tray.ContextMenuStrip = menu;
            top.Tick += delegate { if (Visible && !menu.Visible && select == null && result == null) Native.TopMost(Handle); }; top.Start();
            spin.Tick += delegate { angle += 14; Redraw(); };
            SystemEvents.DisplaySettingsChanged += OnDisplay;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80000 | 0x8000000 | 0x80 | 0x8; return c; }
        }
        void OnDisplay(object s, EventArgs e) { if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { Rescale(); }); }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            hotkeyOk = Native.RegisterHotKey(Handle, 1, 0x0001 | 0x0002 | 0x4000, (uint)Keys.T); // Ctrl+Alt+T
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e); Redraw();
            if (!Settings.Welcomed)
            {
                Settings.Welcomed = true; Settings.Save();
                tray.ShowBalloonTip(8000, "בועת התרגום מוכנה", "לחצו על הבועה וגררו ריבוע סביב הטקסט. לחיצה ימנית על הבועה פותחת את האפשרויות.", ToolTipIcon.Info);
            }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) { StartSelect(); return; }
            base.WndProc(ref m);
        }

        public static Bitmap Draw(int n, bool hover, bool busy, float angle)
        {
            var b = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float m = Math.Max(1f, n * 0.05f); var r = new RectangleF(m, m, n - 2 * m, n - 2 * m);
                using (var sh = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillEllipse(sh, r.X, r.Y + m * 0.7f, r.Width, r.Height);
                using (var br = new SolidBrush(hover ? Color.FromArgb(0, 134, 148) : Theme.Accent)) g.FillEllipse(br, r);
                using (var w = new Pen(Color.White, Math.Max(1f, n * 0.035f))) g.DrawEllipse(w, r);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var f1 = Theme.F(n * 0.42f, FontStyle.Bold)) using (var f2 = Theme.F(n * 0.30f, FontStyle.Bold)) using (var dim = new SolidBrush(Color.FromArgb(205, 255, 255, 255)))
                {
                    g.DrawString("א", f1, Brushes.White, new RectangleF(n * 0.36f, n * 0.10f, n * 0.5f, n * 0.62f), sf);
                    g.DrawString("A", f2, dim, new RectangleF(n * 0.12f, n * 0.40f, n * 0.46f, n * 0.46f), sf);
                }
                if (busy) using (var p = new Pen(Color.FromArgb(255, 196, 61), n * 0.075f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(p, r.X, r.Y, r.Width, r.Height, angle, 100);
            }
            return b;
        }
        static Icon MakeIcon(int n) { using (Bitmap b = Draw(n, false, false, 0)) { return Icon.FromHandle(b.GetHicon()); } }
        void Redraw() { if (IsHandleCreated && Visible) using (Bitmap b = Draw(px, hover || down, busy, angle)) Native.SetLayered(this, b, (byte)(hover || down || busy ? 255 : 215)); }

        Point Clamp(Point p)
        {
            Rectangle wa = Screen.FromPoint(new Point(p.X + px / 2, p.Y + px / 2)).Bounds;
            return new Point(Math.Max(wa.Left, Math.Min(wa.Right - px, p.X)), Math.Max(wa.Top, Math.Min(wa.Bottom - px, p.Y)));
        }
        void Rescale()
        {
            px = (int)(Settings.Size * Native.ScaleAt(new Point(Left + Width / 2, Top + Height / 2)));
            Size = new Size(px, px); Location = Clamp(Location); Redraw();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Redraw(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Redraw(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { down = true; moved = false; grab = Cursor.Position; startAt = Location; Redraw(); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!down) return;
            Point c = Cursor.Position; int dx = c.X - grab.X, dy = c.Y - grab.Y;
            if (!moved && Math.Abs(dx) + Math.Abs(dy) < Math.Max(6, px / 9)) return;
            moved = true; Location = new Point(startAt.X + dx, startAt.Y + dy);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Native.SetForegroundWindow(Handle); menu.Show(Cursor.Position); return; }
            if (!down) return; down = false;
            if (moved) { Rescale(); Settings.X = Left; Settings.Y = Top; Settings.Save(); }
            else StartSelect();
        }

        // ---- סימון ותרגום ----
        public void StartSelect()
        {
            if (select != null) return;
            CloseResult();
            bool vis = Visible; Hide(); Application.DoEvents(); Native.Flush(); Thread.Sleep(50);
            Rectangle vs = SystemInformation.VirtualScreen; Bitmap shot;
            try { shot = Native.Capture(vs); }
            catch (Exception) { if (vis) { Show(); Redraw(); } tray.ShowBalloonTip(5000, "בועת תרגום עצמאית", "לא הצלחתי לצלם את המסך. נסו שוב.", ToolTipIcon.Warning); return; }
            Rectangle picked;
            using (select = new SelectForm(shot, vs)) { select.ShowDialog(); picked = select.Picked; }
            select = null;
            if (vis) { Show(); Native.TopMost(Handle); Redraw(); }
            if (picked.Width > 0)
            {
                Bitmap crop = shot.Clone(new Rectangle(picked.X - vs.X, picked.Y - vs.Y, picked.Width, picked.Height), PixelFormat.Format24bppRgb);
                OpenResult(new ResultForm(this, crop, picked));
            }
            shot.Dispose();
        }
        void OpenResult(ResultForm r)
        {
            result = r; r.FormClosed += delegate { if (result == r) result = null; SetBusy(false); };
            r.Show(); r.Activate();
        }
        void CloseResult() { if (result != null) { ResultForm r = result; result = null; r.Close(); } }
        public void FirstLanguage()
        {
            if (Local.HasHebrew) return;
            Local.Warm(delegate(bool ok) { try { BeginInvoke((MethodInvoker)delegate { tray.ShowBalloonTip(9000, "בועת תרגום עצמאית", ok ? "השפה העברית ירדה למחשב. מעכשיו התרגום מאנגלית עובד גם בלי אינטרנט." : "לא הצלחתי להוריד את השפה העברית. בדקו את האינטרנט, ובתרגום הבא ננסה שוב.", ok ? ToolTipIcon.Info : ToolTipIcon.Warning); }); } catch (InvalidOperationException) { } });
        }
        public void SetBusy(bool b) { busy = b; if (b) spin.Start(); else spin.Stop(); Redraw(); }
        public Bitmap Recapture(Rectangle r)
        {
            bool vis = Visible; Hide(); Application.DoEvents(); Native.Flush(); Thread.Sleep(50);
            try { return Native.Capture(r); } finally { if (vis) { Show(); Redraw(); } }
        }
        public void Wake() { if (!Visible) { Show(); } Rescale(); Native.TopMost(Handle); }

        // ---- תפריט ----
        void BuildMenu()
        {
            menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes, ShowImageMargin = true };
            var go = new ToolStripMenuItem("תרגום אזור במסך", null, delegate { StartSelect(); }); menu.Items.Add(go);
            menu.Items.Add("תרגום טקסט חופשי", null, delegate { CloseResult(); OpenResult(new ResultForm(this, null, Rectangle.Empty)); });
            menu.Items.Add(new ToolStripSeparator());
            var hide = new ToolStripMenuItem("הסתרת הבועה", null, delegate { if (Visible) Hide(); else Wake(); }); menu.Items.Add(hide);
            var size = new ToolStripMenuItem("גודל הבועה"); menu.Items.Add(size);
            foreach (var kv in new Dictionary<string, int> { { "קטנה", 42 }, { "רגילה", 56 }, { "גדולה", 76 } })
            {
                int v = kv.Value; var it = new ToolStripMenuItem(kv.Key, null, delegate { Settings.Size = v; Settings.Save(); Rescale(); }); it.Tag = v; size.DropDownItems.Add(it);
            }
            var view = new ToolStripMenuItem("תצוגת התרגום"); menu.Items.Add(view);
            var under = new ToolStripMenuItem("באדום, מתחת לטקסט המקורי", null, delegate { SetUnder(true); }); view.DropDownItems.Add(under);
            var over = new ToolStripMenuItem("במקום הטקסט המקורי", null, delegate { SetUnder(false); }); view.DropDownItems.Add(over);
            var auto = new ToolStripMenuItem("הפעלה עם ווינדוס", null, delegate { ToggleAuto(); }); menu.Items.Add(auto);
            menu.Items.Add("בדיקת עדכונים (גרסה " + Updater.Show(Updater.Current) + ")", null, delegate { ShowUpdate(null, true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("יציאה", null, delegate { Close(); });
            menu.Opening += delegate
            {
                go.ShortcutKeyDisplayString = hotkeyOk ? "Ctrl+Alt+T" : ""; hide.Text = Visible ? "הסתרת הבועה" : "הצגת הבועה"; auto.Checked = AutoOn(); under.Checked = Settings.Under; over.Checked = !Settings.Under;
                foreach (ToolStripMenuItem i in size.DropDownItems) i.Checked = (int)i.Tag == Settings.Size;
            };
        }
        // ---- עדכונים ----
        UpdateForm upd; Version offered; System.Windows.Forms.Timer look;
        void ShowUpdate(UpdateInfo u, bool check)
        {
            if (upd != null) { upd.Activate(); return; }
            upd = new UpdateForm(u, check, delegate { Close(); }); upd.FormClosed += delegate { upd = null; }; upd.Show(); upd.Activate();
        }
        public void WatchUpdates(bool justUpdated)
        {
            if (justUpdated) tray.ShowBalloonTip(8000, "בועת תרגום עצמאית", "העדכון הושלם. הגרסה עכשיו: " + Updater.Show(Updater.Current), ToolTipIcon.Info);
            look = new System.Windows.Forms.Timer { Interval = 20000 };
            look.Tick += delegate
            {
                look.Interval = 600000; // כל עשר דקות. כל גרסה מוצעת פעם אחת בלבד בכל הפעלה
                var t = new Thread(delegate() { string p; UpdateInfo u = Updater.Check(out p); if (u == null || u.Ver == offered) return; try { BeginInvoke((MethodInvoker)delegate { if (select == null && result == null && upd == null) { offered = u.Ver; ShowUpdate(u, false); } }); } catch (InvalidOperationException) { } }); t.IsBackground = true; t.Start();
            }; look.Start();
        }
        void SetUnder(bool u) { Settings.Under = u; Settings.Save(); if (result != null) result.RefreshView(); }
        static bool AutoOn()
        {
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && string.Equals(k.GetValue(RunName) as string, "\"" + Application.ExecutablePath + "\"", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }
        void ToggleAuto()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (AutoOn()) k.DeleteValue(RunName, false); else k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
            }
            catch { MessageBox.Show("ווינדוס לא אפשר לשנות את ההגדרה הזו.", "בועת תרגום עצמאית"); }
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplay; Native.UnregisterHotKey(Handle, 1); Local.Kill(); tray.Visible = false; tray.Dispose(); base.OnFormClosed(e);
        }
    }

    // מסך הסימון
    class SelectForm : Form
    {
        readonly Bitmap shot, dim; readonly Rectangle vs; Point a; bool drag; Rectangle sel; public Rectangle Picked;
        readonly Rectangle hintBox; readonly Font hintFont; readonly float s;
        const string Hint = "גררו ריבוע סביב הטקסט לתרגום   |   Esc לביטול";

        public SelectForm(Bitmap b, Rectangle v)
        {
            shot = b; vs = v; dim = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dim)) { g.DrawImageUnscaled(b, 0, 0); using (var k = new SolidBrush(Color.FromArgb(105, 8, 20, 28))) g.FillRectangle(k, 0, 0, b.Width, b.Height); }
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            Bounds = v; Cursor = Cursors.Cross; KeyPreview = true; DoubleBuffered = true; Text = "סימון אזור";
            Rectangle scr = Screen.FromPoint(Cursor.Position).Bounds; s = Native.ScaleAt(Cursor.Position); hintFont = Theme.F(16 * s, FontStyle.Bold);
            Size t = TextRenderer.MeasureText(Hint, hintFont); int w = t.Width + (int)(36 * s), h = t.Height + (int)(18 * s);
            hintBox = new Rectangle(scr.Left + (scr.Width - w) / 2 - v.Left, scr.Top + (int)(36 * s) - v.Top, w, h);
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Bounds = vs; Activate(); Native.SetForegroundWindow(Handle); }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Rectangle c = e.ClipRectangle;
            g.DrawImage(dim, c, c, GraphicsUnit.Pixel);
            if (!drag)
            {
                using (var b = new SolidBrush(Theme.Ink)) g.FillRectangle(b, hintBox);
                TextRenderer.DrawText(g, Hint, hintFont, hintBox, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix);
            }
            else if (sel.Width > 0 && sel.Height > 0)
            {
                g.DrawImage(shot, sel, sel, GraphicsUnit.Pixel);
                int t = Math.Max(2, (int)(2 * s));
                using (var p = new Pen(Color.FromArgb(0, 190, 206), t)) g.DrawRectangle(p, sel.X - t / 2f, sel.Y - t / 2f, sel.Width + t, sel.Height + t);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (e.Button == MouseButtons.Left) { drag = true; a = e.Location; sel = new Rectangle(a, Size.Empty); Invalidate(hintBox); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!drag) return;
            Rectangle old = sel; sel = Rectangle.FromLTRB(Math.Min(a.X, e.X), Math.Min(a.Y, e.Y), Math.Max(a.X, e.X), Math.Max(a.Y, e.Y));
            sel.Intersect(new Rectangle(0, 0, vs.Width, vs.Height));
            Rectangle u = Rectangle.Union(old, sel); u.Inflate(8, 8); Invalidate(u);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!drag || e.Button != MouseButtons.Left) return;
            if (sel.Width < 10 || sel.Height < 8) { drag = false; sel = Rectangle.Empty; Invalidate(); return; }
            Picked = new Rectangle(sel.X + vs.X, sel.Y + vs.Y, sel.Width, sel.Height); Close();
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); }
        protected override void Dispose(bool d) { if (d) { dim.Dispose(); hintFont.Dispose(); } base.Dispose(d); }
    }

}
