using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Linq;
using static Noun.Draw;

namespace Noun
{
    internal class Painter
    {
        readonly Engine e;
        readonly Preferences p;
        public bool Dark, Hover, Mini;
        public float Width, Height, Pop, Amount = 1, Roll = 1, Glint = 1, Pointer = .5f;
        public double? OldValue;
        public double Level = -1;
        public long Now => Json.Now;

        Color Ink => Dark ? C(0xf6fbff) : C(0x102237);

        Color Muted => Color.FromArgb(186, Ink);

        public Painter(Engine model)
        {
            e = model;
            p = e.P;
        }

        public string T(string z, string a) => p.T(z, a);
        public int FieldWidth(int i) => new[]
        {
            73,
            41,
            52,
            52,
            66,
            77,
            80,
            75,
            123,
            69,
            92
        }[i];
        public int Desired() => Math.Max(p.Fields == "0,1,2,3" ? 292 : 120, p.Keys().Sum(FieldWidth) + 36 + (p.Layout == 1 ? 36 : 0));
        string Field(int k)
        {
            var w = e.Data.Five;
            var b = e.Data.Week;
            var n = Now;
            switch (k)
            {
                case 0:
                    return Money(e.Money(n));
                case 1:
                    return Countdown(w, n);
                case 2:
                    return "5H " + Percent(w, n);
                case 3:
                    return "7D " + Percent(b, n);
                case 4:
                    return Countdown(b, n);
                case 5:
                    return T("今日 ", "Day ") + Unit(e.Day(DateTime.Today));
                case 6:
                    return T("任务 ", "Task ") + Unit(e.TaskSize);
                case 7:
                    return Unit(e.Speed(n)) + " tok/s";
                case 8:
                    return string.IsNullOrEmpty(e.Model) ? "—" : e.Model;
                case 9:
                    return e.Active ? T("工作中", "Working") : T("空闲", "Idle");
                case 10:
                    var used = w.Used;
                    double minutes = (n - (w.End - 18000)) / 60d;
                    return !w.Valid(n) || minutes <= 0 || used <= 0 ? "ETA —" : minutes * w.Left / used > w.End / 60d - n / 60d ? T("周期内充足", "ETA > reset") : "ETA " + Math.Ceiling(minutes * w.Left / used) + "m";
                default:
                    return "";
            }
        }

        public string Source()
        {
            var w = e.Data.Five;
            if (!e.Ready)
                return T("读取中", "Loading");
            if (w.Seen <= 0)
                return T("暂无 5h 数据", "No 5h data");
            if (!w.Valid(Now))
                return T("已到期 · 待同步", "Expired · pending");
            return (w.Official ? T("账户", "Account") : T("本机", "Local")) + " " + Json.Local(w.Seen).ToString("HH:mm") + (Now - w.Seen > 300 ? " *" : "");
        }

        public Bitmap Frame(float scale)
        {
            var b = new Bitmap(Math.Max(1, (int)Math.Round(Width * scale)), Math.Max(1, (int)Math.Round(Height * scale)), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b))
            {
                Setup(g);
                g.ScaleTransform(scale, scale);
                bool dock = p.Style == 0 || Mini;
                float w = Width, h = Height;
                float radius = p.Style == 2 && !Hover ? Math.Min(w, h) / 2 : Math.Min(18, h * .5f);
                using (var shp = Shape(.35f, .25f, w - .7f, h - .75f, radius, dock))
                {
                    g.SetClip(shp);
                    int a = p.Theme == 1 ? 116 : p.Theme == 2 ? 218 : 184;
                    if (Hover)
                        a = 221;
                    using (var brush = new LinearGradientBrush(new RectangleF(0, 0, w, h), Dark ? C(0x192e43, a + 22) : C(0xf7fcff, a + 20), Dark ? C(0x0a1520, a) : C(0xdce9f6, a), 82))
                        g.FillPath(brush, shp);
                    if (p.Style != 2 || Hover)
                        Liquid(g, w, h);
                    if (p.Beam && Pop > 0)
                        using (var pen = new Pen(C(0xc5faff, (int)(200 * Pop)), 1.5f)
                        {
                            DashPattern = new float[]
                            {
                                28,
                                110
                            },
                            DashOffset = -120 * Pop
                        })
                            g.DrawPath(pen, shp);
                    if (!p.NoGlint && Glint < 1)
                        using (var light = new LinearGradientBrush(new RectangleF(-65 + (w + 70) * Glint, 0, 64, h), C(0xffffff, 0), C(0xffffff, 0), 0f))
                        {
                            light.InterpolationColors = new ColorBlend
                            {
                                Positions = new[]
                                {
                                    0f,
                                    .55f,
                                    1f
                                },
                                Colors = new[]
                                {
                                    C(0xffffff, 0),
                                    C(0xffffff, 181),
                                    C(0xffffff, 0)
                                }
                            };
                            g.FillRectangle(light, -65 + (w + 70) * Glint, 0, 64, h);
                        }

                    if (!Mini && h > 12)
                    {
                        if (p.Style == 2 && !Hover)
                            Ball(g, w, h);
                        else if (Hover && h > 77)
                            Expanded(g, w, h);
                        else
                            Compact(g, w, h);
                    }

                    g.ResetClip();
                    using (var edge = new Pen(C(0xffffff, Dark ? 82 : 190), .8f))
                        g.DrawPath(edge, shp);
                    if (Hover && !p.NoGlint)
                        using (var high = new Pen(C(0xffffff, 140), 1.2f))
                            g.DrawLine(high, w * Pointer - 12, h - .9f, w * Pointer + 12, h - .9f);
                }
            }

