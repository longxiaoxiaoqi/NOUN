using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;

namespace Noun
{
    public class Tests
    {
        static int count = 0;
        static void Require(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            count++;
        }

        static void Add(string file, long at, string type, string obj)
        {
            File.AppendAllText(file, "{\"timestamp\":\"" + Json.Local(at).ToUniversalTime().ToString("O") + "\",\"type\":\"" + type + "\",\"payload\":" + obj + "}\n", new UTF8Encoding(false));
        }

        static void TestData(string dir)
        {
            var p = new Preferences
            {
                Home = dir,
                Custom = 100,
                Pricing = 2
            };
            var e = new Engine(p, true);
            long n = Json.Now;
            var sessions = Directory.CreateDirectory(Path.Combine(dir, "sessions")).FullName;
            string file = Path.Combine(sessions, "1.jsonl");
            Add(file, n - 3, "turn_context", "{\"model\":\"gpt-6.3-astra\"}");
            Add(file, n - 2, "event_msg", "{\"type\":\"task_started\",\"turn_id\":\"abc\"}");
            string modern = "{\"response_id\":\"one\",\"usage\":{\"total_tokens\":1100,\"input_tokens\":1000,\"cached_input_tokens\":500,\"output_tokens\":100}}";
            string pair = "{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":1100},\"last_token_usage\":{\"total_tokens\":1100}},\"rate_limits\":{\"limit_id\":\"codex\",\"primary\":{\"window_minutes\":300,\"used_percent\":35,\"resets_at\":" + (n + 2400) + "},\"secondary\":{\"window_minutes\":10080,\"used_percent\":52,\"resets_at\":" + (n + 86400) + "}}}";
            Add(file, n - 1, "token_usage_record", modern);
            Add(file, n - 1, "event_msg", pair);
            Add(file, n - 1, "token_usage_record", modern);
            Add(file, n, "event_msg", "{\"type\":\"task_complete\"}");
            var reader = new LogReader(dir);
            foreach (var row in reader.Poll())
                e.Accept(row, true);
            Require(e.Total == 1100 && reader.Poll().Count == 0, "no duplicate usage");
            Require(!e.Active && e.TaskSize == 1100, "turn completion");
            Require(Math.Abs(e.LastTask - .0574) < .0001, "cached subset pricing");
            Require(e.Money(n) == 65 && e.Data.Week.Left == 48, "quota windows");
            Require(e.Alert(n) == 1 && e.Alert(n + 700) == 2 && e.Alert(n + 1900) == 3, "thresholds");
            Require(e.Alert(n + 2401) == 0 && e.Money(n + 2400) == null, "no phantom reset");
            string old = Path.Combine(sessions, "2.jsonl");
            Add(old, n, "event_msg", pair);
            Add(old, n, "event_msg", pair);
            Require(reader.Poll().Sum(row => row.Tokens) == 1100, "legacy cumulative dedupe");
            File.AppendAllText(file, "{\"timestamp\":\"" + Json.Local(n).ToUniversalTime().ToString("O") + "\",\"type\":\"token_usage_record\",\"payload\":");
            Require(reader.Poll().Count == 0, "incomplete record");
            File.AppendAllText(file, modern.Replace("one", "two") + "}\n");
            Require(reader.Poll().Sum(row => row.Tokens) == 1100, "resume partial");
            var data = Rpc.Decode(Json.Read("{\"result\":{\"rateLimitsByLimitId\":{\"codex\":{\"primary\":{\"windowDurationMins\":10080,\"usedPercent\":10,\"resetsAt\":2000000000},\"secondary\":{\"windowDurationMins\":300,\"usedPercent\":6,\"resetsAt\":2000000010}}}}}"));
            Require(data.Short.Used == 6 && data.Long.Used == 10, "bucket by duration");
            Require(Rpc.Decode(Json.Read("{\"result\":{\"rateLimits\":{\"primary\":{\"windowDurationMins\":15,\"usedPercent\":10,\"resetsAt\":2000000000}}}}")) == null, "ignore other durations");
            data.At = n + 2500;
            data.Short.Seen = data.At;
            e.Accept(data, true);
            e.Accept(data, true);
            Require(e.Data.Closed.Count == 1 && e.Data.Closed.First().Value[1] == 65, "close once");
            p.Pricing = 0;
            Require(e.Capacity == null, "uncalibrated");
            e.Accept(new PointData { At = n + 2502, USD = .5, Tokens = 2000, Short = new Window { Seen = n + 2502, End = data.Short.End, Used = 11 } }, false);
            Require(e.Capacity == 70, "calibration");
            var saved = Path.Combine(dir, "test.json");
            Json.Save(saved, e.Data);
            Json.Save(saved, e.Data);
            Require(Json.Load<State>(saved).Closed.Count == 1, "save/load");
        }

