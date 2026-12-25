using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Bua
{
    // ---------- שפות ----------
    public class Lang
    {
        public string Name, Code, Tess;
        public Lang(string n, string c, string t) { Name = n; Code = c; Tess = t; }
        public override string ToString() { return Name; }
    }

    public static class Langs
    {
        public static readonly Lang Auto = new Lang("זיהוי אוטומטי", "auto", null);
        public static readonly List<Lang> All = Build();
        static readonly HashSet<string> Rtl = new HashSet<string> { "iw", "he", "ar", "fa", "ur", "yi", "ps", "sd", "ug", "ckb" };

        static List<Lang> Build()
        {
            // שם | קוד תרגום | קוד זיהוי טקסט
            string raw = "עברית|iw|heb;אנגלית|en|eng;ערבית|ar|ara;רוסית|ru|rus;צרפתית|fr|fra;ספרדית|es|spa;גרמנית|de|deu;איטלקית|it|ita;" +
              "פורטוגזית|pt|por;אוקראינית|uk|ukr;פרסית|fa|fas;טורקית|tr|tur;סינית (פשוטה)|zh-CN|chi_sim;סינית (מסורתית)|zh-TW|chi_tra;יפנית|ja|jpn;" +
              "קוריאנית|ko|kor;הינדי|hi|hin;יוונית|el|ell;אמהרית|am|amh;אוזבקית|uz|uzb;אורדו|ur|urd;אזרית|az|aze;אינדונזית|id|ind;איסלנדית|is|isl;" +
              "אירית|ga|gle;אלבנית|sq|sqi;אסטונית|et|est;אפריקאנס|af|afr;ארמנית|hy|hye;בולגרית|bg|bul;בלארוסית|be|bel;בנגלית|bn|ben;בסקית|eu|eus;" +
              "ברמזית|my|mya;גאורגית|ka|kat;גוג'ראטית|gu|guj;דנית|da|dan;הולנדית|nl|nld;הונגרית|hu|hun;וייטנאמית|vi|vie;ולשית|cy|cym;טאמילית|ta|tam;" +
              "טג'יקית|tg|tgk;טלוגו|te|tel;יידיש|yi|yid;כורדית (קורמנג'י)|ku|kmr;לאו|lo|lao;לטבית|lv|lav;לטינית|la|lat;ליטאית|lt|lit;מלאית|ms|msa;" +
              "מלטית|mt|mlt;מקדונית|mk|mkd;מונגולית|mn|mon;נורווגית|no|nor;נפאלית|ne|nep;סווהילית|sw|swa;סינהלית|si|sin;סלובנית|sl|slv;סלובקית|sk|slk;" +
              "סרבית|sr|srp;פולנית|pl|pol;פיליפינית|tl|fil;פינית|fi|fin;פנג'אבי|pa|pan;פשטו|ps|pus;צ'כית|cs|ces;קזחית|kk|kaz;קטלאנית|ca|cat;" +
              "קירגיזית|ky|kir;קמרית|km|khm;קרואטית|hr|hrv;רומנית|ro|ron;שוודית|sv|swe;תאילנדית|th|tha";
            var l = new List<Lang>();
            foreach (string s in raw.Split(';')) { string[] p = s.Split('|'); l.Add(new Lang(p[0], p[1], p[2])); }
            return l;
        }
        static string Norm(string c)
        {
            if (string.IsNullOrEmpty(c)) return "";
            if (c == "he") return "iw"; if (c == "nb") return "no"; if (c == "fil") return "tl"; if (c == "zh") return "zh-CN";
            return c;
        }
        public static Lang ByCode(string c)
        {
            c = Norm(c);
            if (c == "auto") return Auto;
            foreach (Lang l in All) if (string.Equals(l.Code, c, StringComparison.OrdinalIgnoreCase)) return l;
            return null;
        }
        public static Lang ByTess(string t) { foreach (Lang l in All) if (l.Tess == t) return l; return null; }
        public static bool Same(string a, string b) { return string.Equals(Norm(a), Norm(b), StringComparison.OrdinalIgnoreCase); }
        public static bool IsRtl(string c) { return c != null && Rtl.Contains(c); }
        public static bool TextIsRtl(string s)
        {
            int r = 0, l = 0;
            foreach (char ch in s) { if (ch >= 0x590 && ch <= 0x8FF || ch >= 0xFB1D && ch <= 0xFEFC) r++; else if (char.IsLetter(ch)) l++; }
            return r > l;
        }
    }

    // ---------- הגדרות ----------
    public static class Settings
    {
        public static string Source = "auto", Target = "iw", Second = "en"; 
        public static int X = int.MinValue, Y = int.MinValue, Size = 56;
        public static bool Under = true, Welcomed = false;
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BuatTirgum"); } }
        static string FileName { get { return Path.Combine(Dir, "settings.txt"); } }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FileName)) return;
                foreach (string line in File.ReadAllLines(FileName, Encoding.UTF8))
                {
                    int i = line.IndexOf('='); if (i < 0) continue;
                    string k = line.Substring(0, i), v = line.Substring(i + 1); int n;
                    if (k == "source" && Langs.ByCode(v) != null) Source = v;
                    else if (k == "target" && Langs.ByCode(v) != null && v != "auto") Target = v;
                    else if (k == "second" && Langs.ByCode(v) != null && v != "auto") Second = v;
                    else if (k == "x" && int.TryParse(v, out n)) X = n;
                    else if (k == "y" && int.TryParse(v, out n)) Y = n;
                    else if (k == "size" && int.TryParse(v, out n)) Size = Math.Max(36, Math.Min(96, n));
                    else if (k == "under") Under = v == "1";
                    else if (k == "welcomed") Welcomed = v == "1";
                }
            }
            catch { }
        }
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FileName, new string[] { "source=" + Source, "target=" + Target, "second=" + Second, 
                    "x=" + X, "y=" + Y, "size=" + Size, "under=" + (Under ? "1" : "0"), "welcomed=" + (Welcomed ? "1" : "0") }, Encoding.UTF8);
            }
            catch { }
        }
        public static void SetTarget(string code)
        {
            if (code == Target) return;
            Second = Target; Target = code; Save();
        }
    }

    public class UserError : Exception { public UserError(string m) : base(m) { } }

    // ---------- זיהוי טקסט ----------
    public class Para
    {
        public Rectangle Box; public string Text = ""; public string Translated = ""; public int Lines; public float LineHeight; public double Conf; public int N;
    }
    public class OcrResult
    {
        public List<Para> Paras = new List<Para>(); public double Score; public int Chars; public string Tess;
    }

    public static class Ocr
    {
        public static string EngineDir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine"); } }
        static string Model(string t) { return Path.Combine(Path.Combine(EngineDir, "tessdata"), t + ".traineddata"); }
        public static bool Has(string t) { return t != null && File.Exists(Model(t)); }
        static readonly string[] NonLatin = { "heb", "ara", "fas", "rus", "ukr", "chi_sim", "chi_tra", "jpn", "kor", "hin", "ell", "amh", "bul", "bel", "srp", "mkd", "tha", "kat", "hye", "urd", "yid", "ben" };

        public static void EnsureModel(Lang l, Action<string> status)
        {
            if (Has(l.Tess)) return;
            status("מוריד את " + l.Name + " (פעם אחת בלבד)…");
            string tmp = Model(l.Tess) + ".tmp";
            try
            {
                using (var w = new WebClient()) w.DownloadFile("https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/main/" + l.Tess + ".traineddata", tmp);
                File.Move(tmp, Model(l.Tess));
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
                throw new UserError("לא הצלחתי להוריד את קובץ הזיהוי של " + l.Name + ". בדקו את החיבור לאינטרנט ונסו שוב.");
            }
        }

        public static OcrResult Recognize(Bitmap bmp, string tess)
        {
            if (!File.Exists(Path.Combine(EngineDir, "tesseract.exe")))
                throw new UserError("תיקיית engine חסרה. צריך לחלץ את כל קובץ ה-ZIP לתיקייה ולהפעיל משם.");
            double f = Factor(bmp);
            // מסך תוכנה או אתר: מנקים צבעי רקע של כפתורים. תמונה או וידאו: עובדים על המקור
            byte[] clean = Clean(bmp, f), img = clean ?? Prepare(bmp, f, false);
            OcrResult best;
            if (tess != null) best = Run(img, WithEnglish(tess), f, bmp.Size, 0);
            else
            {
                best = Best(img, f, bmp.Size, new string[] { "eng", "heb", "ara", "rus" });
                if (best.Score < 72)
                {
                    OcrResult b2 = Best(img, f, bmp.Size, new string[] { "chi_sim", "jpn", "kor", "hin", "ell" });
                    if (b2.Score > best.Score + 4) best = b2;
                }
                if (best.Chars > 0 && best.Tess != "eng")
                {
                    OcrResult mix = Run(img, WithEnglish(best.Tess), f, bmp.Size, 0);
                    if (mix.Score >= best.Score - 6) { mix.Tess = best.Tess; best = mix; }
                }
            }
            // רקע מורכב (תמונה, וידאו): ניסיון נוסף עם סף מקומי
            if (best.Score < 70)
            {
                string t = WithEnglish(tess ?? best.Tess ?? "eng");
                OcrResult r = Run(clean != null ? Prepare(bmp, f, false) : Prepare(bmp, f, true), t, f, bmp.Size, 11);
                if (r.Score > best.Score + 3 && r.Chars >= best.Chars / 2) { r.Tess = tess ?? best.Tess ?? "eng"; best = r; }
            }
            // מעבר שני שמחפש טקסט מפוזר (כפתורים, תפריטים) ומשלים מה שהתפספס
            if (bmp.Height >= 40 && best.Chars > 0 && best.Tess != null)
            {
                OcrResult x = Exec(clean ?? Prepare(bmp, f, true), WithEnglish(best.Tess.Split('+')[0]), f, bmp.Size, 11);
                foreach (Para p in x.Paras)
                {
                    bool hit = p.Conf < 70 || p.Text.Length < 2; Rectangle b = p.Box; b.Inflate(2, 2);
                    foreach (Para q in best.Paras) if (q.Box.IntersectsWith(b)) hit = true;
                    if (!hit) { best.Paras.Add(p); best.Chars += p.Text.Length; }
                }
                Order(best.Paras);
            }
            // שאריות לא קריאות (למשל שפה אחרת או אייקונים) נשארות כמו שהן על המסך
            best.Paras.RemoveAll(delegate(Para p) { int n = 0; foreach (char ch in p.Text) if (char.IsLetter(ch)) n += ch >= 0x3000 ? 2 : 1; return n < 2; });
            if (best.Score >= 70) best.Paras.RemoveAll(delegate(Para p) { return p.Conf < 55 || (p.Text.Length < 4 && p.Conf < 75); });
            MergeLines(best.Paras);
            if (best.Tess != null) best.Tess = best.Tess.Split('+')[0];
            return best;
        }

        // שורות של אותה פסקה שנפרדו כי היה לידן טור נוסף
        static void MergeLines(List<Para> ps)
        {
            for (int i = 0; i < ps.Count; i++)
                for (int j = 0; j < ps.Count; j++)
                {
                    if (i == j) continue; Para a = ps[i], b = ps[j]; float h = a.LineHeight;
                    if (b.Lines != 1 || a.Text.Length == 0 || ".:!?".IndexOf(a.Text[a.Text.Length - 1]) >= 0 || a.Box.Width < 10 * h || b.Box.Width > a.Box.Width * 1.15) continue;
                    if (Math.Abs(b.LineHeight - h) > h * 0.35 || b.Box.Top < a.Box.Bottom - h * 0.3 || b.Box.Top - a.Box.Bottom > h * 0.9) continue;
                    if (Math.Abs(a.Box.Left - b.Box.Left) > h * 0.6 && Math.Abs(a.Box.Right - b.Box.Right) > h * 0.6) continue;
                    a.Text += " " + b.Text; a.Lines++; a.Box = Rectangle.Union(a.Box, b.Box); ps.RemoveAt(j); i = -1; break;
                }
        }

        // סדר קריאה: מלמעלה למטה, ובאותה שורה לפי כיוון השפה
        static void Order(List<Para> ps)
        {
            var all = new List<Para>(ps); ps.Clear();
            all.Sort(delegate(Para a, Para b) { return a.Box.Top.CompareTo(b.Box.Top); });
            while (all.Count > 0)
            {
                Para first = all[0]; var row = new List<Para>(); int mid = first.Box.Top + (int)(first.LineHeight * 0.8f);
                foreach (Para p in all) if (p.Box.Top < mid) row.Add(p);
                int rtl = 0; foreach (Para p in row) { rtl += Langs.TextIsRtl(p.Text) ? 1 : -1; all.Remove(p); }
                row.Sort(delegate(Para a, Para b) { return rtl > 0 ? b.Box.Right.CompareTo(a.Box.Right) : a.Box.Left.CompareTo(b.Box.Left); });
                ps.AddRange(row);
            }
        }

        static string WithEnglish(string t) { return Array.IndexOf(NonLatin, t) >= 0 ? t + "+eng" : t; }

        static OcrResult Best(byte[] img, double f, Size size, string[] langs)
        {
            var res = new OcrResult[langs.Length]; var th = new List<Thread>(); Exception err = null;
            for (int i = 0; i < langs.Length; i++)
            {
                if (!Has(langs[i])) continue;
                int k = i;
                var t = new Thread(delegate() { try { res[k] = Run(img, langs[k], f, size, 0); } catch (Exception e) { err = e; } });
                t.IsBackground = true; t.Start(); th.Add(t);
            }
            foreach (Thread t in th) t.Join();
            var best = new OcrResult();
            foreach (OcrResult r in res) if (r != null && r.Score > best.Score) best = r;
            // כשהתוצאות קרובות, אותיות לטיניות עדיפות על ניחוש בשפה אחרת
            OcrResult en = langs[0] == "eng" ? res[0] : null; if (en != null && en != best && en.Score >= best.Score - 10 && en.Chars >= best.Chars * 0.7) best = en;
            if (best.Chars == 0 && err != null) throw err;
            return best;
        }

        static double Factor(Bitmap b)
        {
            double f = Math.Sqrt(9e6 / Math.Max(1.0, (double)b.Width * b.Height));
            return Math.Max(1.0, Math.Min(3.0, f));
        }
        const int Pad = 24;

        // מוצא משטחים בצבע אחיד (חלון, כפתורים), ומחזיר תמונה שבה כל טקסט כהה על לבן בניגודיות מלאה.
        // מחזיר null כשהאזור הוא בעיקר תמונה
        static byte[] Clean(Bitmap src, double f)
        {
            int w = src.Width, h = src.Height, n = w * h;
            BitmapData bd = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            int st = bd.Stride; byte[] px = new byte[st * h]; System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, px, 0, px.Length); src.UnlockBits(bd);
            byte[] c = new byte[n * 3]; for (int y = 0; y < h; y++) Buffer.BlockCopy(px, y * st, c, y * w * 3, w * 3);
            int[] q = new int[n], bg = new int[n], id = new int[n]; bool[] seen = new bool[n]; for (int i = 0; i < n; i++) bg[i] = -1;
            long flat = 0; int[] dx = { 1, -1, w, -w };
            for (int i = 0; i < n; i++)
            {
                if (seen[i]) continue; int a = 0, b = 0, x0 = w, x1 = 0, y0 = h, y1 = 0; q[b++] = i; seen[i] = true;
                while (a < b)
                {
                    int p = q[a++], x = p % w, y = p / w; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    for (int k = 0; k < 4; k++)
                    {
                        if (k == 0 && x == w - 1 || k == 1 && x == 0 || k == 2 && y == h - 1 || k == 3 && y == 0) continue; int t = p + dx[k];
                        if (!seen[t] && Dist(c, p, t) <= 3 && Dist(c, i, t) <= 40) { seen[t] = true; q[b++] = t; }
                    }
                }
                int bw = x1 - x0 + 1, bh = y1 - y0 + 1; bool edge = x0 == 0 || y0 == 0 || x1 == w - 1 || y1 == h - 1;
                if (b >= 260 && bw >= 18 && bh >= (edge ? 4 : 14) && b >= bw * bh * 0.3) { flat += b; for (int k = 0; k < b; k++) { bg[q[k]] = q[k]; id[q[k]] = i + 1; } }
            }
            if (flat < n * 0.45) return null;
            // כל פיקסל שאינו רקע מקבל את צבע הרקע הקרוב אליו
            int ha = 0, hb = 0; for (int i = 0; i < n; i++) if (bg[i] >= 0) q[hb++] = i;
            while (ha < hb)
            {
                int p = q[ha++], x = p % w, y = p / w;
                for (int k = 0; k < 4; k++) { if (k == 0 && x == w - 1 || k == 1 && x == 0 || k == 2 && y == h - 1 || k == 3 && y == 0) continue; int t = p + dx[k]; if (bg[t] < 0) { bg[t] = bg[p]; q[hb++] = t; } }
            }
            byte[] d = new byte[n]; for (int i = 0; i < n; i++) d[i] = (byte)(bg[i] == i ? 0 : Dist(c, i, bg[i]));
            // שפת כפתור: פיקסל שנוגע בשני משטחים שונים
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, a = 0; if (id[i] != 0) continue;
                    for (int yy = Math.Max(0, y - 2); yy <= Math.Min(h - 1, y + 2); yy++) for (int xx = Math.Max(0, x - 2); xx <= Math.Min(w - 1, x + 2); xx++)
                        { int v = id[yy * w + xx]; if (v == 0) continue; if (a == 0) a = v; else if (a != v) d[i] = 0; }
                }
            // מסגרות, קווים ומשטחים שאינם אותיות
            Array.Clear(seen, 0, n);
            for (int i = 0; i < n; i++)
            {
                if (seen[i] || d[i] < 12) continue; int a = 0, b = 0, x0 = w, x1 = 0, y0 = h, y1 = 0; q[b++] = i; seen[i] = true;
                while (a < b)
                {
                    int p = q[a++], x = p % w, y = p / w; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    for (int k = 0; k < 4; k++) { if (k == 0 && x == w - 1 || k == 1 && x == 0 || k == 2 && y == h - 1 || k == 3 && y == 0) continue; int t = p + dx[k]; if (!seen[t] && d[t] >= 12) { seen[t] = true; q[b++] = t; } }
                }
                int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
                bool frame = bh > 70 || (bw > 24 && b < bw * bh * 0.16) || (bh > 24 && bw <= 3) || (bw > 24 && bh <= 3) || (bw > 60 && bh > 26 && b < bw * bh * 0.2);
                if (frame) for (int k = 0; k < b; k++) d[q[k]] = 0;
            }
            // מתיחת ניגודיות מקומית, כדי שגם אפור על אפור ייקרא
            const int B = 12; int gw = (w + B - 1) / B, gh = (h + B - 1) / B; byte[] mx = new byte[gw * gh];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int k = (y / B) * gw + x / B; if (d[y * w + x] > mx[k]) mx[k] = d[y * w + x]; }
            using (var one = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                BitmapData o = one.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb); byte[] ob = new byte[o.Stride * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        int m = 0, gx = x / B, gy = y / B; for (int yy = Math.Max(0, gy - 1); yy <= Math.Min(gh - 1, gy + 1); yy++) for (int xx = Math.Max(0, gx - 1); xx <= Math.Min(gw - 1, gx + 1); xx++) m = Math.Max(m, mx[yy * gw + xx]);
                        m = Math.Max(m >= 20 ? m : 255, bg[y * w + x] == -1 ? 255 : 0); int near = d[y * w + x];
                        byte v = (byte)(255 - Math.Min(255, near * 255 / m)); int at = y * o.Stride + x * 3; ob[at] = ob[at + 1] = ob[at + 2] = v;
                    }
                System.Runtime.InteropServices.Marshal.Copy(ob, 0, o.Scan0, ob.Length); one.UnlockBits(o);
                return Scale(one, f);
            }
        }
        static int Dist(byte[] c, int a, int b) { a *= 3; b *= 3; return Math.Max(Math.Abs(c[a] - c[b]), Math.Max(Math.Abs(c[a + 1] - c[b + 1]), Math.Abs(c[a + 2] - c[b + 2]))); }
        static byte[] Scale(Bitmap src, double f)
        {
            int w = (int)(src.Width * f), h = (int)(src.Height * f);
            using (var big = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(big))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; g.Clear(Color.White);
                    g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
                }
                BitmapData d = big.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); byte[] p = new byte[d.Stride * h], g8 = new byte[w * h];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, p, 0, p.Length); int st = d.Stride; big.UnlockBits(d);
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) g8[y * w + x] = p[y * st + x * 3];
#if DUMP
                using (var fs = File.Create("dump" + (dump++) + ".pgm")) { byte[] z = Pgm(g8, w, h); fs.Write(z, 0, z.Length); }