            return b;
        }

        void Liquid(Graphics g, float w, float h)
        {
            var q = e.Data.Five;
            var week = e.Data.Week;
            float progress = Level < 0 ? 0 : (float)Level;
            if (!q.Valid(Now))
            {
                Box(g, Muted, w / 2 - 9, h - 2, 18, 1);
                return;
            }

            float inset = Mini ? 3 : 13, x = inset + (w - 2 * inset) * progress;
            float k = p.Power == 0 ? .55f : p.Power == 2 ? 1.32f : 1;
            double t = (1 - Pop) * 1.35;
            // Damped gravity wave plus a smaller, phase-shifted surface ripple and wetting at both edges.
            double kick = p.NoWater || Pop <= 0 ? 0 : k * Math.Exp(-2.5 * t) * Math.Min(1, t * 14) * Math.Min(1, Pop * 7);
            Func<float, float, float> surface = (z, phase) =>
            {
                double sag = Math.Exp(-z * 15) + Math.Exp(-(1 - z) * 15);
                double wave = 6.4 * Math.Sin(11 * t + phase) * Math.Cos(Math.PI * z) + 2.4 * Math.Sin(19 * t + .8 + phase) * Math.Cos(2 * Math.PI * z);
                return x + (float)(1.7 * sag - .6 + kick * wave);
            };
            var a = new PointF[33];
            for (int i = 0; i < a.Length; i++)
                a[i] = new PointF(surface(i / 32f, 0), i * h / 32);
            if (progress > .001)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddLines(a);
                    path.AddLine(a[32], new PointF(0, h));
                    path.AddLine(0, h, 0, 0);
                    path.CloseFigure();
                    using (var tint = new LinearGradientBrush(new RectangleF(0, 0, w, h), Dark ? C(0x72bbdb, 62) : C(0x8fcadf, 90), C(0xf3fbff, Dark ? 31 : 88), 80))
                    {
                        if (progress >= .999)
                            g.FillRectangle(tint, 0, 0, w, h);
                        else
                            g.FillPath(tint, path);
                    }

                    if (progress < .999 && !Mini)
                    {
                        using (var pen = new Pen(C(0xffffff, 188), 1.1f))
                            g.DrawLines(pen, a);
                        for (int i = 0; i < a.Length; i++)
                            a[i].X = surface(i / 32f, .54f) - 1.7f;
                        using (var pen = new Pen(C(0x4189a6, 80), .7f))
                            g.DrawLines(pen, a);
                    }
                }
            }

            float y = h - (Mini ? 2 : 1.75f);
            Box(g, Color.FromArgb(50, Ink), inset, y - .4f, w - inset * 2, .85f);
            Box(g, Dark ? C(0xe5faff) : C(0x47809a, 158), inset, y - .7f, x - inset, Mini ? 2.7f : 1.25f);
            if (Mini)
                return;
            if (p.Layout == 2 && week.Valid(Now))
                Box(g, Muted, inset, .5f, (w - inset * 2) * (float)week.Left / 100, 1);
            if (Pop <= 0 || progress < .002)
                return;
            if (!p.NoPulse)
            {
                float pos = inset + (x - inset) * Clamp(1 - Math.Pow(1 - Math.Min(t / .65, 1), 2));
                using (var pen = new Pen(C(0xffffff, (int)(230 * Pop)), 1.5f))
                    g.DrawLine(pen, Math.Max(inset, pos - 17), y, pos, y);
                Box(g, C(0xffffff, 200), pos - 1.7f, y - 1.7f, 3.2f, 3.2f);
            }

            if (p.ECG)
            {
                float m = x * .53f;
                using (var pen = new Pen(C(0xe4ffff, (int)(Pop * 228)), 1.1f))
                    g.DrawLines(pen, new PointF[] { new PointF(m - 8, y), new PointF(m - 3, y - 1), new PointF(m - 1, y - 6 * Pop), new PointF(m + 1, y), new PointF(m + 4, y - 2), new PointF(m + 8, y) });
            }

            if (p.NoParticles)
                return;
            for (int i = 0; i < (int)(16 * k); i++)
            {
                float life = Clamp((t - .025 * (i % 11) - .03) / (.58 + .042 * (i % 9)));
                if (life <= 0 || life >= 1)
                    continue;
                float v = (i * 43 % 19) / 19f;
                float py = (i % 4 == 0 ? .08f : .88f) * h + (v - .48f) * (float)Math.Sin(life * 3) * Math.Min(16, h * .55f) + life * life * 4 - 3 * life;
                float px = surface(Clamp(py / h), 0) + life * (13 + i * 17 % 32) * k;
                float r = (1.25f + i % 4 * .32f) * (.93f - life * .27f) * k;
                int alpha = (int)(235 * Math.Sin(Math.PI * life));
                if (py > .24 * h && py < .72 * h)
                    alpha /= 3;
                using (var pen = new Pen(C(0x295c7c, alpha * 2 / 3), .65f))
                    g.DrawEllipse(pen, px - r, py - r, r * 2, r * 2);
                using (var fill = new SolidBrush(C(0xfaffff, alpha)))
                    g.FillEllipse(fill, px - r, py - r, r * 2, r * 2);
                Box(g, C(0xffffff, alpha), px - .5f * r, py - .7f * r, r * .94f, r * .85f);
            }
        }

        Color Warning()
        {
            var tier = e.Alert(Now);
            int a = tier >= 2 && !p.NoBreath ? (int)(218 + 36 * Math.Cos(Environment.TickCount * .0032)) : 255;
            if (tier == 3) return C(Dark ? 0xff8178 : 0xc12324, a);
            if (tier == 2) return C(Dark ? 0xffb36b : 0xb34908, a);
            if (tier == 0) return Ink;
            var amber = C(Dark ? 0xffd298 : 0xad5311);
            float t = .6f + .4f * Clamp((3600 - (e.Data.Five.End - Now)) / 1800d);
            int Mix(int from, int to) => (int)(from + t * (to - from));
            return Color.FromArgb(Mix(Ink.R, amber.R), Mix(Ink.G, amber.G), Mix(Ink.B, amber.B));
        }

        void Price(Graphics g, float x, float y, float w, float h, float size)
        {
            var value = e.Money(Now);
            var c = Warning();
            string s = Money(value);
            if (!value.HasValue && e.Data.Five.Valid(Now))
                s = T("校准中", "Learning");
            string old = Money(OldValue);
            if (s.Length >= 8) size = Math.Min(size, w / (.68f * s.Length));
            if (p.NoRoll || Roll >= 1 || !value.HasValue || !OldValue.HasValue || old.Length != s.Length || old == s)
            {
                Text(g, s, x, y, w, h, size, c, true, 1);
                return;
            }

            var state = g.Save();
            g.SetClip(new RectangleF(x, y, w, h), CombineMode.Intersect);
            float z = Roll * Roll * (3 - 2 * Roll), dy = OldValue > value ? h : -h;
            Text(g, old, x, y + z * dy, w, h, size, c, true, 1);
            Text(g, s, x, y + (z - 1) * dy, w, h, size, c, true, 1);
            g.Restore(state);
        }

        void Compact(Graphics g, float w, float h)
        {
            bool receipt = !p.NoToast && e.LastTask >= 0 && Now - e.LastFinish < 4;
            if (receipt || !p.NoLoss && e.LastReset > 0 && Now - e.LastReset < 4)
            {
                Text(g, receipt ? T("本次估算  −¥", "Task  −¥") + e.LastTask.ToString("0.00") : T("5 小时额度已重置", "5h reset"), 6, 0, w - 12, h - 2, 12, Ink, true, 1);
                return;
            }

            int[] keys = p.Keys();
            if (p.Layout == 3 && e.Alert(Now) > 0)
                keys = new[]
                {
                    0,
                    1,
                    2
                };
            int wanted = keys.Sum(FieldWidth) + (p.Layout == 1 ? 36 : 0);
            float x = (w - wanted) / 2;
            foreach (var i in keys)
            {
                float fw = FieldWidth(i);
                if (i == 0)
                    Price(g, x, 0, fw, h - 2, 14);
                else
                {
                    if (p.Layout == 1 && (i == 2 || i == 3))
                    {
                        Ring(g, x + 2, h / 2 - 8, 14, i == 2 ? e.Data.Five : e.Data.Week, 1.75f);
                        x += 18;
                    }

                    Text(g, Field(i), x, 0, fw, h - 2, i == 2 || i == 3 ? 12 : 11.2f, i == 2 || i == 3 ? Ink : Muted, i == 2 || i == 3, 1);
                }

                x += fw;
            }

            if (!e.Ready || !e.Data.Five.Valid(Now) || Now - e.Data.Five.Seen > 300)
                Box(g, Muted, w - 17, h / 2 - 2, 4, 4);
        }

        void Ring(Graphics g, float x, float y, float d, Window s, float r)
        {
            using (var back = new Pen(Color.FromArgb(43, Ink), r))
                g.DrawEllipse(back, x, y, d, d);
            if (s.Valid(Now) && s.Left > 0)
                using (var pen = new Pen(Ink, r)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                })
                    g.DrawArc(pen, x, y, d, d, -90, (float)s.Left * 3.6f);
        }

        void Ball(Graphics g, float w, float h)
        {
            Ring(g, 5, 5, w - 10, e.Data.Five, 2.6f);
            Ring(g, 10, 10, w - 20, e.Data.Week, 2);
            Text(g, Percent(e.Data.Five, Now), 9, 0, w - 18, h, 10, Ink, true, 1);
        }

        void Expanded(Graphics g, float w, float h)
        {
            Price(g, 14, 6, 108, 27, 18);
            Text(g, T("5 小时估值", "5h estimate"), 123, 7, 97, 25, 11, Muted);
            Text(g, Source(), w - 159, 7, 142, 25, 10, Muted, false, 2);
            for (int i = 0; i < 2; i++)
            {
                var q = i == 0 ? e.Data.Five : e.Data.Week;
                float y = i * 25 + 38;
                Text(g, i == 0 ? "5H" : "7D", 20, y, 28, 19, 12, Ink, true);
                Box(g, Color.FromArgb(44, Ink), 50, y + 8, w - 214, 4);
                if (q.Valid(Now))
                    Box(g, Ink, 50, y + 8, (w - 214) * (float)q.Left / 100, 4);
                Text(g, Percent(q, Now), w - 163, y, 55, 19, 12, Ink, true, 2);
                Text(g, Countdown(q, Now, true), w - 101, y, 80, 19, 11.5f, Muted, false, 2);
            }

            Box(g, Color.FromArgb(42, Ink), 19, 93, w - 38, 1);
            Text(g, Field(5) + " tokens", 18, 98, 143, 20, 11, Ink, true);
            Text(g, Field(7) + "   ·   " + Field(9), 155, 98, w - 175, 20, 11, Ink, false, 2);
            string hint = (!e.Data.Five.Valid(Now) ? T("等待 Codex · 右键检查数据源", "Waiting for Codex · right-click for settings") : Field(8) + "   ·   " + Field(6) + "   ·   " + Field(10));
            Text(g, hint, 18, 119, w - 34, 20, 10.5f, Muted);
        }
    }
}