        // A separate test process serves the same newline-delimited protocol over stdin/stdout.
        static void Serve()
        {
            if (Json.Read(Console.ReadLine()).Str("method") != "initialize")
                return;
            Console.WriteLine("{\"id\":1,\"result\":{}}");
            if (Json.Read(Console.ReadLine()).Str("method") != "initialized")
                return;
            if (Json.Read(Console.ReadLine()).Str("method") != "account/rateLimits/read")
                return;
            string mode = Path.GetFileName(Environment.GetEnvironmentVariable("CODEX_HOME"));
            if (mode == "timeout")
            {
                Thread.Sleep(6000);
                return;
            }

            if (mode == "error")
            {
                Console.WriteLine("{\"id\":2,\"error\":{\"code\":401}}");
                return;
            }

            Console.WriteLine("{\"id\":2,\"result\":{\"rateLimits\":{\"primary\":{\"windowDurationMins\":300,\"usedPercent\":43,\"resetsAt\":2000000000}}}}");
            string line = Console.ReadLine();
            if (line == null || Json.Read(line).Str("method") != "account/usage/read")
                return;
            if (mode == "legacy")
            {
                Console.WriteLine("{\"id\":3,\"error\":{\"code\":-32601}}");
                return;
            }

            Console.WriteLine("{\"id\":3,\"result\":{\"dailyUsageBuckets\":[{\"startDate\":\"2026-12-12\",\"tokens\":303},{\"startDate\":\"not-a-date\",\"tokens\":100}]}}");
        }

