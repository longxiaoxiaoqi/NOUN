using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static Noun.Draw;

namespace Noun
{
    internal sealed class Dashboard : Form
    {
        readonly Engine e;
        readonly Action config;
        readonly bool night;
        int period = 1, pick = -1, cell = -1;
        float scale = 1;
        Color ink, muted, accent, rule;
        string T(string z, string a) => e.P.T(z, a);
        public Dashboard(Engine engine, Action settings, bool dark)
        {
            e = engine;
            config = settings;
            night = dark;
            Text = T("NOUN   用量概览", "NOUN   Usage");
            Icon = Draw.Icon();
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            KeyPreview = true;
            ink = night ? C(0xf4faff) : C(0x132436);
            muted = night ? C(0xb5c6d9) : C(0x54687b);
            accent = night ? C(0x87caed) : C(0x214e70);
            rule = Color.FromArgb(31, ink);
            var screen = Screen.FromPoint(Cursor.Position);
            scale = Math.Min(Win.Scale(screen), (screen.WorkingArea.Height - 60) / 622f);
            ClientSize = new Size((int)(732 * scale), (int)(622 * scale));
            KeyDown += (o, a) =>
            {
                if (a.KeyCode == Keys.Escape)
                    Close();
                else if (a.KeyCode == Keys.Left || a.KeyCode == Keys.Right)
                {
                    pick = Math.Min(Count - 1, Math.Max(0, pick + (a.KeyCode == Keys.Left ? -1 : 1)));
                    Invalidate();
                }
            };
            MouseMove += (o, m) =>
            {
                int x = (int)(m.X / scale), y = (int)(m.Y / scale);
                int col = (int)Math.Floor((x - 28) / 13d), row = (int)Math.Floor((y - 443) / 13d);
                int c = col >= 0 && col < 52 && row >= 0 && row < 7 ? col * 7 + row : -1;
                int j = y >= 213 && y <= 354 && x >= 61 && x <= 706 ? (int)Math.Round(Math.Max(0, Math.Min(1, (x - 68) / 624d)) * (Count - 1)) : -1;
                if (j != pick || cell != c)
                {
                    pick = j;
                    cell = c;
                    Invalidate();
                }

                Cursor = (y < 59 && x >= 457 || y > 575 && x >= 546) ? Cursors.Hand : j >= 0 || c >= 0 ? Cursors.Cross : Cursors.Default;
            };
            MouseClick += (o, m) =>
            {
                float x = m.X / scale, y = m.Y / scale;
                if (y < 59 && x >= 457 && x < 703)
                {
                    period = (int)((x - 457) / 82);
                    pick = -1;
                    Invalidate();
                }

                if (y > 575 && x >= 546)
                    config();
            };
        }

        int Count => period == 0 ? 24 : period == 1 ? 7 : DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month);

