using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Bua
{
    // עדכון התוכנה מבפנים: מחליף רק את הקבצים שהשתנו ומפעיל מחדש
    public class UpdateInfo { public Version Ver; public string Notes = "", File, Url, Sha; }

    public static class Updater
    {
        const string App = "buat-tirgum-atzmait", Manifest = "update.json";
        static string Root { get { return Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory); } }
        public static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
        public static string Show(Version v) { return v.Major + "." + v.Minor + (v.Build > 0 ? "." + v.Build : ""); }
        // כתובת אתר העדכונים. ריק = עדכון מקובץ בתיקיית ההורדות
        static string Source { get { try { string f = Path.Combine(Ocr.EngineDir, "update-source.txt"); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; } catch (IOException) { return ""; } } }
        public static bool Online { get { return Source.Length > 0; } }

        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint f, IntPtr t, out IntPtr p);
        static string Downloads
        {
            get
            {
                try { IntPtr p; if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0) { string s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s; } } catch { }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
        }
        static Dictionary<string, object> Json(string s) { return new JavaScriptSerializer().DeserializeObject(s) as Dictionary<string, object>; }
        static string Str(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v as string ?? "" : ""; }
        static string Text(ZipArchiveEntry e) { using (var r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd(); }
        static UpdateInfo Parse(Dictionary<string, object> d) { Version v; if (Str(d, "app") != App || !Version.TryParse(Str(d, "version"), out v)) return null; return new UpdateInfo { Ver = v, Notes = Str(d, "notes"), Url = Str(d, "url"), Sha = Str(d, "sha256") }; }
        static UpdateInfo Peek(string zip)
        {
            try { using (ZipArchive z = ZipFile.OpenRead(zip)) { ZipArchiveEntry e = z.GetEntry(Manifest); if (e == null || e.Length > 1000000) return null; UpdateInfo u = Parse(Json(Text(e))); if (u != null) u.File = zip; return u; } }
            catch (Exception) { return null; } // קובץ שעדיין יורד, או ZIP שאינו שלנו
        }

        // מחזיר את העדכון החדש ביותר, או null אם אין. problem מתמלא אם אתר העדכונים לא זמין
        public static UpdateInfo Check(out string problem)
        {
            problem = null; UpdateInfo best = null;
            try { foreach (string f in Directory.GetFiles(Downloads, "*.zip")) { var fi = new FileInfo(f); if (fi.Length > 300000000) continue; UpdateInfo u = Peek(f); if (u != null && u.Ver > Current && (best == null || u.Ver > best.Ver)) best = u; } } catch (Exception) { }
            string src = Source;
            if (src.Length > 0)
                try { using (var w = new WebClient { Encoding = Encoding.UTF8 }) { w.Headers["Cache-Control"] = "no-cache"; UpdateInfo u = Parse(Json(w.DownloadString(src))); if (u != null && u.Url.Length > 0 && u.Ver > Current && (best == null || u.Ver > best.Ver)) best = u; } }
                catch (Exception) { problem = "לא הצלחתי להגיע לאתר העדכונים."; }
            return best;
        }

        static string Hash(byte[] b) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        public static void Apply(UpdateInfo u, Action<string> status)
        {
            string zip = u.File;
            if (zip == null)
            {
                status("מוריד את העדכון…"); byte[] b; try { using (var w = new WebClient()) b = w.DownloadData(u.Url); } catch (WebException) { throw new UserError("ההורדה לא הצליחה. בדקו את האינטרנט ונסו שוב."); }
                if (u.Sha.Length != 64 || Hash(b) != u.Sha.ToLowerInvariant()) throw new UserError("קובץ העדכון שירד לא תקין, ולכן לא התקנתי אותו.");
                zip = Path.Combine(Path.GetTempPath(), "bua-update.zip"); File.WriteAllBytes(zip, b);
            }
            status("בודק את הקבצים…");
            var files = new List<KeyValuePair<string, byte[]>>();
            using (ZipArchive z = ZipFile.OpenRead(zip))
            {
                Dictionary<string, object> d = Json(Text(z.GetEntry(Manifest))); UpdateInfo m = Parse(d); if (m == null || m.Ver != u.Ver) throw new UserError("קובץ העדכון לא תקין.");
                foreach (object o in (object[])d["files"])
                {
                    var f = (Dictionary<string, object>)o; string rel = Str(f, "path"), full = Path.GetFullPath(Path.Combine(Root, rel.Replace('/', '\\')));
                    if (rel.Length == 0 || !full.StartsWith(Root, StringComparison.OrdinalIgnoreCase)) throw new UserError("קובץ העדכון לא תקין.");
                    ZipArchiveEntry e = z.GetEntry("files/" + rel); if (e == null) throw new UserError("קובץ העדכון חסר חלקים. הורידו אותו שוב.");
                    using (var ms = new MemoryStream()) { using (Stream s = e.Open()) s.CopyTo(ms); byte[] b = ms.ToArray(); if (Hash(b) != Str(f, "sha256")) throw new UserError("קובץ העדכון פגום. הורידו אותו שוב."); files.Add(new KeyValuePair<string, byte[]>(full, b)); }
                }
            }
            status("מעדכן…"); Local.Kill(); Thread.Sleep(300);
            var done = new List<string>();
            try
            {
                foreach (KeyValuePair<string, byte[]> f in files)
                {   // קובץ פעיל אפשר לשנות לו שם, ולכן שומרים אותו בצד ושמים את החדש במקומו
                    Directory.CreateDirectory(Path.GetDirectoryName(f.Key)); string old = f.Key + ".old"; if (File.Exists(old)) File.Delete(old);
                    if (File.Exists(f.Key)) File.Move(f.Key, old); done.Add(f.Key); File.WriteAllBytes(f.Key, f.Value);
                }
            }
            catch (Exception ex)
            {
                foreach (string f in done) try { if (File.Exists(f + ".old")) { if (File.Exists(f)) File.Delete(f); File.Move(f + ".old", f); } } catch { }
                throw new UserError("העדכון לא הצליח, והגרסה הקודמת נשמרה. " + (ex is UnauthorizedAccessException ? "אין הרשאה לשנות את התיקייה." : ex.Message));
            }
        }
        public static void Restart()
        {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--updated " + Process.GetCurrentProcess().Id) { UseShellExecute = false, WorkingDirectory = Root });
        }
        // בהפעלה: מחכים שהגרסה הקודמת תיסגר, ומנקים אחריה
        public static bool AfterStart(string[] a)
        {
            bool upd = a.Length == 2 && a[0] == "--updated"; int id;
            if (upd && int.TryParse(a[1], out id)) try { using (Process p = Process.GetProcessById(id)) p.WaitForExit(15000); } catch (ArgumentException) { }
            var t = new Thread(delegate() { Thread.Sleep(3000); try { foreach (string f in Directory.GetFiles(Root, "*.old", SearchOption.AllDirectories)) try { File.Delete(f); } catch { } } catch { } }); t.IsBackground = true; t.Start();
            return upd;
        }
    }

    class UpdateForm : Form
    {
        readonly Label text = new Label(), notes = new Label(); readonly Button ok = new Button(), no = new Button(); readonly Action quit; UpdateInfo info; readonly float s;
        int Z(int v) { return (int)(v * s); }
        public UpdateForm(UpdateInfo found, bool check, Action close)
        {
            quit = close; s = Native.ScaleAt(Cursor.Position); Text = "עדכון בועת התרגום"; Font = Theme.F(15 * s); AutoScaleMode = AutoScaleMode.None; RightToLeft = RightToLeft.Yes; RightToLeftLayout = true;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; TopMost = true; BackColor = Color.White; ForeColor = Theme.Ink; ClientSize = new Size(Z(460), Z(290));
            text.Font = Theme.F(18 * s, FontStyle.Bold); text.SetBounds(Z(20), Z(18), Z(420), Z(54)); notes.SetBounds(Z(20), Z(78), Z(420), Z(140));
            foreach (Button b in new Button[] { ok, no }) { b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Cursor = Cursors.Hand; }
            ok.BackColor = Theme.Accent; ok.ForeColor = Color.White; ok.SetBounds(Z(20), Z(234), Z(170), Z(40)); no.BackColor = Theme.Soft; no.SetBounds(Z(200), Z(234), Z(120), Z(40));
            ok.Click += delegate { if (info != null) Install(); else Look(); }; no.Click += delegate { Close(); }; Controls.AddRange(new Control[] { text, notes, ok, no }); CancelButton = no;
            if (check) Look(); else Set(found, null);
        }
        void Set(UpdateInfo u, string problem)
        {
            info = u; ok.Visible = no.Visible = true; notes.ForeColor = Theme.Ink;
            if (u != null) { text.Text = "יש עדכון: גרסה " + Updater.Show(u.Ver); notes.Text = "הגרסה שלכם: " + Updater.Show(Updater.Current) + "\n\n" + u.Notes; ok.Text = "עדכון עכשיו"; no.Text = "אחר כך"; }
            else
            {
                text.Text = "התוכנה מעודכנת"; ok.Text = "בדיקה חוזרת"; no.Text = "סגירה";
                notes.Text = "הגרסה שלכם: " + Updater.Show(Updater.Current) + "\n\n" + (problem ?? (Updater.Online ? "בדקתי באתר העדכונים ובתיקיית ההורדות, ואין גרסה חדשה יותר." : "בדקתי בתיקיית ההורדות, ואין שם עדכון חדש יותר. כשמקבלים קובץ עדכון בצ'אט, מורידים אותו ולוחצים כאן שוב. לא צריך לחלץ אותו."));
            }
        }
        void Busy(string t) { text.Text = t; notes.Text = ""; ok.Visible = no.Visible = false; }
        void Bg(Action work, Action<Exception> done)
        {
            IntPtr h = Handle; var th = new Thread(delegate() { Exception e = null; try { work(); } catch (Exception x) { e = x; } try { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) done(e); }); } catch (InvalidOperationException) { } }); th.IsBackground = true; th.Start();
        }
        void Look() { Busy("בודק אם יש עדכון…"); UpdateInfo u = null; string p = null; Bg(delegate { u = Updater.Check(out p); }, delegate { Set(u, p); }); }
        void Install()
        {
            UpdateInfo u = info; Busy("מתחיל בעדכון…");
            Bg(delegate { Updater.Apply(u, delegate(string t) { try { BeginInvoke((MethodInvoker)delegate { text.Text = t; }); } catch (InvalidOperationException) { } }); },
                delegate(Exception e) { if (e == null) { Updater.Restart(); quit(); } else { Set(u, null); notes.ForeColor = Theme.Bad; notes.Text = e is UserError ? e.Message : "משהו השתבש: " + e.Message; } });
        }
    }
}
