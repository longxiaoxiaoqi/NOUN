using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Noun
{
    internal static class Json
    {
        [ThreadStatic]
        static JavaScriptSerializer parser;
        public static Map Read(string line) => (parser ?? (parser = new JavaScriptSerializer
        {
            MaxJsonLength = 4194304
        })).Deserialize<Map>(line);
        public static Map Obj(this Map m, string k) => m != null && m.TryGetValue(k, out object v) ? v as Map : null;
        public static string Str(this Map m, string k) => m != null && m.TryGetValue(k, out object v) ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        public static double Num(this Map m, string k, double fallback = 0) => double.TryParse(m.Str(k), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && !double.IsInfinity(n) && !double.IsNaN(n) ? n : fallback;
        public static T Load<T>(string file)
            where T : new()
        {
            try
            {
                return new JavaScriptSerializer().Deserialize<T>(File.ReadAllText(file)) ?? new T();
            }
            catch
            {
                return new T();
            }
        }

        public static void Save(string file, object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var tmp = file + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(value), new UTF8Encoding(false));
            if (File.Exists(file))
                File.Replace(tmp, file, null);
            else
                File.Move(tmp, file);
        }

        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static DateTime Local(long s) => DateTimeOffset.FromUnixTimeSeconds(s).LocalDateTime;
    }

    public class Preferences
    {
        public bool AccountDays, English, NoShrink, ShowFull, NoWarn, NoBreath, NoLoss, NoToast, NoParticles, NoWater, NoRoll, NoPulse, Beam, ECG, DisableRpc, HideCost, NoGlint, NoPredict, NoGrow;
        public int Height = 24, Style, Theme, Power = 1, Pricing, Layout, Align = 1;
        public string Fields = "0,1,2,3", Monitor = "", Exe = "", Home = "";
        public double Fx = 7, Custom = 100, Month = 140;
        public Dictionary<string, int[]> Places = new Dictionary<string, int[]>();
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOUN");
        public static string FileName => Path.Combine(Dir, "preferences.json");

        public string T(string zh, string en) => English ? en : zh;
        public int[] Keys() => (Fields ?? "").Split(',').Select(v => int.TryParse(v, out int n) ? n : -1).Where(n => n >= 0 && n <= 10).Distinct().DefaultIfEmpty(2).ToArray();
        public string Root => !String.IsNullOrWhiteSpace(Home) ? Home : Environment.GetEnvironmentVariable("CODEX_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
    }

    public class Window
    {
        public long End, Seen;
        public double Used;
        public bool Official;
        public double Left => Math.Max(0, 100 - Used);

        public bool Valid(long now) => Seen > 0 && End > now;
        public static Window Parse(Map m, long stamp, bool rpc, out int duration)
        {
            duration = (int)m.Num("windowDurationMins", m.Num("window_minutes", m.Num("window_duration_mins")));
            double used = m.Num("usedPercent", m.Num("used_percent", -1));
            long end = (long)m.Num("resetsAt", m.Num("resets_at"));
            return end > 0 && end < 253402300800 && stamp > 0 && used >= 0 && used <= 100 ? new Window
            {
                Seen = stamp,
                End = end,
                Used = used,
                Official = rpc
            }

            : null;
        }
    }

    public class State
    {
        public Window Five = new Window(), Week = new Window();
        public Dictionary<string, double[]> Closed = new Dictionary<string, double[]>();
        public List<double> Samples = new List<double>();
        public double RunningUsd, PaidSince;
        public long BaselineEnd, LastPricedAt;
        public double Baseline = -1;
    }

    internal class PointData
    {
        public long At, Tokens;
        public double USD;
        public Window Short, Long;
        public Dictionary<DateTime, long> Days;
        public string Model, Task;
        public bool Unknown, Start, Finish;
        public void Quota(Map q, bool api)
        {
            if (q == null)
                return;
            string bucket = q.Str("limit_id") + q.Str("limitId");
            if (bucket != "" && bucket != "codex")
                return;
            foreach (string key in new[]
            {
                "primary",
                "secondary"
            })
            {
                Window window = Window.Parse(q.Obj(key), At, api, out var span);
                if (span == 300)
                    Short = window;
                if (span == 10080)
                    Long = window;
            }
        }
    }

    internal class ModelCost
    {
        // Standard USD per million. Cached reads are a subset of input. Output includes reasoning.
        public static double Bill(string model, long input, long cached, long output, long writes, out bool unknown)
        {
            unknown = false;
            double i, c, o;
            switch (model ?? "")
            {
                case "gpt-6.3-astra":
                case "gpt-6.2-astra":
                    i = 8;
                    c = .4;
                    o = 40;
                    break;
                case "gpt-6-astra":
                    i = 10;
                    c = 1;
                    o = 50;
                    break;
                case "gpt-6.1-sol":
                case "gpt-6.2-sol":
                    i = 2;
                    c = .1;
                    o = 10;
                    break;
                case "gpt-6.1-terra":
                    i = 1;
                    c = .05;
                    o = 5;
                    break;
                case "gpt-6-luna":
                    i = .10;
                    c = .01;
                    o = .5;
                    break;
                default:
                    unknown = true;
                    return 0;
            }

            if (input > 272000)
            {
                i *= 2;
                c *= 2;
                o *= 1.5;
            }

            cached = Math.Min(input, Math.Max(0, cached));
            writes = Math.Min(input - cached, Math.Max(0, writes));
            return ((input - cached) * i + cached * c + output * o + writes * i * .25) / 1000000;
        }
    }

    internal class Engine
    {
        public readonly Preferences P;
        public State Data;
        public Dictionary<DateTime, long> CloudDays = new Dictionary<DateTime, long>();
        public Dictionary<DateTime, long> Hours = new Dictionary<DateTime, long>();
        public Dictionary<string, (long at, long count, double cost, bool unknown)> Tasks = new Dictionary<string, (long, long, double, bool)>();
        public string Model = "", RpcStatus = "", Stored = "", Note = "";
        public double LastTask = -1, LatestCost;
        public long TaskSize, LastToken, LastFinish, LastReset, LastSync, LastEvent;
        public int FileCount, Errors, UnknownCount;
        public long Total, Revision;
        public bool Ready, BusyRead;
        public bool Active => Tasks.Any(v => Json.Now - v.Value.at < 1800);

        public double? Capacity
        {
            get
            {
                switch (P.Pricing)
                {
                    case 1:
                        return P.Month * 5 / 720;
                    case 2:
                        return P.Custom;
                    case 3:
                        return Data.Samples.Count == 0 ? (double? )null : Data.Samples.Last() * P.Fx;
                    default:
                        if (Data.Samples.Count == 0)
                            return null;
                        var a = Data.Samples.OrderBy(x => x).ToList();
                        return (a[(a.Count - 1) / 2] + a[a.Count / 2]) * .5 * P.Fx;
                }
            }
        }

        public double? Money(long now)
        {
            var w = Data.Five;
            if (!w.Valid(now) || !Capacity.HasValue)
                return null;
            return Math.Max(0, Capacity.Value * w.Left * .01 - (P.NoPredict || P.Pricing == 1 || P.Pricing == 2 ? 0 : Data.PaidSince * P.Fx));
        }

        public int Alert(long now)
        {
            var w = Data.Five;
            if (P.NoWarn || !w.Valid(now))
                return 0;
            long seconds = w.End - now;
            return seconds <= 600 && w.Left > 5 ? 3 : seconds <= 1800 && w.Left > 15 ? 2 : seconds <= 3600 && w.Left > 30 ? 1 : 0;
        }

        public string Ledger => Path.Combine(Preferences.Dir, "windows-" + Hash(P.Root) + ".json");

        static string Hash(string s)
        {
            using (var h = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant())), 0, 8).Replace("-", "");
        }

        readonly long priorPriced;
        public Engine(Preferences p, bool fresh = false)
        {
            P = p;
            Data = fresh ? new State() : Json.Load<State>(Ledger);
            priorPriced = Data.LastPricedAt;
        }

        public void Persist()
        {
            try
            {
                Json.Save(Ledger, Data);
                Stored = "";
            }
            catch
            {
                Stored = P.T("无法保存历史", "Cannot save history");
            }
        }

        public long Day(DateTime d) => Hours.Where(k => k.Key.Date == d.Date).Sum(k => k.Value);
        public double UsedIn(long a, long b, out double loss, out int n)
        {
            int count = 0;
            double sum = 0;
            loss = 0;
            bool known = true;
            foreach (var row in Data.Closed)
            {
                if (!long.TryParse(row.Key, out long end) || end < a || end >= b)
                    continue;
                sum += row.Value[0];
                count++;
                if (row.Value[1] < 0)
                    known = false;
                else
                    loss += row.Value[1];
            }

            n = count;
            if (!known || n == 0)
                loss = -1;
            return count > 0 ? sum / count : -1;
        }

        readonly Queue<(long, long)> recent = new Queue<(long, long)>();
        public double Speed(long now)
        {
            while (recent.Count > 0 && recent.Peek().Item1 <= now - 10)
                recent.Dequeue();
            return recent.Sum(e => e.Item2) / 10d;
        }

        public void Accept(PointData e, bool live)
        {
            var s = Data;
            long at = e.At;
            if (e.Start && e.Task != null)
                Tasks[e.Task] = (at, 0, 0, false);
            if (e.Tokens > 0)
            {
                if (e.Unknown)
                    UnknownCount++;
                var dt = Json.Local(at);
                var key = dt.Date.AddHours(dt.Hour);
                Hours.TryGetValue(key, out var n);
                Hours[key] = n + e.Tokens;
                Total += e.Tokens;
                if (e.Task != null)
                {
                    Tasks.TryGetValue(e.Task, out var task);
                    Tasks[e.Task] = (at, task.count + e.Tokens, task.cost + e.USD, task.unknown || e.Unknown);
                    if (at >= LastToken)
                        TaskSize = task.count + e.Tokens;
                }

                if (at >= LastToken)
                {
                    LastToken = at;
                    Model = e.Model ?? "";
                }

                if (live && at >= Json.Now - 10)
                {
                    recent.Enqueue((at, e.Tokens));
                    LastEvent = at;
                    LatestCost = e.USD;
                }

                if (at > s.Five.Seen && s.Five.End > at && (live || at > priorPriced))
                {
                    s.RunningUsd += e.USD;
                    s.PaidSince += e.USD;
                    s.LastPricedAt = at;
                }
            }

            if (e.Finish && e.Task != null && Tasks.TryGetValue(e.Task, out var fin))
            {
                Tasks.Remove(e.Task);
                if (live && at >= Json.Now - 15 && fin.count > 0)
                {
                    LastTask = fin.unknown ? -1 : fin.cost * P.Fx;
                    LastFinish = at;
                }
            }

            if (e.Long != null && (at > s.Week.Seen || at == s.Week.Seen && (e.Long.Official || !s.Week.Official)))
                s.Week = e.Long;
            var w = e.Short;
            if (w != null && (live || at > s.Five.Seen) && at >= s.Five.Seen && (at > s.Five.Seen || w.Official || !s.Five.Official))
            {
                var old = s.Five;
                bool changed = old.End != w.End;
                if (changed && old.Seen > 0 && at >= old.End && w.End > old.End)
                {
                    if (!P.NoLoss && !s.Closed.ContainsKey(old.End.ToString()) && old.End > old.Seen && old.End - old.Seen <= 18000)
                        s.Closed[old.End.ToString()] = new[]
                        {
                            old.Used,
                            Capacity.HasValue ? old.Left * .01 * Capacity.Value : -1d,
                            (double)old.Seen
                        };
                    if (live && at >= Json.Now - 60)
                        LastReset = at;
                }

                if (changed || s.Baseline < 0 || s.BaselineEnd != w.End || w.Used < old.Used)
                {
                    s.Baseline = w.Used;
                    s.BaselineEnd = w.End;
                    s.RunningUsd = 0;
                }
                else if (w.Used - s.Baseline >= 3 && s.RunningUsd > 0)
                {
                    double sample = 100 * s.RunningUsd / (w.Used - s.Baseline);
                    if (sample > 0 && sample < 100000)
                    {
                        s.Samples.Add(sample);
                        if (s.Samples.Count > 25)
                            s.Samples.RemoveAt(0);
                    }

                    s.Baseline = w.Used;
                    s.RunningUsd = 0;
                }

                s.PaidSince = 0;
                s.Five = w;
            }

            Revision++;
        }
    }
}