        static long Unix(DateTime d) => new DateTimeOffset(d).ToUnixTimeSeconds();
        protected override void OnPaint(PaintEventArgs args)
        {
            var g = args.Graphics;
            Setup(g);
            scale = ClientSize.Width / 732f;
            g.ScaleTransform(scale, scale);
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, 732, 622), night ? C(0x112130) : C(0xfafcfe), night ? C(0x1a3447) : C(0xe7f0f9), 53f))
                g.FillRectangle(b, 0, 0, 733, 624);
            void Txt(string s, float x, float y, float w, float h, float size, Color c, bool bold = false, int a = 0) => Draw.Text(g, s, x, y, w, h, size, c, bold, a);
            void Rule(int y) => Box(g, rule, 28, y, 676, 1);
            g.DrawIcon(Icon, new Rectangle(28, 22, 29, 29));
            Txt("N O U N", 65, 16, 102, 37, 18, ink, true);
            Txt(T("用量概览", "Usage"), 173, 18, 170, 35, 12, muted);
            Box(g, Color.FromArgb(19, ink), 457, 17, 246, 37, 14);
            Box(g, night ? C(0x3a556b) : Color.White, 460 + period * 82, 20, 76, 31, 11);
            for (int i = 0; i < 3; i++)
                Txt(T("今日 本周 本月", "Today Week Month").Split(' ')[i], 457 + 82 * i, 17, 82, 37, 13, i == period ? ink : muted, i == period, 1);
            DateTime today = DateTime.Today;
            var start = period == 0 ? today : period == 1 ? today.AddDays(-((int)today.DayOfWeek + 6) % 7) : today.AddDays(1 - today.Day);
            int length = Count;
            var data = new long[length];
            var byDay = e.Hours.GroupBy(x => x.Key.Date).ToDictionary(x => x.Key, x => x.Sum(a => a.Value));
            bool cloud = period != 0 && e.P.AccountDays && e.CloudDays.Count > 0;
            if (cloud)
                byDay = e.CloudDays;
            long Day(DateTime d) => byDay.TryGetValue(d, out var val) ? val : 0;
            for (int i = 0; i < length; i++)
            {
                if (period == 0)
                    e.Hours.TryGetValue(start.AddHours(i), out data[i]);
                else
                    data[i] = Day(start.AddDays(i));
            }

            var util = e.UsedIn(Unix(start), Unix(today.AddDays(1)), out double loss, out int records);
            string hint = T("当前 5 小时", "Current 5h");
            if (records == 0 && e.Data.Five.Valid(Json.Now))
                util = e.Data.Five.Used;
            string[] labels =
            {
                T("Token 用量", "Tokens"),
                T("额度利用率", "Utilization"),
                T("未用额度估值", "Unused estimate")
            };
            string[] values =
            {
                e.Ready ? Unit(data.Sum()) : "…",
                util < 0 ? "—" : util.ToString("0.#") + "%",
                loss < 0 || e.P.HideCost ? "—" : Money(loss)
            };
            for (int i = 0; i < 3; i++)
            {
                int x = 28 + i * 232;
                if (i > 0)
                    Box(g, rule, x - 16, 80, 1, 74);
                Txt(labels[i], x, 73, 208, 22, 12, muted);
                Txt(values[i], x - 3, 94, 219, 43, 29, ink, true);
            }

            Txt(cloud ? T("账户日汇总", "Account daily totals") : T("本机记录", "On this device") + " · " + e.FileCount, 28, 138, 215, 19, 11, muted);
            if (util >= 0)
            {
                Box(g, rule, 263, 143, 165, 4);
                Box(g, accent, 263, 143, 165 * (float)util / 100, 4);
            }

            Txt(records == 0 ? hint : T("已重置周期", "Closed windows") + " · " + records, 493, 138, 205, 19, 11, muted);
            Rule(173);
            int filled = period == 0 ? DateTime.Now.Hour + 1 : (today - start).Days + 1;
            int selected = pick < 0 ? Array.IndexOf(data, data.Max()) : Math.Min(filled - 1, pick);
            string Label(int i) => period == 0 ? i.ToString("D2") + ":00" : period == 1 ? T("周一 周二 周三 周四 周五 周六 周日", "Mon Tue Wed Thu Fri Sat Sun").Split(' ')[i] : (i + 1).ToString();
            Txt(T("Token 趋势", "Token activity"), 28, 185, 210, 24, 14, ink, true);
            string badge = period == 2 ? start.AddDays(selected).ToString("MM/dd") : Label(selected);
            Box(g, Color.FromArgb(17, ink), 484, 184, 217, 25, 8);
            Txt(badge + "  ·  " + data[selected].ToString("N0") + " tokens", 484, 184, 217, 25, 11.5f, accent, true, 1);
            double max = Math.Max(3, data.Max());
            double step = Math.Pow(10, Math.Floor(Math.Log10(max)) - 1);
            max = Math.Ceiling(max / (3 * step)) * 3 * step;
            for (int i = 0; i <= 3; i++)
            {
                int y = 228 + i * 41;
                Txt(Unit(max * (3 - i) / 3), 6, y - 9, 56, 18, 10, muted, false, 2);
                using (var pen = new Pen(rule, 1)
                {
                    DashStyle = DashStyle.Dash
                })
                    g.DrawLine(pen, 68, y, 692, y);
            }

            selected = Math.Min(selected, filled - 1);
            var pts = new PointF[filled];
            for (int i = 0; i < length; i++)
            {
                float x = 68 + i * 624f / (length - 1);
                if (i < filled)
                    pts[i] = new PointF(x, 351 - (float)(data[i] / max * 123));
                if (period == 1 || i == 0 || i == length - 1 || period == 0 && i % 6 == 0 || period == 2 && (i + 1) % 5 == 0 && length - 1 - i > 1)
                    Txt(Label(i), x - 26, 356, 52, 20, 11, muted, false, 1);
            }

            if (pts.Length > 1)
                using (var path = new GraphicsPath())
                {
                    for (int i = 1; i < pts.Length; i++)
                    {
                        var a = pts[i - 1];
                        var b = pts[i];
                        float mid = (a.X + b.X) / 2;
                        path.AddBezier(a, new PointF(mid, a.Y), new PointF(mid, b.Y), b);
                    }

                    using (var line = new Pen(accent, 2.2f))
                        g.DrawPath(line, path);
                    path.AddLine(pts.Last(), new PointF(pts.Last().X, 351));
                    path.AddLine(pts.Last().X, 351, 68, 351);
                    path.CloseFigure();
                    using (var fill = new LinearGradientBrush(new Rectangle(68, 225, 625, 129), Color.FromArgb(63, accent), Color.FromArgb(0, accent), 90f))
                        g.FillPath(fill, path);
                }

            var pt = pts[selected];
            using (var pen = new Pen(muted, 1)
            {
                DashStyle = DashStyle.Dot
            })
                g.DrawLine(pen, pt.X, pt.Y, pt.X, 351);
            Box(g, Color.FromArgb(42, accent), pt.X - 8, pt.Y - 8, 16, 16, 8);
            Box(g, Color.White, pt.X - 5, pt.Y - 5, 10, 10, 5);
            Box(g, accent, pt.X - 3.6f, pt.Y - 3.6f, 7.2f, 7.2f, 4);
            Rule(386);
            Txt(T("年度活跃度", "Annual activity"), 28, 397, 200, 25, 14, ink, true);
            var first = today.AddDays(6 - ((int)today.DayOfWeek + 6) % 7 - 363);
            int active = 0, prev = -5;
            long peak = Math.Max(1, byDay.Where(x => x.Key >= first).Select(x => x.Value).DefaultIfEmpty().Max());
            Color Shade(int k) => Color.FromArgb(22 + k * 46, accent);
            for (int i = 0; i < 364; i++)
            {
                var date = first.AddDays(i);
                int x = 28 + i / 7 * 13, y = 443 + i % 7 * 13;
                if ((i == 0 || date.Day == 1) && i / 7 - prev >= 3 && i / 7 < 50)
                {
                    Txt(date.ToString(e.P.English ? "MMM" : "M月", System.Globalization.CultureInfo.InvariantCulture), x - 1, 421, 46, 19, 10, muted);
                    prev = i / 7;
                }

                if (date > today)
                    continue;
                long amount = Day(date);
                if (amount > 0)
                    active++;
                int rank = (int)Math.Ceiling(Math.Sqrt((double)amount / peak) * 5);
                Box(g, Shade(rank), x, y, 10.6f, 10.6f, 2);
                if (cell == i)
                    using (var pen = new Pen(ink, 1))
                        g.DrawRectangle(pen, x - 1, y - 1, 12, 12);
            }

            Txt(T("活跃 " + active + " 天", active + " active days"), 510, 398, 190, 22, 12, muted, false, 2);
            Txt(cell < 0 || first.AddDays(cell) > today ? T("近 52 周 · 每格代表一天", "52 weeks · One cell per day") : first.AddDays(cell).ToString("yyyy/MM/dd") + "   ·   " + Day(first.AddDays(cell)).ToString("N0") + " tokens", 28, 540, 480, 22, 11, muted);
            Txt(T("少", "Less"), 539, 541, 42, 20, 11, muted, false, 2);
            for (int i = 0; i < 6; i++)
                Box(g, Shade(i), 589 + i * 12, 546, 9, 9, 2);
            Txt(T("多", "More"), 666, 540, 43, 22, 11, muted);
            Rule(572);
            Txt((new Painter(e)).Source() + "   ·   " + e.RpcStatus + "   ·   " + T("估值样本 ", "Samples ") + e.Data.Samples.Count, 26, 581, 539, 27, 11, muted);
            Txt(T("设置   ↗", "Settings   ↗"), 560, 579, 141, 30, 13, accent, true, 2);
        }
    }
}
