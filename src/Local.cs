using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Bua
{
    // תרגום עצמאי: מודלים של Mozilla שרצים במחשב עצמו
    public static class Local
    {
        public static string Base = "https://storage.googleapis.com/moz-fx-translations-data--303e-prod-translations-data/";
        static string EngineDir { get { return Path.Combine(Ocr.EngineDir, "translate"); } }
        static string ModelDir { get { return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BuatTirgum"), "models"); } }
        static readonly object gate = new object(), dl = new object();
        static Process proc; static StreamReader reader; static int nextId;

        public static string Code(string c)
        {
            if (c == "iw") return "he"; if (c == "zh-CN" || c == "zh") return "zh"; if (c == "zh-TW") return "zh_hant"; return c;
        }

        // ---- זיהוי שפה לפי האותיות, ובאותיות לטיניות לפי מילים נפוצות ----
        static readonly string[][] Words = {
            new string[] { "en", "the", "and", "of", "to", "is", "in", "for", "you", "your", "with", "on", "this", "that", "are", "be", "not", "will", "it", "or", "from", "please", "can", "a" },
            new string[] { "fr", "le", "la", "les", "des", "et", "est", "pour", "vous", "votre", "dans", "sur", "une", "un", "du", "avec", "pas", "que", "au", "ce", "ou", "de" },
            new string[] { "de", "der", "die", "das", "und", "ist", "nicht", "mit", "für", "sie", "ein", "eine", "auf", "zu", "den", "von", "im", "ihre", "wird", "oder", "werden" },
            new string[] { "es", "el", "los", "las", "y", "es", "para", "con", "su", "una", "por", "que", "del", "se", "en", "no", "más", "o", "un", "de", "la" },
            new string[] { "it", "il", "lo", "gli", "di", "che", "per", "con", "una", "non", "del", "della", "sono", "si", "è", "e", "nel", "un", "la" },
            new string[] { "pt", "o", "os", "as", "do", "da", "dos", "para", "com", "uma", "não", "você", "seu", "em", "é", "e", "que", "um", "de" },
            new string[] { "nl", "het", "een", "en", "van", "je", "niet", "voor", "met", "op", "zijn", "uw", "wordt", "de", "te", "is" },
            new string[] { "pl", "i", "w", "na", "jest", "nie", "się", "do", "z", "aby", "dla", "oraz", "że" },
            new string[] { "ro", "și", "este", "pentru", "nu", "cu", "în", "la", "sau", "vă", "de", "o" },
            new string[] { "tr", "ve", "bir", "için", "bu", "ile", "da", "de", "değil", "veya", "olarak" } };
        public static string Detect(IList<string> texts)
        {
            string s = string.Join(" ", new List<string>(texts).ToArray()).ToLowerInvariant();
            int he = 0, ar = 0, fa = 0, cy = 0, uk = 0, el = 0, han = 0, kana = 0, ko = 0, hi = 0, th = 0, la = 0;
            foreach (char c in s)
            {
                if (c >= 0x5D0 && c <= 0x5EA) he++; else if (c >= 0x600 && c <= 0x6FF) { ar++; if ("پچژگ".IndexOf(c) >= 0) fa++; }
                else if (c >= 0x400 && c <= 0x4FF) { cy++; if ("іїєґ".IndexOf(c) >= 0) uk++; } else if (c >= 0x370 && c <= 0x3FF) el++;
                else if (c >= 0x3040 && c <= 0x30FF) kana++; else if (c >= 0x4E00 && c <= 0x9FFF) han++; else if (c >= 0xAC00 && c <= 0xD7A3) ko++;
                else if (c >= 0x900 && c <= 0x97F) hi++; else if (c >= 0xE00 && c <= 0xE7F) th++; else if (char.IsLetter(c)) la++;
            }
            int[] n = { la, he, ar, cy, el, (han + kana) * 2, ko * 2, hi, th }; int b = 0; for (int i = 1; i < n.Length; i++) if (n[i] > n[b]) b = i;
            switch (b)
            {
                case 1: return "iw"; case 2: return fa > 0 ? "fa" : "ar"; case 3: return uk > 0 ? "uk" : "ru"; case 4: return "el";
                case 5: return kana > 0 ? "ja" : "zh-CN"; case 6: return "ko"; case 7: return "hi"; case 8: return "th";
            }
            var tok = System.Text.RegularExpressions.Regex.Split(s, @"[^\p{L}]+"); string best = "en"; int bs = 0, en = 0;
            foreach (string[] w in Words)
            {
                var set = new HashSet<string>(w); set.Remove(w[0]); if (w[0] == "es" || w[0] == "nl") set.Add(w[0] == "es" ? "es" : "en"); int c = 0; foreach (string t in tok) if (set.Contains(t)) c++;
                if (w[0] == "en") { en = bs = c; } else if (c > bs) { bs = c; best = w[0]; }
            }
            return best != "en" && (bs < 2 || bs <= en) ? "en" : best;
        }

        // ---- מילון מונחים, אפשר לערוך את הקובץ glossary.txt ----
        static Dictionary<string, string> gloss;
        static string Key(string s) { return s.Trim().TrimEnd(new char[] { ':', '.', '…', ' ' }).Replace('’', '\'').ToLowerInvariant(); }
        static string Lookup(string t)
        {
            if (gloss == null)
            {
                var g = new Dictionary<string, string>();
                foreach (string file in new string[] { "glossary.txt", "המילון שלי.txt" }) try { foreach (string l in File.ReadAllLines(Path.Combine(EngineDir, file), Encoding.UTF8)) { int i = l.IndexOf('='); if (i > 0) g[Key(l.Substring(0, i))] = l.Substring(i + 1).Trim(); } } catch { }
                gloss = g;
            }
            string v; return gloss.TryGetValue(Key(t), out v) ? v : null;
        }
        // קיצורים כמו PETG או PLA נשארים כמו שהם
        static bool Acronym(string t) { int n = 0; foreach (char c in t) { if (char.IsLower(c)) return false; if (char.IsLetter(c)) { if (c > 0x24F) return false; n++; } } return n <= 5; }

        // מחזיר תרגום מהמילון או null, לכל קטע
        public static string[] Known(List<string> texts, string src, string dst)
        {
            var r = new string[texts.Count]; bool h = src == "en" && Code(dst) == "he";
            for (int i = 0; i < r.Length; i++) { if (h) r[i] = Lookup(texts[i]); if (r[i] == null && Acronym(texts[i])) r[i] = texts[i]; }
            return r;
        }

        // ---- תרגום ----
        public static List<string> Translate(List<string> texts, string src, string dst, Action<string> status)
        {
            string a = Code(src), b = Code(dst); if (a == b) return new List<string>(texts);
            var legs = new List<Dictionary<string, object>>();
            if (a == "en" || b == "en") legs.Add(Leg(a, b, status)); else { legs.Add(Leg(a, "en", status)); legs.Add(Leg("en", b, status)); }
            status("מתרגם…");
            var q = new Dictionary<string, object> { { "legs", legs }, { "texts", texts } };
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; string line;
            lock (gate)
            {
                int id = ++nextId; q["id"] = id; byte[] msg = new UTF8Encoding(false).GetBytes(js.Serialize(q) + "\n");
                line = Send(msg); if (line == null) { Kill(); line = Send(msg); }
                if (line == null) { Kill(); throw new UserError("מנוע התרגום לא הגיב. נסו שוב, או סמנו אזור קטן יותר."); }
            }
            var o = js.DeserializeObject(line) as Dictionary<string, object>;
            if (o == null || !o.ContainsKey("out")) throw new UserError("מנוע התרגום נכשל: " + (o != null && o.ContainsKey("error") ? o["error"] : ""));
            var res = new List<string>(); foreach (object x in (object[])o["out"]) res.Add(x as string ?? ""); return res;
        }
        static string Send(byte[] msg)
        {
            try
            {
                if (proc == null || proc.HasExited)
                {
                    var si = new ProcessStartInfo(Path.Combine(EngineDir, "node.exe"), "server.js") { WorkingDirectory = EngineDir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
                    si.StandardOutputEncoding = Encoding.UTF8; si.EnvironmentVariables.Remove("NODE_OPTIONS");
                    proc = Process.Start(si); reader = proc.StandardOutput; Process p = proc;
                    var e = new Thread(delegate() { try { p.StandardError.ReadToEnd(); } catch { } }); e.IsBackground = true; e.Start();
                }
                Stream s = proc.StandardInput.BaseStream; s.Write(msg, 0, msg.Length); s.Flush();
                string r = null; StreamReader rd = reader; var t = new Thread(delegate() { try { r = rd.ReadLine(); } catch { } }); t.IsBackground = true; t.Start();
                return t.Join(90000) ? r : null;
            }
            catch (IOException) { return null; }
            catch (System.ComponentModel.Win32Exception) { throw new UserError("מנוע התרגום חסר. חלצו שוב את כל קובץ ה-ZIP לתיקייה."); }
        }
        public static void Kill() { try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { } proc = null; }

        // ---- הורדת מודל, פעם אחת לכל שפה ----
        static Dictionary<string, object> Leg(string a, string b, Action<string> status)
        {
            string pair = a + "-" + b, dir = Path.Combine(ModelDir, pair), m = Path.Combine(dir, "model.bin"), v = Path.Combine(dir, "vocab.spm"), v2 = Path.Combine(dir, "vocab2.spm");
            lock (dl)
            {
                if (!File.Exists(m) || !File.Exists(v))
                {
                    string[] f = Files(pair); Directory.CreateDirectory(dir);
                    if (f[2] != null) Get(f[2], v2, null, status, false);
                    Get(f[1], v, null, status, false); Get(f[0], m, f[3], status, true);
                }
            }
            return new Dictionary<string, object> { { "model", m }, { "src", v }, { "trg", File.Exists(v2) ? v2 : v } };
        }
        static string[] Files(string pair) // מודל, מילון, מילון יעד, טביעת אצבע
        {
            if (pair == "en-he") { const string p = "models/en-he/h1-2025_QtanzRiDRISacRVw4WzWYQ/exported/"; return new string[] { p + "model.enhe.intgemm.alphas.bin.gz", p + "vocab.enhe.spm.gz", null, "e37ac6e6f131704c85deb94a657aa20afbb44db2879f44aec9c33a34f4467587" }; }
            string json; try { using (var w = new WebClient { Encoding = Encoding.UTF8 }) json = w.DownloadString(Base + "db/models.json"); } catch (WebException) { throw NoNet(); }
            var root = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.DeserializeObject(json);
            var all = (Dictionary<string, object>)root["models"]; object e; object[] list = all.TryGetValue(pair, out e) ? e as object[] ?? new object[] { e } : new object[0];
            string[] best = null; int rank = -1;
            foreach (object o in list)
            {
                var d = o as Dictionary<string, object>; object fo; if (d == null || !d.TryGetValue("files", out fo)) continue; var f = fo as Dictionary<string, object>; if (f == null) continue;
                string st = d.ContainsKey("releaseStatus") ? d["releaseStatus"] as string ?? "" : ""; int r = st == "Release Desktop" ? 3 : st == "Release" ? 2 : st.StartsWith("Release") ? 1 : 0;
                string m = PathOf(f, "model"), v = PathOf(f, "vocab") ?? PathOf(f, "srcVocab"), v2 = PathOf(f, "trgVocab");
                if (m != null && v != null && r > rank) { rank = r; best = new string[] { m, v, v2, null }; }
            }
            if (best == null) throw new UserError("התרגום העצמאי לא תומך בשפה הזו.");
            return best;
        }
        static string PathOf(Dictionary<string, object> f, string k)
        {
            object o; if (!f.TryGetValue(k, out o)) return null; var d = o as Dictionary<string, object>; return d != null && d.ContainsKey("path") ? d["path"] as string : o as string;
        }
        static UserError NoNet() { return new UserError("צריך אינטרנט פעם אחת כדי להוריד את השפה. בדקו את החיבור ולחצו על רענון."); }
        static void Get(string path, string dest, string sha, Action<string> status, bool show)
        {
            string tmp = dest + ".tmp";
            try
            {
                var r = (HttpWebRequest)WebRequest.Create(Base + path); r.Timeout = r.ReadWriteTimeout = 30000; if (r.Proxy != null) r.Proxy.Credentials = CredentialCache.DefaultCredentials;
                using (var ms = new MemoryStream())
                {
                    using (WebResponse w = r.GetResponse()) using (Stream s = w.GetResponseStream())
                    {
                        byte[] b = new byte[65536]; int n, last = -1; while ((n = s.Read(b, 0, b.Length)) > 0)
                        {
                            ms.Write(b, 0, n); int pc = w.ContentLength > 0 ? (int)(ms.Length * 100 / w.ContentLength) : 0;
                            if (show && pc / 5 != last) { last = pc / 5; status("מוריד את השפה למחשב, פעם אחת בלבד… " + pc + "%"); }
                        }
                    }
                    ms.Position = 0; int m1 = ms.ReadByte(), m2 = ms.ReadByte(); ms.Position = 0; // לפעמים השרת כבר פורס את הדחיסה
                    using (var fs = File.Create(tmp)) { if (m1 == 0x1f && m2 == 0x8b) using (var z = new GZipStream(ms, CompressionMode.Decompress)) z.CopyTo(fs); else ms.CopyTo(fs); }
                }
                if (sha != null) using (var h = SHA256.Create()) using (var fs = File.OpenRead(tmp))
                        if (BitConverter.ToString(h.ComputeHash(fs)).Replace("-", "").ToLowerInvariant() != sha) throw new UserError("ההורדה של השפה השתבשה. לחצו על רענון כדי לנסות שוב.");
                if (File.Exists(dest)) File.Delete(dest); File.Move(tmp, dest);
            }
            catch (WebException) { throw NoNet(); }
            catch (IOException) { throw NoNet(); }
            catch (InvalidDataException) { throw new UserError("ההורדה של השפה השתבשה. לחצו על רענון כדי לנסות שוב."); }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }
        // הורדה מוקדמת ברקע, כדי שהתרגום הראשון יהיה מהיר
        public static bool HasHebrew { get { string d = Path.Combine(ModelDir, "en-he"); return File.Exists(Path.Combine(d, "model.bin")) && File.Exists(Path.Combine(d, "vocab.spm")); } }
        public static void Warm(Action<bool> done)
        {
            var t = new Thread(delegate() { bool ok = false; try { ok = Translate(new List<string> { "Hello" }, "en", "iw", delegate { }).Count == 1; } catch { } done(ok); }); t.IsBackground = true; t.Start();
        }
    }
}
