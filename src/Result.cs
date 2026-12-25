using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Bua
{
    // חלון התרגום
    class ResultForm : Form
    {
        readonly BubbleForm owner; Bitmap shot; readonly Rectangle area; readonly float s;
        readonly Button src, dst;
        readonly TextBox outBox = new TextBox(), inBox = new TextBox(); readonly Label status = new Label(), inTitle = new Label(), autoNote = new Label();
        readonly TextBox aiBox = new TextBox(); readonly Label aiTitle = new Label(); int aiVersion; bool aiBusy, aiBad, keyMode, lastAsk; readonly Button bConnect; Rectangle aiFrame; volatile bool live; FrameForm frame; readonly Button bLive, bDo, bWhat, bSwap, bClose, bCopy, bSource, bPlace, bRefresh, bAgain; readonly ToolTip tips = new ToolTip();
        PlaceForm place; Job job; volatile int version; bool showSource, loading, sizing; readonly bool free; Rectangle shown; bool showPlace = true;
        int Z(double v) { return (int)Math.Round(v * s); }

        public ResultForm(BubbleForm o, Bitmap b, Rectangle r)
        {
            owner = o; shot = b; area = shown = r; free = b == null; showSource = free;
            s = Native.ScaleAt(free ? Cursor.Position : new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = free; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Back; ForeColor = Theme.Ink; KeyPreview = true; Font = Theme.F(14 * s); Text = "בועת תרגום"; DoubleBuffered = true; Icon = o.Icon;

            src = Btn("", "שפת המקור", delegate { PickLang(true); }); dst = Btn("", "שפת התרגום", delegate { PickLang(false); });
            src.BackColor = dst.BackColor = Theme.Soft; ShowLangs();
            bSwap = Btn("⇄", "החלפה בין השפות", delegate { Swap(); });
            bClose = Btn("✕", "סגירה (Esc)", delegate { Close(); });
            bCopy = Btn("העתקה", "העתקת התרגום", delegate { Copy(); });
            bSource = Btn("טקסט מקור", "הצגת הטקסט שזוהה, עם אפשרות לתקן אותו", delegate { showSource = !showSource; LayoutAll(true); });
            bPlace = Btn("על המסך", "הצגת התרגום על המסך, ליד הטקסט המקורי", delegate { if (live) StopLive(); showPlace = place == null; UpdatePlace(); LayoutAll(true); });
            bRefresh = Btn("רענון", "צילום מחדש של אותו אזור ותרגום", delegate { RefreshShot(); });
            bLive = Btn("מעקב חי", "עוקב אחרי האזור ומתרגם לבד בכל פעם שהטקסט מתחלף", delegate { if (live) StopLive(); else StartLive(); });
            bDo = Btn("✦ מה עושים?", "שולח ל-Claude את האזור שסומן, ומקבל הסבר מה צריך לעשות צעד אחר צעד", delegate { AskClaude(false); });
            bDo.BackColor = Theme.Accent; bDo.ForeColor = Color.White; bDo.Font = Theme.F(15 * s, FontStyle.Bold); bDo.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 134, 148);
            bWhat = Btn("?", "מה יקרה אם לוחצים: Claude מסביר מה עושה כל כפתור באזור שסומן", delegate { AskClaude(true); });
            bWhat.BackColor = Theme.AccentSoft; bWhat.ForeColor = Theme.Accent; bWhat.Font = Theme.F(18 * s, FontStyle.Bold);
            bConnect = Btn("חיבור למנוי שלי", "מתקין את הרכיב הרשמי של Claude אם הוא חסר, ופותח דפדפן להתחברות", delegate { ConnectPlan(); }); bConnect.BackColor = Theme.Accent; bConnect.ForeColor = Color.White; bConnect.Font = Theme.F(15 * s, FontStyle.Bold); bConnect.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 134, 148);
            aiTitle.Font = Theme.F(14 * s, FontStyle.Bold); aiBox.ReadOnly = true; aiBox.Multiline = true; aiBox.BorderStyle = BorderStyle.None; aiBox.BackColor = Theme.Soft; aiBox.Font = Theme.F(16 * s); aiBox.RightToLeft = RightToLeft.Yes; aiBox.TabStop = false;
            bAgain = Btn("תרגום", "תרגום הטקסט שכתוב כאן (Ctrl+Enter)", delegate { TranslateText(); });
            bAgain.BackColor = Theme.Accent; bAgain.ForeColor = Color.White; bAgain.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 134, 148);

            outBox.ReadOnly = true; outBox.Multiline = true; outBox.BorderStyle = BorderStyle.None; outBox.BackColor = Theme.Back; outBox.ForeColor = Theme.Ink; outBox.Font = Theme.F(20 * s); outBox.TabStop = false;
            inBox.Multiline = true; inBox.BorderStyle = BorderStyle.None; inBox.BackColor = Theme.Soft; inBox.ForeColor = Theme.Ink; inBox.Font = Theme.F(15 * s); inBox.ScrollBars = ScrollBars.Vertical; inBox.MaxLength = 20000;
            inBox.RightToLeft = RightToLeft.Yes; inBox.TextChanged += delegate { SetDir(inBox); bDo.Enabled = bWhat.Enabled = CanAsk; };
            status.ForeColor = Theme.Muted; status.Font = Theme.F(15 * s); status.RightToLeft = RightToLeft.Yes; status.BackColor = Theme.Back;
            inTitle.Text = free ? "הטקסט לתרגום" : "טקסט מקור (אפשר לתקן)"; autoNote.Text = "";
            foreach (Label l in new Label[] { inTitle, autoNote, aiTitle }) { l.ForeColor = Theme.Muted; l.Font = Theme.F(13 * s); l.RightToLeft = RightToLeft.Yes; l.BackColor = l == aiTitle ? Theme.Soft : Theme.Back; }
            Controls.AddRange(new Control[] { src, dst, bSwap, bClose, outBox, status, inTitle, inBox, autoNote, bCopy, bSource, bPlace, bRefresh, bAgain, bLive, bDo, bWhat, aiBox, aiTitle, bConnect });
            MouseDown += DragMe; status.MouseDown += DragMe; autoNote.MouseDown += DragMe; inTitle.MouseDown += DragMe;
            ClientSize = new Size(Math.Max(Z(430), Math.Min(Z(620), area.Width)), Z(150));
            LayoutAll(true);
        }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20000; return c; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.Round(Handle); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); if (free) inBox.Focus(); else Start(); }

        void ShowLangs() { src.Text = Langs.ByCode(Settings.Source).Name + "  ▾"; dst.Text = Langs.ByCode(Settings.Target).Name + "  ▾"; }
        void PickLang(bool isSrc)
        {
            Button b = isSrc ? src : dst;
            new LangPicker(b.RectangleToScreen(b.ClientRectangle), isSrc, isSrc ? Settings.Source : Settings.Target, s, delegate(Lang l)
            {
                if (isSrc) { if (l.Code == Settings.Source) return; Settings.Source = l.Code; Settings.Save(); } else { if (l.Code == Settings.Target) return; Settings.SetTarget(l.Code); }
                ShowLangs(); Rerun(isSrc);
            }).Show(this);
        }
        Button Btn(string t, string tip, EventHandler h)
        {
            var b = new Button { Text = t, FlatStyle = FlatStyle.Flat, BackColor = Theme.Back, ForeColor = Theme.Ink, Font = Theme.F(14 * s), Cursor = Cursors.Hand, RightToLeft = RightToLeft.Yes, UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = Theme.AccentSoft; b.Click += h; tips.SetToolTip(b, tip); return b;
        }
        void DragMe(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } }
        static void SetDir(TextBox t)
        {
            RightToLeft r = t.TextLength == 0 || Langs.TextIsRtl(t.Text) ? RightToLeft.Yes : RightToLeft.No;
            if (t.RightToLeft != r) { int p = t.SelectionStart; t.RightToLeft = r; t.SelectionStart = p; }
        }

        void LayoutAll(bool reposition)
        {
            if (sizing) return; sizing = true; SuspendLayout();
            int w = ClientSize.Width, m = Z(14), y = Z(10), ch = Z(32);
            bClose.SetBounds(Z(8), y, Z(32), ch);
            int cw = (w - m - Z(48) - Z(40)) / 2;
            src.SetBounds(w - m - cw, y, cw, ch); bSwap.SetBounds(w - m - cw - Z(38), y, Z(36), ch); dst.SetBounds(w - m - cw - Z(40) - cw, y, cw, ch);
            y += ch + Z(16);
            int inner = w - 2 * m, maxOut = Z(300);
            bool hasOut = outBox.TextLength > 0 && !status.Visible;
            outBox.Visible = hasOut;
            if (status.Visible)
            {
                int h = TextRenderer.MeasureText(status.Text, status.Font, new Size(inner, 9999), TextFormatFlags.WordBreak | TextFormatFlags.RightToLeft).Height + Z(6);
                status.SetBounds(m, y, inner, Math.Max(Z(30), h)); y += status.Height + Z(8);
            }
            else if (hasOut)
            {
                int need = TextRenderer.MeasureText(outBox.Text, outBox.Font, new Size(inner - Z(12), 99999), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + Z(10);
                outBox.ScrollBars = need > maxOut ? ScrollBars.Vertical : ScrollBars.None;
                outBox.SetBounds(m, y, inner, Math.Min(need, maxOut)); y += outBox.Height + Z(6);
            }
            autoNote.Visible = autoNote.Text.Length > 0 && hasOut;
            if (autoNote.Visible) { autoNote.SetBounds(m, y, inner, Z(22)); y += Z(26); }
            inTitle.Visible = inBox.Visible = bAgain.Visible = showSource;
            if (showSource)
            {
                bAgain.SetBounds(m, y, Z(84), Z(30)); inTitle.SetBounds(m + Z(92), y + Z(5), inner - Z(92), Z(22)); y += Z(36);
                inBox.SetBounds(m, y, inner, Z(free ? 130 : 100)); y += inBox.Height + Z(8);
            }
            bDo.SetBounds(w - m - Z(150), y, Z(150), Z(38)); bWhat.SetBounds(w - m - Z(158) - Z(44), y, Z(44), Z(38)); bDo.Enabled = bWhat.Enabled = CanAsk;
            bLive.Visible = !free; bLive.Text = live ? "● עצירת מעקב" : "מעקב חי"; bLive.BackColor = live ? Color.FromArgb(200, 0, 0) : Theme.AccentSoft; bLive.ForeColor = live ? Color.White : Theme.Ink; bLive.SetBounds(m, y, Z(130), Z(38)); outBox.ForeColor = live ? Color.FromArgb(190, 0, 0) : Theme.Ink; bRefresh.Enabled = !live; y += Z(46);
            aiTitle.Visible = aiBox.Visible = aiBox.TextLength > 0;
            if (aiBox.TextLength > 0)
            {
                int top = y; y += Z(8); m += Z(10); inner -= Z(20); aiTitle.SetBounds(m, y, inner, Z(22)); y += Z(26); aiBox.ForeColor = aiBad ? Theme.Bad : aiBusy ? Theme.Muted : Theme.Ink;
                int need = TextRenderer.MeasureText(aiBox.Text, aiBox.Font, new Size(inner - Z(26), 99999), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + Z(14);
                aiBox.ScrollBars = need > Z(250) ? ScrollBars.Vertical : ScrollBars.None; aiBox.SetBounds(m, y, inner, Math.Min(need, Z(250))); y += aiBox.Height + Z(8);
                if (keyMode)
                {
bConnect.SetBounds(m, y, inner, Z(38)); y += Z(46);
                }
                m -= Z(10); inner += Z(20); aiFrame = new Rectangle(m, top, inner - 1, y - top); y += Z(10);
            }
            bConnect.Visible = keyMode && aiBox.TextLength > 0;
            y += Z(4); int bh = Z(34), x = w - m; bar = y;
            foreach (Button b in new Button[] { bCopy, bSource, bPlace, bRefresh })
            {
                b.Visible = !(free && b != bCopy); if (!b.Visible) continue;
                int bw = TextRenderer.MeasureText(b.Text, b.Font).Width + Z(20); x -= bw; b.SetBounds(x, y + Z(7), bw, bh); x -= Z(4);
            }
            bCopy.Enabled = hasOut; bSource.BackColor = showSource ? Theme.AccentSoft : Theme.Back; bPlace.BackColor = showPlace ? Theme.AccentSoft : Theme.Back;
            ClientSize = new Size(w, y + bh + Z(14));
            if (reposition) Position(); ResumeLayout(); Invalidate(); sizing = false;
        }
        int bar; bool userMoved; Point auto_ = new Point(int.MinValue, 0);
        // החלון נפתח ליד הריבוע ולא מסתיר אותו כשיש מקום
        void Position()
        {
            if (auto_.X != int.MinValue && Location != auto_) userMoved = true;
            Rectangle wa = Screen.FromPoint(free ? Cursor.Position : new Point(area.X + area.Width / 2, area.Y + area.Height / 2)).WorkingArea; int g = Z(10); Point p;
            if (userMoved) p = Location;
            else if (free) p = auto_.X != int.MinValue ? auto_ : new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + wa.Height / 4);
            else
            {
                Rectangle area = shown; int cx = area.Right - Width;
                if (area.Bottom + g + Height <= wa.Bottom) p = new Point(cx, area.Bottom + g);
                else if (area.Top - g - Height >= wa.Top) p = new Point(cx, area.Top - g - Height);
                else if (area.Left - g - Width >= wa.Left) p = new Point(area.Left - g - Width, area.Top);
                else if (area.Right + g + Width <= wa.Right) p = new Point(area.Right + g, area.Top);
                else p = new Point(cx, wa.Bottom - Height - g);
            }
            p = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, p.X)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, p.Y)));
            if (userMoved) { Location = new Point(Location.X, Math.Min(Location.Y, Screen.FromControl(this).WorkingArea.Bottom - Height)); auto_ = Location; }
            else { Location = p; auto_ = p; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (aiBox.TextLength > 0) using (var b = new SolidBrush(Theme.Soft)) using (var q = new Pen(Theme.Accent, Math.Max(1, Z(1.5)))) { e.Graphics.FillRectangle(b, aiFrame); e.Graphics.DrawRectangle(q, aiFrame); }
            using (var p = new Pen(Theme.Line)) { e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1); e.Graphics.DrawLine(p, Z(14), bar, ClientSize.Width - Z(14), bar); }
        }

        void Say(string t, bool bad)
        {
            status.Text = t; status.ForeColor = bad ? Theme.Bad : Theme.Muted; status.Visible = t.Length > 0; LayoutAll(true);
        }

        // ---- מעקב חי ----
        void StopLive() { if (!live) return; live = false; version++; if (frame != null) { frame.Close(); frame = null; } LayoutAll(true); }
        void StartLive()
        {
            if (free || live) return; int v = ++version; loading = false; owner.SetBusy(false); live = true; showPlace = false; HidePlace(); frame = new FrameForm(area, s); frame.Show();
            if (job == null) Say("מחכה לטקסט באזור…", false); else LayoutAll(true);
            string src = Settings.Source, dst = Settings.Target, second = Settings.Second, known = job == null || src != "auto" ? null : TessOf(job.Src), shown = job == null ? "" : inBox.Text;
            Rectangle a = area;
            var th = new Thread(delegate()
            {
                Bitmap last = null; int empty = 0; string fix = src == "auto" ? known : TessOf(src);
                try
                {
                    if (src != "auto") Ocr.EnsureModel(Langs.ByCode(src), delegate { });
                    while (live && v == version)
                    {
                        Bitmap b = Native.Capture(a);
                        if (last != null && !LiveUtil.Changed(last, b)) { b.Dispose(); Thread.Sleep(500); continue; }
                        if (last != null) last.Dispose(); last = b;
                        OcrResult o = Ocr.Recognize(b, fix); if (src == "auto" && fix != null && o.Score < 60) o = Ocr.Recognize(b, null);
                        var t = new StringBuilder(); foreach (Para p in o.Paras) t.Append(p.Text).Append(' '); string text = t.ToString().Trim();
                        if (text.Length == 0) { if (++empty == 2) { shown = ""; Ui(v, delegate { Say("מחכה לטקסט באזור…", false); }); } Thread.Sleep(400); continue; }
                        empty = 0; if (LiveUtil.Similar(text, shown)) { Thread.Sleep(300); continue; }
                        Job j = Job.FromParas(o.Paras, src, dst, second, delegate { }); if (src == "auto") fix = TessOf(j.Src); shown = text;
                        var copy = (Bitmap)b.Clone(); Ui(v, delegate { if (shot != null) shot.Dispose(); shot = copy; Done(j); });
                    }
                }
                catch (Exception e) { string m = e is UserError ? e.Message : "המעקב נעצר: " + e.Message; Ui(v, delegate { StopLive(); Say(m, true); }); }
                finally { if (last != null) last.Dispose(); }
            });
            th.IsBackground = true; th.Start();
        }
        static string TessOf(string code) { Lang l = Langs.ByCode(code); return l != null && l.Tess != null && Ocr.Has(l.Tess) ? l.Tess : null; }

        // ---- שאלות ל-Claude ----
        string SourceText { get { return inBox.Text.Trim(); } }
        bool CanAsk { get { return !aiBusy && (SourceText.Length > 0 || shot != null); } }
        void ClearAi() { aiVersion++; aiBusy = aiBad = keyMode = false; aiBox.Text = ""; }
        const string PlanText = "כדי ש-Claude יענה כאן, צריך לחבר פעם אחת את המנוי שכבר יש לכם. לא קונים שום דבר נוסף.\nבלחיצה: יותקן הרכיב הרשמי של Claude אם הוא חסר, ואז ייפתח דפדפן להתחברות.";
        void ConnectPlan()
        {
            if (aiBusy) return; int v = ++aiVersion; aiBusy = true; keyMode = false; showPlace = false; HidePlace(); ShowAi("מתחיל בחיבור…", false);
            var th = new Thread(delegate()
            {
                string err = null; Action<string> st = delegate(string t) { AiUi(v, delegate { ShowAi(t, false); }); };
                try { Claude.Connect(st); } catch (UserError e) { err = e.Message; } catch (Exception e) { err = "משהו השתבש: " + e.Message; }
                AiUi(v, delegate { aiBusy = false; if (err != null) { keyMode = true; ShowAi(err, true); } else { Activate(); AskClaude(lastAsk); } });
            });
            th.IsBackground = true; th.Start();
        }
        void AiUi(int v, MethodInvoker a) { try { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed && v == aiVersion) a(); }); } catch (InvalidOperationException) { } }
        void ShowAi(string t, bool bad) { aiBad = bad; aiBox.Text = t.Replace("\r", "").Replace("\n", "\r\n"); aiBox.Select(0, 0); LayoutAll(true); }
        void AskClaude(bool whatIf)
        {
            if (!CanAsk) return; string text = SourceText; aiTitle.Text = whatIf ? "מה יקרה אם לוחצים" : "מה עושים";
            keyMode = false; lastAsk = whatIf;
            int v = ++aiVersion; Bitmap copy = shot == null ? null : (Bitmap)shot.Clone(); aiBusy = true; ShowAi("Claude בודק את המסך…", false);
            var th = new Thread(delegate()
            {
                string a = null, err = null; bool badKey = false;
                try { a = Claude.Ask(whatIf, copy, text); } catch (Claude.NotConnected) { badKey = true; } catch (UserError e) { err = e.Message; } catch (Exception e) { err = "משהו השתבש: " + e.Message; } finally { if (copy != null) copy.Dispose(); }
                AiUi(v, delegate { aiBusy = false; if (badKey) { keyMode = true; ShowAi(PlanText, false); } else ShowAi(err ?? a, err != null); });
            });
            th.IsBackground = true; th.Start();
        }

        // ---- הרצה ברקע ----
        void Work(Func<Action<string>, Job> f)
        {
            int v = ++version; loading = true; HidePlace(); owner.SetBusy(true); Say(free || shot == null ? "מתרגם…" : "קורא את הטקסט…", false);
            Action<string> st = delegate(string t) { Ui(v, delegate { Say(t, false); }); };
            var th = new Thread(delegate()
            {
                Job j = null; string err = null;
                try { j = f(st); } catch (UserError e) { err = e.Message; } catch (Exception e) { err = "משהו השתבש: " + e.Message; }
                Ui(v, delegate { loading = false; owner.SetBusy(false); if (err != null) { job = null; Say(err, true); } else Done(j); });
            });
            th.IsBackground = true; th.Start();
        }
        void Ui(int v, MethodInvoker a)
        {
            try { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed && v == version) a(); }); } catch (InvalidOperationException) { }
        }
        void Start()
        {
            string a = Settings.Source, b = Settings.Target, c = Settings.Second; var copy = (Bitmap)shot.Clone();
            Work(delegate(Action<string> st) { using (copy) return Job.FromImage(copy, a, b, c, st); });
        }
        void TranslateText()
        {
            string t = inBox.Text.Replace("\r", "").Trim(); if (t.Length == 0) { inBox.Focus(); return; } ClearAi();
            string a = Settings.Source, b = Settings.Target, c = Settings.Second; var ps = new List<Para>();
            foreach (string line in t.Split('\n')) if (line.Trim().Length > 0) ps.Add(new Para { Text = line.Trim() });
            Work(delegate(Action<string> st) { return Job.FromParas(ps, a, b, c, st); });
        }
        void Rerun(bool sourceChanged)
        {
            if (live) { StopLive(); StartLive(); return; }
            if (free) { if (inBox.TextLength > 0) TranslateText(); return; }
            if (sourceChanged || job == null) { Start(); return; }
            // שינוי יעד בלבד: אין צורך לקרוא שוב את התמונה
            string a = Settings.Source == "auto" ? job.Src : Settings.Source, b = Settings.Target, c = Settings.Second; List<Para> ps = job.Paras;
            Work(delegate(Action<string> st) { return Job.FromParas(ps, a, b, c, st); });
        }
        void Swap()
        {
            if (loading) return;
            string from = Settings.Source != "auto" ? Settings.Source : (job != null ? job.Src : Settings.Second), to = Settings.Target;
            Lang lf = Langs.ByCode(from); if (lf == null || lf == Langs.Auto) return;
            if (Langs.Same(lf.Code, to)) lf = Langs.ByCode(Settings.Second);
            bool wasAuto = Settings.Source == "auto";
            Settings.SetTarget(lf.Code); if (!wasAuto || free) Settings.Source = to; Settings.Save();
            ShowLangs();
            if (free && outBox.TextLength > 0) inBox.Text = outBox.Text;
            Rerun(!wasAuto);
        }
        void Done(Job j)
        {
            job = j; var o = new StringBuilder(); var i = new StringBuilder();
            foreach (Para p in j.Paras) { if (o.Length > 0) { o.Append("\r\n"); i.Append("\r\n"); } o.Append(p.Translated); i.Append(p.Text); }
            outBox.RightToLeft = Langs.IsRtl(j.Dst) ? RightToLeft.Yes : RightToLeft.No; outBox.Text = o.ToString(); outBox.Select(0, 0);
            if (!free) inBox.Text = i.ToString();
            Lang ls = Langs.ByCode(j.Src), ld = Langs.ByCode(j.Dst); string note = "";
            if (j.SwappedTarget && ls != null && ld != null) note = "הטקסט כבר ב" + ls.Name + ", ולכן תורגם ל" + ld.Name;
            else if (Settings.Source == "auto" && ls != null) note = "זוהתה שפה: " + ls.Name;
            autoNote.Text = note; status.Visible = false; LayoutAll(true); UpdatePlace(); Position();
        }
        void Copy()
        {
            try { Clipboard.SetDataObject(outBox.Text, true, 5, 80); bCopy.Text = "הועתק ✓"; }
            catch (Exception) { bCopy.Text = "נסו שוב"; }
            LayoutAll(false);
            var t = new System.Windows.Forms.Timer { Interval = 1400 }; t.Tick += delegate { t.Dispose(); if (!IsDisposed) { bCopy.Text = "העתקה"; LayoutAll(false); } }; t.Start();
        }
        void RefreshShot()
        {
            HidePlace(); Hide(); Bitmap b;
            try { b = owner.Recapture(area); } catch (Exception) { Show(); Say("לא הצלחתי לצלם את המסך. נסו שוב.", true); return; }
            shot.Dispose(); shot = b; ClearAi(); inBox.Text = ""; Show(); Activate(); Start();
        }

        // ---- תרגום על גבי המקור ----
        void HidePlace() { if (place != null) { PlaceForm p = place; place = null; p.Close(); } shown = area; }
        public void RefreshView() { showPlace = true; UpdatePlace(); LayoutAll(true); }
        void UpdatePlace()
        {
            HidePlace(); if (free || job == null || !showPlace || loading || job.Paras.Count == 0 || job.Paras[0].LineHeight <= 0) return;
            Bitmap img = Settings.Under ? Painter.PaintUnder(shot, job, s) : Painter.Paint(shot, job, s);
            Rectangle wa = Screen.FromRectangle(area).Bounds, r = new Rectangle(area.X, area.Y, img.Width, img.Height);
            if (r.Height > wa.Height && r.Height > area.Height) { int h = Math.Max(area.Height, wa.Height); r.Width = Math.Max(1, r.Width * h / r.Height); r.Height = h; }
            if (r.Bottom > wa.Bottom) r.Y = Math.Max(Math.Min(area.Y, wa.Top), wa.Bottom - r.Height);
            shown = r; place = new PlaceForm(img, r);
            place.Click += delegate { showPlace = false; HidePlace(); LayoutAll(true); };
            place.Show(); Native.TopMost(Handle); Activate(); Native.SetForegroundWindow(Handle);
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            if (k == (Keys.Control | Keys.Enter) && showSource) { TranslateText(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { live = false; version++; if (frame != null) { frame.Close(); frame = null; } HidePlace(); if (shot != null) shot.Dispose(); tips.Dispose(); base.OnFormClosed(e); }
    }

    class PlaceForm : Form
    {
        readonly Bitmap img;
        public PlaceForm(Bitmap b, Rectangle r)
        {
            img = b; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Bounds = r; Cursor = Cursors.Hand; DoubleBuffered = true; Text = "תרגום על המסך";
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x8000000 | 0x80 | 0x8; return c; } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImage(img, ClientRectangle, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
            using (var p = new Pen(Color.FromArgb(0, 160, 175), 2)) e.Graphics.DrawRectangle(p, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
        }
        protected override void Dispose(bool d) { if (d) img.Dispose(); base.Dispose(d); }
    }

    // מוחק את הטקסט המקורי ומצייר את התרגום באותו מקום ובאותם צבעים
    static class Painter
    {
        // כתב חלק וברווחים אחידים: ציור מוחלק, בלי הצמדה לפיקסלים שיוצרת אותיות משוננות וצפופות
        static Font TextFont(float px)
        {
            var f = new Font("Segoe UI Semibold", px, FontStyle.Regular, GraphicsUnit.Pixel); if (f.Name == "Segoe UI Semibold") return f;
            f.Dispose(); return Theme.F(px, FontStyle.Bold);
        }
        static StringFormat Fmt(bool rtl, bool one)
        {
            var f = new StringFormat(StringFormat.GenericTypographic); f.FormatFlags = (rtl ? StringFormatFlags.DirectionRightToLeft : 0) | (one ? StringFormatFlags.NoWrap : 0); f.Trimming = StringTrimming.None; return f;
        }
        static Size Measure(Graphics g, string t, Font font, int width, bool rtl, bool one)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (StringFormat f = Fmt(rtl, one)) { SizeF z = g.MeasureString(t, font, new SizeF(one ? 99999 : width, 99999), f); return new Size((int)Math.Ceiling(z.Width) + 4, (int)Math.Ceiling(z.Height) + 1); }
        }
        static void Draw(Graphics g, string t, Font font, Rectangle r, Color c, bool rtl, bool one)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (StringFormat f = Fmt(rtl, one)) using (var b = new SolidBrush(c)) g.DrawString(t, font, b, new RectangleF(r.X + 1, r.Y, r.Width - 1, r.Height + font.Size), f);
        }
        public static Bitmap Paint(Bitmap src, Job job, float s)
        {
            var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format24bppRgb); bool rtl = Langs.IsRtl(job.Dst);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
                var cols = new List<Color[]>();
                foreach (Para p in job.Paras)
                {
                    Color[] c = Colors(src, p.Box); cols.Add(c); Rectangle r = p.Box; r.Inflate((int)(2 * s) + 1, (int)(2 * s) + 1);
                    using (var b = new SolidBrush(c[0])) g.FillRectangle(b, r);
                }
                for (int i = 0; i < job.Paras.Count; i++) DrawPara(g, src.Size, job.Paras, i, cols[i], rtl, s);
            }
            return bmp;
        }
        // המקור נשאר כמו שהוא, ומתחת לכל קטע נפתחת שורה עם התרגום באדום
        public static Bitmap PaintUnder(Bitmap src, Job job, float s)
        {
            bool rtl = Langs.IsRtl(job.Dst); int pad = (int)(3 * s), n = job.Paras.Count;
            var ps = new List<Para>(job.Paras); ps.Sort(delegate(Para a, Para b) { return a.Box.Top.CompareTo(b.Box.Top); });
            var at = new Rectangle[n]; var fonts = new Font[n]; var cuts = new List<int[]>(); // {שורה לשכפול, כמה שורות להוסיף}
            int total = 0; Bitmap bmp;
            BitmapData sd = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); int stride = sd.Stride;
            byte[] px = new byte[stride * src.Height]; Marshal.Copy(sd.Scan0, px, 0, px.Length); src.UnlockBits(sd);
            using (var tmp = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(tmp))
                for (int i = 0; i < n; )
                {
                    int j = i + 1, bottom = ps[i].Box.Bottom;
                    while (j < n && ps[j].Box.Top < bottom) { bottom = Math.Max(bottom, ps[j].Box.Bottom); j++; }
                    int cut = FindCut(px, stride, src.Width, src.Height, ps, i, j, bottom, j < n ? ps[j].Box.Top : src.Height, (int)(26 * s)), add = 0;
                    for (int k = i; k < j; k++)
                    {
                        Para p = ps[k]; int left = pad, right = src.Width - pad; bool srcRtl = Langs.TextIsRtl(p.Text);
                        for (int m = i; m < j; m++) { if (m == k) continue; Rectangle o = ps[m].Box; if (o.Left >= p.Box.Right) right = Math.Min(right, (p.Box.Right + o.Left) / 2 - pad); if (o.Right <= p.Box.Left) left = Math.Max(left, (o.Right + p.Box.Left) / 2 + pad); } // כל אחד עד אמצע הרווח, בלי חפיפה
                        fonts[k] = TextFont(Math.Max(18 * s, Math.Min(38 * s, p.LineHeight * 1.15f)));
                        int room = Math.Max(p.Box.Width, p.Lines == 1 ? right - left : srcRtl ? p.Box.Right - left : right - p.Box.Left);
                        if (p.Translated.Length == 0 || p.Translated == p.Text) continue;
                        string lw = ""; foreach (string q in p.Translated.Split(new char[] { ' ' })) if (q.Length > lw.Length) lw = q; // המילה הארוכה חייבת להיכנס שלמה
                        while (fonts[k].Size > 12 * s && Measure(g, lw, fonts[k], 0, rtl, true).Width > room) { float q = fonts[k].Size - Math.Max(1, s); fonts[k].Dispose(); fonts[k] = TextFont(q); }
                        // קודם מנסים ברוחב המקור, ורק אם צריך מתרחבים למקום הפנוי
                        Size z = Measure(g, p.Translated, fonts[k], p.Lines > 1 ? p.Box.Width : room, rtl, false);
                        if (z.Height > p.LineHeight * (p.Lines + 1) * 1.6f) z = Measure(g, p.Translated, fonts[k], room, rtl, false);
                        int w = Math.Min(src.Width, z.Width + 2), x = srcRtl || (rtl && p.Lines > 1 && w <= p.Box.Width) ? p.Box.Right - w : p.Box.Left;
                        if (p.Lines == 1) x = Math.Max(left, Math.Min(right - w, p.Box.Left + (p.Box.Width - w) / 2)); // ממורכז מתחת לכיתוב
                        x = Math.Max(0, Math.Min(src.Width - w, x));
                        int from = Math.Min(cut, p.Box.Bottom + 1); at[k] = new Rectangle(x, from + total + pad / 2, w, z.Height); add = Math.Max(add, from + z.Height + 2 * pad - cut);
                    }
                    cuts.Add(new int[] { cut, add }); total += add; i = j;
                }
            bmp = new Bitmap(src.Width, src.Height + total, PixelFormat.Format24bppRgb);
            BitmapData a1 = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb), b1 = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            byte[] row = new byte[src.Width * 3]; int y2 = 0, c = 0;
            for (int y = 0; y < src.Height; y++)
            {
                Marshal.Copy(new IntPtr(a1.Scan0.ToInt64() + (long)y * a1.Stride), row, 0, row.Length); int times = 1;
                while (c < cuts.Count && cuts[c][0] == y) times += cuts[c++][1];
                while (times-- > 0) Marshal.Copy(row, 0, new IntPtr(b1.Scan0.ToInt64() + (long)(y2++) * b1.Stride), row.Length);
            }
            src.UnlockBits(a1); bmp.UnlockBits(b1);
            using (Graphics g = Graphics.FromImage(bmp))
                for (int k = 0; k < n; k++)
                {
                    if (at[k].Width > 0)
                    {
                        Color bg = Colors(bmp, at[k])[0], red = Color.FromArgb(200, 0, 0);
                        if (Contrast(red, bg) < 4.2)
                        {
                            Color light = Color.FromArgb(255, 105, 105);
                            // רקע שעליו אדום לא נקרא (כחול, תמונה): פס לבן מתחת לתרגום
                            if (Contrast(light, bg) >= 5) red = light;
                            else using (var w = new SolidBrush(Color.White)) { Rectangle q = at[k]; q.Inflate(pad, 1); g.FillRectangle(w, q); }
                        }
                        Draw(g, ps[k].Translated, fonts[k], at[k], red, rtl, false);
                    }
                    fonts[k].Dispose();
                }
            return bmp;
        }
        // בוחר איפה לפתוח רווח: שורה נקייה, בלי לחתוך טקסט או תמונה שנמצאים בצד ובלי לצאת מגבולות הכפתור
        static int FindCut(byte[] px, int st, int w, int h, List<Para> ps, int i, int j, int bottom, int next, int reach)
        {
            int start = Math.Min(h - 1, bottom + 1), end = Math.Min(h - 1, Math.Min(next - 1, bottom + reach));
            for (int k = i; k < j; k++)
            {
                Rectangle b = ps[k].Box;
                for (int y = start + 1; y <= end; y++)
                {
                    long d = 0; for (int x = b.Left * 3; x < b.Right * 3; x++) d += Math.Abs(px[y * st + x] - px[(y - 1) * st + x]);
                    if (d > 10L * b.Width * 3) { end = y - 1; break; }
                }
            }
            int best = start; double cost = double.MaxValue;
            for (int y = start; y <= end; y++)
            {
                double c = (y - start) * 0.4;
                for (int x = 3; x < w * 3; x += 3) if (Math.Abs(px[y * st + x] - px[y * st + x - 3]) + Math.Abs(px[y * st + x + 1] - px[y * st + x - 2]) + Math.Abs(px[y * st + x + 2] - px[y * st + x - 1]) > 60) c++;
                if (c < cost) { cost = c; best = y; }
            }
            return best;
        }
        static void DrawPara(Graphics g, Size full, List<Para> ps, int i, Color[] c, bool rtl, float s)
        {
            Para p = ps[i]; if (p.Translated.Length == 0) return;
            bool srcRtl = Langs.TextIsRtl(p.Text); int pad = (int)(2 * s) + 1; Rectangle free = p.Box; free.Inflate(pad, pad);
            // כמה מקום פנוי יש סביב הפסקה, בלי לדרוס פסקאות אחרות
            int left = pad, right = full.Width - pad, bottom = full.Height;
            for (int k = 0; k < ps.Count; k++)
            {
                if (k == i) continue; Rectangle o = ps[k].Box;
                if (o.Top < free.Bottom && o.Bottom > free.Top) { if (o.Left >= p.Box.Right) right = Math.Min(right, o.Left - 3 * pad); if (o.Right <= p.Box.Left) left = Math.Max(left, o.Right + 3 * pad); }
                if (o.Top >= p.Box.Bottom && o.Left < free.Right && o.Right > free.Left) bottom = Math.Min(bottom, o.Top - pad);
            }
            float max = Math.Max(11 * s, p.LineHeight * (p.Lines > 1 ? 1.05f : 1.1f)), min = Math.Min(max, 10 * s); Rectangle box = free;
            for (float size = max; ; size -= Math.Max(0.5f, size * 0.05f))
            {
                bool last = size <= min; if (last) size = min;
                using (Font font = TextFont(size))
                {
                    Size one = Measure(g, p.Translated, font, 0, rtl, true);
                    if (p.Lines == 1 && one.Width <= Math.Max(free.Width, srcRtl ? free.Right - left : right - free.Left))
                    {
                        int w = Math.Max(one.Width + 2, 1); int x = srcRtl ? free.Right - w : free.Left;
                        // כיתוב קצר נשאר ממורכז כמו במקור (כפתורים)
                        if (w < free.Width) x = free.Left + (free.Width - w) / 2;
                        box = new Rectangle(x, free.Top + (free.Height - one.Height) / 2, w, one.Height); Fill(g, box, free, c[0]);
                        Draw(g, p.Translated, font, box, c[1], rtl, true); return;
                    }
                    int width = p.Lines == 1 ? free.Width : Math.Max(free.Width, Math.Min(free.Width + (int)(12 * s), right - free.Left));
                    Size many = Measure(g, p.Translated, font, width, rtl, false);
                    int room = Math.Max(free.Height, Math.Min(bottom - free.Top, (int)(free.Height * 1.25)));
                    if ((many.Height <= room && many.Width <= width) || last)
                    {
                        box = new Rectangle(free.Left, free.Top, width, last ? Math.Max(room, Math.Min(many.Height, bottom - free.Top)) : many.Height); Fill(g, box, free, c[0]);
                        Draw(g, p.Translated, font, box, c[1], rtl, false); return;
                    }
                }
            }
        }
        static void Fill(Graphics g, Rectangle r, Rectangle done, Color c) { if (!done.Contains(r)) using (var b = new SolidBrush(c)) g.FillRectangle(b, r); }

        static Color[] Colors(Bitmap b, Rectangle r)
        {
            r.Inflate(4, 4); r.Intersect(new Rectangle(0, 0, b.Width, b.Height));
            BitmapData d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); byte[] px = new byte[d.Stride * r.Height];
            Marshal.Copy(d.Scan0, px, 0, px.Length); int st = d.Stride; b.UnlockBits(d);
            var ring = new int[4096]; int rn = 0; long[] rs = new long[3]; var cnt = new int[4096]; var sum = new long[4096, 3]; int n = 0;
            for (int y = 0; y < r.Height; y++) for (int x = 0; x < r.Width; x++)
                { int o = y * st + x * 3, k = (px[o + 2] >> 4) << 8 | (px[o + 1] >> 4) << 4 | px[o] >> 4; cnt[k]++; n++; for (int j = 0; j < 3; j++) sum[k, j] += px[o + j];
                  if (x < 3 || y < 3 || x >= r.Width - 3 || y >= r.Height - 3) { ring[k]++; rn++; for (int j = 0; j < 3; j++) rs[j] += px[o + j]; } }
            int bk = 0; for (int k = 1; k < 4096; k++) if (ring[k] > ring[bk]) bk = k;
            Func<int, Color> avg = delegate(int k) { return Color.FromArgb((int)(sum[k, 2] / cnt[k]), (int)(sum[k, 1] / cnt[k]), (int)(sum[k, 0] / cnt[k])); };
            // הרקע נקבע לפי המסגרת שסביב הטקסט; ברקע מגוון לוקחים ממוצע
            Color bg = ring[bk] * 3 >= rn ? avg(bk) : Color.FromArgb((int)(rs[2] / rn), (int)(rs[1] / rn), (int)(rs[0] / rn)), fg = bg; double best = 0;
            for (int k = 0; k < 4096; k++)
            {
                if (cnt[k] < Math.Max(2, n * 0.006)) continue; Color c = avg(k);
                double q = Contrast(c, bg); if (q > best) { best = q; fg = c; }
            }
            if (best < 4) fg = Contrast(Color.White, bg) > Contrast(Color.Black, bg) ? Color.White : Color.Black;
            return new Color[] { bg, fg };
        }
        static double Lum(Color c) { return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B); }
        static double L(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        static double Contrast(Color a, Color b) { double x = Lum(a) + 0.05, y = Lum(b) + 0.05; return x > y ? x / y : y / x; }
    }
}