#endif
                return Pgm(g8, w, h);
            }
        }
#if DUMP
        static int dump;
#endif

        // הגדלה, גווני אפור, והיפוך כשהרקע כהה
        static byte[] Prepare(Bitmap src, double f, bool local)
        {
            int w = (int)(src.Width * f), h = (int)(src.Height * f);
            using (var big = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(big))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
                }
                BitmapData d = big.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] px = new byte[d.Stride * h];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
                int stride = d.Stride; big.UnlockBits(d);
                byte[] gray = new byte[w * h]; int[] hist = new int[256];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int o = y * stride + x * 3;
                        byte v = (byte)((px[o] * 29 + px[o + 1] * 150 + px[o + 2] * 77) >> 8);
                        gray[y * w + x] = v; hist[v]++;
                    }
                int lo = Pct(hist, w * h, 0.005), hi = Pct(hist, w * h, 0.995), med = Pct(hist, w * h, 0.5);
                if (hi - lo < 12) { lo = 0; hi = 255; }
                bool inv = med - lo < hi - med;
                byte[] lut = new byte[256];
                for (int i = 0; i < 256; i++) { int v = Math.Max(0, Math.Min(255, (i - lo) * 255 / (hi - lo))); lut[i] = (byte)(inv ? 255 - v : v); }
                for (int i = 0; i < gray.Length; i++) gray[i] = lut[gray[i]];
                if (local) gray = Flatten(gray, w, h, f);
                return Pgm(gray, w, h);
            }
        }
        static int Pct(int[] h, int n, double p) { long t = (long)(n * p), a = 0; for (int i = 0; i < 256; i++) { a += h[i]; if (a > t) return i; } return 255; }

        // הפרש מהרקע המקומי: כל טקסט הופך לכהה על לבן, גם בתוך כפתור צבעוני, ומסגרות נמחקות
        static byte[] Flatten(byte[] g, int w, int h, double f)
        {
            int k = Math.Max(1, (int)Math.Round(f * 4 / 3)), sw = (w + k - 1) / k, sh = (h + k - 1) / k, r = 10;
            byte[] sm = new byte[sw * sh];
            for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++)
                {
                    int sum = 0, n = 0;
                    for (int yy = y * k; yy < Math.Min(h, y * k + k); yy++) for (int xx = x * k; xx < Math.Min(w, x * k + k); xx++) { sum += g[yy * w + xx]; n++; }
                    sm[y * sw + x] = (byte)(sum / n);
                }
            byte[] bg = new byte[sm.Length]; int[] hist = new int[256];
            for (int y = 0; y < sh; y++)
            {
                Array.Clear(hist, 0, 256); int n = 0, y0 = Math.Max(0, y - r), y1 = Math.Min(sh - 1, y + r);
                for (int x = 0; x < Math.Min(sw, r); x++) for (int yy = y0; yy <= y1; yy++) { hist[sm[yy * sw + x]]++; n++; }
                for (int x = 0; x < sw; x++)
                {
                    if (x + r < sw) for (int yy = y0; yy <= y1; yy++) { hist[sm[yy * sw + x + r]]++; n++; }
                    if (x - r - 1 >= 0) for (int yy = y0; yy <= y1; yy++) { hist[sm[yy * sw + x - r - 1]]--; n--; }
                    int a = 0, v = 0; for (; v < 255; v++) { a += hist[v]; if (a > n / 2) break; }
                    bg[y * sw + x] = (byte)v;
                }
            }
            byte[] o = new byte[g.Length]; bool[] on = new bool[g.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int d = Math.Abs(g[y * w + x] - bg[(y / k) * sw + x / k]); on[y * w + x] = d > 50;
                    o[y * w + x] = (byte)Math.Max(0, 255 - d * 8 / 5);
                }
            // רכיבים גדולים מדי בשביל אות הם מסגרות וקישוטים
            int maxW = (int)(50 * f), maxH = (int)(32 * f); int[] st = new int[g.Length]; var comp = new List<int>();
            for (int i = 0; i < on.Length; i++)
            {
                if (!on[i]) continue;
                int top = 0, x0 = w, x1 = 0, yy0 = h, yy1 = 0; comp.Clear(); st[top++] = i; on[i] = false;
                while (top > 0)
                {
                    int q = st[--top], x = q % w, y = q / w; comp.Add(q);
                    if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < yy0) yy0 = y; if (y > yy1) yy1 = y;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                        { int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue; int m = ny * w + nx; if (on[m]) { on[m] = false; st[top++] = m; } }
                }
                if (x1 - x0 > maxW || yy1 - yy0 > maxH) foreach (int q in comp) o[q] = 255;
            }
            return o;
        }
        static byte[] Pgm(byte[] g, int w, int h)
        {
            int W = w + Pad * 2, H = h + Pad * 2;
            int[] hist = new int[256]; foreach (byte b in g) hist[b]++;
            byte bg = (byte)Pct(hist, g.Length, 0.5);
            byte[] head = Encoding.ASCII.GetBytes("P5\n" + W + " " + H + "\n255\n");
            byte[] o = new byte[head.Length + W * H];
            for (int i = head.Length; i < o.Length; i++) o[i] = bg;
            Buffer.BlockCopy(head, 0, o, 0, head.Length);
            for (int y = 0; y < h; y++) Buffer.BlockCopy(g, y * w, o, head.Length + (y + Pad) * W + Pad, w);
            return o;
        }

        static OcrResult Run(byte[] img, string lang, double f, Size size, int psm)
        {
            if (psm == 0) psm = size.Height < 70 ? 6 : 3;
            OcrResult r = Exec(img, lang, f, size, psm);
            if (r.Chars == 0 && psm != 11) r = Exec(img, lang, f, size, psm == 3 ? 6 : 11);
            return r;
        }

        static OcrResult Exec(byte[] img, string lang, double f, Size size, int psm)
        {
            var si = new ProcessStartInfo(Path.Combine(EngineDir, "tesseract.exe"),
                "stdin stdout --tessdata-dir tessdata --dpi 220 -l " + lang + " --psm " + psm + " -c tessedit_create_tsv=1");
            si.WorkingDirectory = EngineDir; // נתיבים יחסיים, כדי שגם תיקייה בשם עברי תעבוד
            si.UseShellExecute = false; si.CreateNoWindow = true;
            si.RedirectStandardInput = si.RedirectStandardOutput = si.RedirectStandardError = true;
            si.StandardOutputEncoding = Encoding.UTF8;
            si.EnvironmentVariables["OMP_THREAD_LIMIT"] = "1";
            string text = null;
            using (Process p = Process.Start(si))
            {
                var o = new Thread(delegate() { try { text = p.StandardOutput.ReadToEnd(); } catch { } });
                var e = new Thread(delegate() { try { p.StandardError.ReadToEnd(); } catch { } });
                o.IsBackground = e.IsBackground = true; o.Start(); e.Start();
                try { p.StandardInput.BaseStream.Write(img, 0, img.Length); p.StandardInput.Close(); } catch (IOException) { }
                if (!p.WaitForExit(45000)) { try { p.Kill(); } catch { } throw new UserError("הזיהוי נמשך יותר מדי זמן. נסו לסמן אזור קטן יותר."); }
                o.Join(3000);
            }
            return Parse(text ?? "", lang, f, size);
        }

        static OcrResult Parse(string tsv, string lang, double f, Size size)
        {
            var res = new OcrResult { Tess = lang };
            double sum = 0; int n = 0; string parKey = null, lineKey = null; bool split = false; Rectangle prev = Rectangle.Empty; Para cur = null; var lineH = new List<float>(); float lh = 0;
            foreach (string raw in tsv.Split('\n'))
            {
                string[] c = raw.TrimEnd('\r').Split('\t');
                if (c.Length < 12 || c[0] != "5") continue;
                string word = c[11].Replace("\u200e", "").Replace("\u200f", "").Trim(); double conf;
                if (word.Trim('|', '[', ']', '_', '~').Length == 0) continue;
                if (word.Length == 0 || !double.TryParse(c[10], NumberStyles.Float, CultureInfo.InvariantCulture, out conf)) continue;
                int letters = 0; foreach (char ch in word) if (char.IsLetterOrDigit(ch)) letters++;
                if (conf < 25 || (letters == 0 && conf < 60)) { sum += conf * Math.Max(1, letters); n += Math.Max(1, letters); continue; }
                sum += conf * Math.Max(1, letters); n += Math.Max(1, letters); res.Chars += letters;
                var box = Rectangle.FromLTRB((int)((int.Parse(c[6]) - Pad) / f), (int)((int.Parse(c[7]) - Pad) / f),
                    (int)Math.Ceiling((int.Parse(c[6]) + int.Parse(c[8]) - Pad) / f), (int)Math.Ceiling((int.Parse(c[7]) + int.Parse(c[9]) - Pad) / f));
                box.Intersect(new Rectangle(Point.Empty, size));
                if (box.Width < 1 || box.Height < 1) continue;
                if (word.Length <= 2 && lh > 0 && box.Height > lh * 2 && c[2] + "/" + c[3] + "/" + c[4] == lineKey) continue; // רעש מקצה כפתור
                string pk = c[2] + "/" + c[3], lk = pk + "/" + c[4];
                bool newLine = lk != lineKey;
                // רווח רחב באותה שורה = כפתורים או עמודות נפרדים
                bool gap = !newLine && Math.Max(box.Left - prev.Right, prev.Left - box.Right) > 1.2 * Math.Max(box.Height, prev.Height);
                if (gap) split = true;
                bool fresh = pk != parKey || cur == null || gap || (newLine && split);
                // שורה רחוקה או בטור אחר אינה המשך של אותה פסקה
                if (newLine && cur != null && (box.Top - cur.Box.Bottom > 1.2 * Math.Max(box.Height, cur.LineHeight) || box.Bottom < cur.Box.Top
                    || box.Right < cur.Box.Left - box.Height * 2 || box.Left > cur.Box.Right + box.Height * 2)) fresh = true;
                if (newLine) split = false;
                prev = box;
                if (fresh)
                {
                    cur = new Para { Box = box }; res.Paras.Add(cur); parKey = pk; lineKey = null; lineH.Clear();
                }
                if (lk != lineKey) { if (cur.Lines > 0) cur.Text += "\n"; cur.Lines++; lineKey = lk; lh = 0; lineH.Add(0); }
                else cur.Text += " ";
                cur.Conf = (cur.Conf * cur.N + conf) / (cur.N + 1); cur.N++;
                cur.Text += word; cur.Box = Rectangle.Union(cur.Box, box);
                lh = Math.Max(lh, box.Height); lineH[lineH.Count - 1] = lh;
                float t = 0; foreach (float q in lineH) t += q; cur.LineHeight = t / lineH.Count;
            }
            bool cjk = lang.StartsWith("chi") || lang.StartsWith("jpn");
            foreach (Para p in res.Paras) p.Text = Join(p.Text, cjk);
            res.Paras.RemoveAll(delegate(Para p) { return p.Text.Trim().Length == 0; });
            res.Score = n == 0 ? 0 : sum / n;
            if (res.Chars == 0) res.Score = 0;
            else if (res.Chars < 3) res.Score *= 0.6;
            return res;
        }

        // שורות שנשברו באמצע משפט מתחברות, רשימות נשארות בשורות נפרדות
        static string Join(string t, bool cjk)
        {
            var sb = new StringBuilder(); string[] lines = t.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim(); if (l.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    if (last == '-' && sb.Length > 1 && char.IsLetter(sb[sb.Length - 2]) && char.IsLower(l[0])) sb.Length--;
                    else if (!cjk) sb.Append(' ');
                }
                sb.Append(l);
            }
            string s = sb.ToString();
            if (cjk) s = System.Text.RegularExpressions.Regex.Replace(s, @"(?<=[\u3000-\u9fff\uff00-\uffef]) (?=[\u3000-\u9fff\uff00-\uffef])", "");
            return s;
        }
    }

    // ---------- תרגום ----------
    public static class Translator
    {
        public static List<string> Translate(List<string> texts, string src, string dst, out string detected, Action<string> status)
        {
            detected = src == "auto" ? Local.Detect(texts) : src;
            if (Langs.Same(detected, dst)) return new List<string>(texts);
            string[] known = Local.Known(texts, detected, dst); var ask = new List<string>();
            for (int i = 0; i < known.Length; i++) if (known[i] == null) ask.Add(texts[i].Replace("\r", "").Replace("\n", " "));
            List<string> got = ask.Count == 0 ? ask : Local.Translate(ask, detected, dst, status);
            var res = new List<string>(); int n = 0; foreach (string k in known) res.Add(k ?? got[n++]); return res;
        }
    }

    // ---------- התהליך המלא ----------
    public class Job
    {
        public List<Para> Paras; public string Src, Dst; public bool SwappedTarget;
        public static Job FromImage(Bitmap bmp, string src, string dst, string second, Action<string> status)
        {
            string tess = null;
            if (src != "auto") { Lang l = Langs.ByCode(src); Ocr.EnsureModel(l, status); tess = l.Tess; }
            status("קורא את הטקסט…");
            OcrResult o = Ocr.Recognize(bmp, tess);
            if (o.Paras.Count == 0) throw new UserError("לא מצאתי טקסט באזור שסומן. נסו לסמן קצת יותר רחב, או לבחור שפת מקור.");
            status("מתרגם…");
            Job j = FromParas(o.Paras, src, dst, second, status);
            // זוהתה שפה אחרת מזו שאיתה קראנו: קוראים שוב עם השפה הנכונה
            if (src == "auto")
            {
                Lang d = Langs.ByCode(j.Src);
                if (d != null && d.Tess != o.Tess && Ocr.Has(d.Tess))
                {
                    OcrResult o2 = Ocr.Recognize(bmp, d.Tess);
                    if (o2.Paras.Count > 0 && o2.Score >= o.Score - 2) j = FromParas(o2.Paras, src, dst, second, status);
                }
            }
            return j;
        }
        public static Job FromParas(List<Para> paras, string src, string dst, string second, Action<string> status)
        {
            var texts = new List<string>(); foreach (Para p in paras) texts.Add(p.Text);
            string det; List<string> tr = Translator.Translate(texts, src, dst, out det, status);
            var j = new Job { Paras = paras, Src = det ?? src, Dst = dst };
            if (Langs.Same(j.Src, dst) && !Langs.Same(second, dst))
            {   // הטקסט כבר בשפת היעד: מתרגמים לשפה השנייה
                string x; tr = Translator.Translate(texts, j.Src, second, out x, status); j.Dst = second; j.SwappedTarget = true;
            }
            for (int i = 0; i < paras.Count; i++) paras[i].Translated = i < tr.Count ? tr[i].Trim() : "";
            return j;
        }
    }
}