        static void Protocol(string dir)
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            PointData Query(string mode, bool days = true) => Rpc.Query(exe, Path.Combine(dir, mode), days, mode == "timeout" ? 500 : 4000).GetAwaiter().GetResult();
            var ok = Query("normal");
            Require(ok?.Short?.Left == 57 && ok.Short.Official, "account read");
            Require(ok.Days.Count == 1 && ok.Days[new DateTime(2026, 12, 12)] == 303, "daily report");
            Require(Query("legacy")?.Short?.Left == 57, "unsupported daily report");
            Require(Query("normal", false).Days == null, "daily report opt-in");
            Require(Query("error") == null, "unauthenticated");
            var clock = Stopwatch.StartNew();
            Require(Query("timeout") == null && clock.ElapsedMilliseconds < 3500, "timeout");
        }

        static void BoundaryTests(string dir)
        {
            Preferences.Dir = dir;
            var p = new Preferences
            {
                Home = dir
            };
            var e = new Engine(p, true);
            long now = Json.Now;
            var w = e.Data.Five = new Window
            {
                Seen = now - 5,
                End = now + 3600,
                Used = 70
            };
            Require(e.Alert(now) == 0, "strict 30%");
            w.Used = 69;
            Require(e.Alert(now) == 1 && e.Alert(now - 1) == 0, "hour");
            w.Used = 85;
            Require(e.Alert(now + 1800) == 0, "strict 15%");
            w.Used = 84;
            Require(e.Alert(now + 1800) == 2, "half hour");
            w.Used = 95;
            Require(e.Alert(now + 3000) == 0, "strict 5%");
            w.Used = 94;
            Require(e.Alert(now + 3000) == 3, "10 minutes");
            e.Data.Samples.Add(8);
            var use = new PointData
            {
                At = now - 1,
                Tokens = 500,
                USD = .1
            };
            e.Accept(use, true);
            e.Persist();
            var restored = new Engine(p);
            restored.Accept(use, false);
            Require(Math.Abs(restored.Data.PaidSince - .1) < .00001, "no double debit on restart");
            Require(Math.Abs(restored.Money(now).Value - 2.66) < .001, "interim value");
            p.Pricing = 1;
            Require(Math.Abs(e.Capacity.Value - p.Month / 144) < .0001, "amortization");
            p.Places["screen"] = new[]
            {
                -12,
                5
            };
            Json.Save(Preferences.FileName, p);
            Require(Json.Load<Preferences>(Preferences.FileName).Places["screen"][0] == -12, "saved placement");
            e.Accept(new PointData { At = now, Short = new Window { Seen = now, End = now + 3610, Used = 7 } }, true);
            Require(e.Data.Closed.Count == 0, "rescheduled deadline");
        }

        static void Render(string dir)
        {
            var p = new Preferences();
            long n = Json.Now;
            var e = new Engine(p, true)
            {
                Ready = true,
                Model = "gpt-6.3-astra",
                LastToken = n,
                TaskSize = 44720,
                RpcStatus = "TEST"
            };
            e.Data.Samples.Add(7.67);
            e.Data.Five = new Window
            {
                Seen = n,
                Used = 32,
                End = n + 5020
            };
            e.Data.Week = new Window
            {
                Seen = n,
                Used = 58,
                End = n + 300000
            };
            for (int i = 0; i < 364; i++)
                e.Hours[DateTime.Today.AddDays(-i)] = (long)(272000 * Math.Pow(Math.Abs(Math.Sin(i * 3.66 + 1)), 3));
            for (int i = 1; i <= 36; i++)
                e.Data.Closed[(n - i * 18000).ToString()] = new[]
                {
                    60 + 20 * Math.Cos(i),
                    10 + 8 * Math.Cos(i),
                    n - i * 18000d - 12
                };
            var a = new Painter(e)
            {
                Width = 292,
                Height = 24,
                Level = .68,
                Pop = .68f
            };
            using (var strip = new Bitmap(1000, 605))
            using (var g = Graphics.FromImage(strip))
            {
                using (var backdrop = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 1000, 605), Color.FromArgb(134, 185, 228), Color.FromArgb(253, 218, 184), 31))
                    g.FillRectangle(backdrop, 0, 0, 1000, 605);
                using (var snap = a.Frame(3))
                    g.DrawImageUnscaled(snap, 62, 0);
                a.Hover = true;
                a.Width = 368;
                a.Height = 148;
                using (var snap = a.Frame(2.5f))
                    g.DrawImageUnscaled(snap, 40, 146);
                strip.Save(Path.Combine(dir, "render.png"), ImageFormat.Png);
            }

            foreach (bool night in new[]
            {
                false,
                true
            })
            {
                using (var d = new Dashboard(e, () =>
                {
                }, night))
                {
                    d.ClientSize = new Size(732, 622);
                    using (var b = new Bitmap(d.Width, d.Height))
                    {
                        d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size));
                        b.Save(Path.Combine(dir, night ? "night.png" : "day.png"));
                    }
                }
            }

            foreach (float scale in new[]
            {
                1,
                1.25f,
                1.5f
            })
            {
                foreach (int mode in Enumerable.Range(0, 6))
                {
                    p.Style = mode;
                    a.Mini = mode == 3;
                    a.Hover = false;
                    a.Width = mode == 2 ? 58 : 292;
                    a.Height = mode == 2 ? 58 : mode == 3 ? 4 : 24;
                    using (var b = a.Frame(scale))
                        Require(b.Height == Math.Round(a.Height * scale), "size");
                }
            }

            using (var s = new Settings(e, true))
            {
                using (var b = new Bitmap(s.Width, s.Height))
                    s.DrawToBitmap(b, s.ClientRectangle);
            }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.FirstOrDefault() == "app-server")
            {
                Serve();
                return;
            }

            Application.EnableVisualStyles();
            var dir = Directory.CreateDirectory(Path.Combine(args.Length > 0 ? args[0] : Path.GetTempPath(), "NOUN-test-" + Guid.NewGuid().ToString("N"))).FullName;
            Console.WriteLine(dir);
            TestData(dir);
            BoundaryTests(dir);
            Protocol(dir);
            Render(dir);
            Console.WriteLine("PASS: " + count);
        }
    }
}
