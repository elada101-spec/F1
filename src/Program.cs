using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("בועת תרגום עצמאית")]
[assembly: AssemblyProduct("בועת תרגום עצמאית")]
[assembly: AssemblyVersion("1.3.2.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Bua
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool updated = Updater.AfterStart(args);
            bool first; EventWaitHandle wake = new EventWaitHandle(false, EventResetMode.AutoReset, "BuatTirgumAtzmait.Wake", out first);
            if (!first) { wake.Set(); return; } // כבר פועלת: מעירים את הבועה הקיימת
            Native.DpiAware();
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; ServicePointManager.Expect100Continue = false;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Settings.Load();
#if TEST
            string u = Environment.GetEnvironmentVariable("BUA_TEST_URL"); if (!string.IsNullOrEmpty(u)) { Local.Base = u.Replace("/x", "/gcs/"); }
#endif
            if (!File.Exists(Path.Combine(Ocr.EngineDir, "tesseract.exe")))
            {
                MessageBox.Show("חסרה תיקיית engine.\n\nצריך קודם לחלץ את קובץ ה-ZIP: לחיצה ימנית עליו, ואז ״חלץ הכול״. אחרי זה מפעילים את הבועה מהתיקייה שנוצרה.", "בועת תרגום עצמאית",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                return;
            }
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { MessageBox.Show("משהו השתבש:\n" + e.Exception.GetBaseException().Message, "בועת תרגום עצמאית", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign); };
            var b = new BubbleForm(); IntPtr h = b.Handle;
            var t = new Thread(delegate() { while (true) { wake.WaitOne(); try { b.BeginInvoke((MethodInvoker)delegate { b.Wake(); }); } catch { return; } } });
            t.IsBackground = true; t.Start();
            b.Shown += delegate { b.FirstLanguage(); b.WatchUpdates(updated); };
            Application.Run(b); GC.KeepAlive(wake);
        }
    }
}
