using System;
using System.Drawing;
using System.Windows.Forms;

namespace Bua
{
    // בחירת שפה עם חיפוש
    class LangPicker : Form
    {
        readonly TextBox find = new TextBox(); readonly ListBox list = new ListBox(); readonly bool auto; readonly Action<Lang> done; readonly string cur; bool closing; readonly float s;
        public LangPicker(Rectangle anchor, bool withAuto, string current, float scale, Action<Lang> pick)
        {
            auto = withAuto; done = pick; cur = current; s = scale; int m = (int)(8 * s);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; BackColor = Color.White; KeyPreview = true; Text = "בחירת שפה";
            Size = new Size(Math.Max(anchor.Width, (int)(210 * s)), (int)(330 * s));
            Rectangle wa = Screen.FromRectangle(anchor).WorkingArea; int y = anchor.Bottom + 2; if (y + Height > wa.Bottom) y = Math.Max(wa.Top, anchor.Top - Height - 2);
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, anchor.Right - Width)), y);
            find.Font = Theme.F(15 * s); find.RightToLeft = RightToLeft.Yes; find.BorderStyle = BorderStyle.FixedSingle; find.SetBounds(m, m, Width - 2 * m, 10);
            list.Font = Theme.F(15 * s); list.RightToLeft = RightToLeft.Yes; list.BorderStyle = BorderStyle.None; list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = (int)(28 * s); list.IntegralHeight = false; list.ForeColor = Theme.Ink;
            list.SetBounds(m, find.Bottom + m, Width - 2 * m, Height - find.Bottom - 2 * m);
            list.DrawItem += Item; list.MouseMove += delegate(object o, MouseEventArgs e) { int i = list.IndexFromPoint(e.Location); if (i >= 0 && i < list.Items.Count && i != list.SelectedIndex) list.SelectedIndex = i; };
            list.MouseClick += delegate { Pick(); }; find.TextChanged += delegate { Fill(); };
            Controls.Add(find); Controls.Add(list); Fill();
        }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20000; return c; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Round(Handle); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); find.Focus(); }
        void Fill()
        {
            string q = find.Text.Trim(); list.BeginUpdate(); list.Items.Clear();
            if (auto && (q.Length == 0 || Langs.Auto.Name.Contains(q))) list.Items.Add(Langs.Auto);
            foreach (Lang l in Langs.All) if (q.Length == 0 || l.Name.StartsWith(q)) list.Items.Add(l);
            foreach (Lang l in Langs.All) if (q.Length > 0 && l.Name.Contains(q) && !l.Name.StartsWith(q)) list.Items.Add(l);
            if (q.Length == 0) list.SelectedItem = Langs.ByCode(cur); else if (list.Items.Count > 0) list.SelectedIndex = 0;
            list.EndUpdate();
        }
        void Item(object o, DrawItemEventArgs e)
        {
            if (e.Index < 0) return; bool on = (e.State & DrawItemState.Selected) != 0; var l = (Lang)list.Items[e.Index];
            using (var b = new SolidBrush(on ? Theme.AccentSoft : Color.White)) e.Graphics.FillRectangle(b, e.Bounds);
            Rectangle r = e.Bounds; r.Inflate(-(int)(8 * s), 0);
            TextRenderer.DrawText(e.Graphics, (l.Code == cur ? "✓ " : "") + l.Name, list.Font, r, l.Code == cur ? Theme.Accent : Theme.Ink, TextFormatFlags.RightToLeft | TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        void Pick() { var l = list.SelectedItem as Lang; if (l == null) return; closing = true; Close(); done(l); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            int i = list.SelectedIndex, n = list.Items.Count;
            if (k == Keys.Escape) { closing = true; Close(); return true; }
            if (k == Keys.Enter) { Pick(); return true; }
            if (k == Keys.Down) { if (i < n - 1) list.SelectedIndex = i + 1; return true; }
            if (k == Keys.Up) { if (i > 0) list.SelectedIndex = i - 1; return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!closing && IsHandleCreated) { closing = true; BeginInvoke((MethodInvoker)Close); } }
        protected override void OnPaint(PaintEventArgs e) { using (var p = new Pen(Theme.Line)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
    }
}
