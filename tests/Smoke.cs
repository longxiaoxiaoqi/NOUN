using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;

namespace Noun
{
    static class Smoke
    {
        [STAThread]
        public static int Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Preferences.Dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "NOUN-smoke-" + Guid.NewGuid().ToString("N"))).FullName;
            var p = new Preferences
            {
                DisableRpc = true,
                Home = args.Length > 0 ? args[0] : Preferences.Dir,
                NoShrink = true,
                ShowFull = true
            };
            using (var form = new Host(p))
            using (var proc = Process.GetCurrentProcess())
            using (var timer = new Timer
            {
                Interval = 1000
            })
            {
                TimeSpan cpu = TimeSpan.Zero;
                int i = 0;
                timer.Tick += (s, a) =>
                {
                    ++i;
                    proc.Refresh();
                    if (i == 4)
                        cpu = proc.TotalProcessorTime;
                    if (i != 9)
                        return;
                    Console.WriteLine("Native surface={0} size={1}x{2}  Working set={3:F1} MiB  Private={4:F1} MiB  CPU (5 s)={5:F0} ms", form.Presented, form.Width, form.Height, proc.WorkingSet64 / 1048576d, proc.PrivateMemorySize64 / 1048576d, (proc.TotalProcessorTime - cpu).TotalMilliseconds);
                    timer.Stop();
                    form.Close();
                };
                timer.Start();
                Application.Run(form);
                return form.Presented ? 0 : 1;
            }
        }
    }
}
