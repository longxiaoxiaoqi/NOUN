using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
using System.Threading;
using static Noun.Draw;

[assembly: AssemblyTitle("NOUN")]
[assembly: AssemblyProduct("NOUN")]
[assembly: AssemblyDescription("NOUN Desktop for Windows 11")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace Noun
{
    static class App
    {
        [STAThread]
        public static void Main()
        {
            using (var mutex = new Mutex(true, @"Local\NOUN-1356520a", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("NOUN 已在运行。请查看系统托盘。\nNOUN is already running. Check the tray.", "NOUN");
                    return;
                }

                Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var prefs = Json.Load<Preferences>(Preferences.FileName);
                while (true)
                {
                    using (var host = new Host(prefs))
                    {
                        Application.Run(host);
                        if (!host.Restart)
                            break;
                    }
                }
            }
        }
    }

    internal sealed class Host : Form
    {
        internal bool Presented, Restart;
        readonly Preferences p;
        readonly Engine e;
        readonly Painter art;
        readonly LogReader reader;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Icon logo = Draw.Icon();
        readonly System.Windows.Forms.Timer frame = new System.Windows.Forms.Timer
        {
            Interval = 200
        };
        readonly Stopwatch watch = Stopwatch.StartNew();
        Screen screen;
        float scale = 1, zoom;
        long lastCheck = -3000, rpcTime = -400000, lastPaint = -3000, lastScan = -3000, lastMotion = -2000, rollTime = -2000, resetTime = -2000, lastTheme = -5000, lastStep;
        int occupancy = 0;
        bool hidden, drag, hold, inside, query, closing, hotkey, forcePaint = true;
        long entered;
        Point start, orig;
        double? lastValue;
        double target = -1, initial = -1;
        Dashboard dash;
        ContextMenuStrip menu;
        string cli;
        string T(string cn, string en) => p.T(cn, en);
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x8000000;
                return cp;
            }
        }

        public Host(Preferences prefs)
        {
            p = prefs;
            e = new Engine(p);
            reader = new LogReader(p.Root);
            art = new Painter(e);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            Text = "NOUN";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(1, 1);
            Icon = logo;
            tray.Icon = logo;
            tray.Text = "NOUN";
            tray.MouseClick += (s, m) =>
            {
                if (m.Button == MouseButtons.Left)
                    Toggle();
            };
            frame.Tick += (s, a) => Tick();
            MouseMove += (s, m) =>
            {
                if (hold && (Math.Abs(Cursor.Position.X - start.X) > 4 || Math.Abs(Cursor.Position.Y - start.Y) > 4) && p.Style != 0 && p.Style != 3 && p.Style != 4)
                {
                    drag = true;
                    var pt = Cursor.Position;
                    Location = new Point(orig.X + pt.X - start.X, orig.Y + pt.Y - start.Y);
                }

                if (art.Hover && !p.NoGlint)
                {
                    art.Pointer = Clamp(m.X / (double)Math.Max(1, Width));
                    forcePaint = true;
                }
            };
            MouseDown += (s, m) =>
            {
                if (m.Button == MouseButtons.Left)
                {
                    start = Cursor.Position;
                    orig = Location;
                    hold = true;
                    Capture = true;
                }
            };
            MouseUp += (s, m) =>
            {
                if (m.Button == MouseButtons.Right)
                {
                    menu.Show(Cursor.Position);
                    return;
                }

                hold = false;
                Capture = false;
                if (drag)
                {
                    drag = false;
                    var dest = Screen.FromPoint(Cursor.Position);
                    p.Monitor = dest.DeviceName;
                    p.Places[p.Monitor] = new[]
                    {
                        Left - dest.WorkingArea.Left + Width / 2,
                        Top - dest.WorkingArea.Top
                    };
                    Save();
                    Reload();
                }
                else if (m.Button == MouseButtons.Left)
                    Details();
            };
        }

        protected override void OnShown(EventArgs a)
        {
            base.OnShown(a);
            hotkey = Win.RegisterHotKey(Handle, 201, 0x4003, (uint)Keys.N);
            tray.Visible = true;
            Reload();
            Tick();
            frame.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312 && m.WParam.ToInt32() == 201)
            {
                Toggle();
                return;
            }

            if (m.Msg == 0x7e || m.Msg == 0x2e0)
            {
                lastCheck = -3000;
                forcePaint = true;
            }

            if (m.Msg == 0x21)
            {
                m.Result = (IntPtr)3;
                return;
            }

            base.WndProc(ref m);
        }

        protected override void OnFormClosed(FormClosedEventArgs a)
        {
            closing = true;
            frame.Stop();
            frame.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu?.Dispose();
            logo.Dispose();
            if (hotkey)
                Win.UnregisterHotKey(Handle, 201);
            dash?.Close();
            base.OnFormClosed(a);
        }

        public void Save()
        {
            try
            {
                Json.Save(Preferences.FileName, p);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "NOUN");
            }
        }

        void Toggle()
        {
            hidden = !hidden;
            forcePaint = true;
            Tick();
        }

        internal void Details()
        {
            if (dash == null || dash.IsDisposed)
            {
                dash = new Dashboard(e, Options, art.Dark);
                dash.Show();
            }
            else
            {
                dash.WindowState = FormWindowState.Normal;
                dash.Activate();
            }
        }

        void Options()
        {
            using (var dlg = new Settings(e, hotkey))
            {
                if (dlg.ShowDialog() != DialogResult.OK)
                    return;
                bool change = dlg.Before != p.Root;
                Save();
                if (change)
                {
                    Restart = true;
                    Close();
                    return;
                }

                e.CloudDays.Clear();
                if (dash != null && !dash.IsDisposed)
                    dash.Close();
                Reload();
            }
        }

        void Reload()
        {
            lastCheck = lastTheme = -5000;
            rpcTime = -400000;
            inside = false;
            zoom = 0;
            forcePaint = true;
            cli = null;
            var old = menu;
            menu = new ContextMenuStrip
            {
                ShowImageMargin = false
            };
            void Item(string title, Action fn)
            {
                menu.Items.Add(title, null, (o, a) => fn());
            }

            Item(T("用量仪表盘", "Dashboard"), Details);
            Item(T("设置", "Settings"), Options);
            Item(T("立即刷新", "Refresh now"), () =>
            {
                rpcTime = -400000;
                lastScan = -3000;
                forcePaint = true;
            });
            Item(T("显示或隐藏", "Show / hide") + (hotkey ? "    Ctrl+Alt+N" : ""), Toggle);
            Item(T("重置位置", "Reset position"), () =>
            {
                p.Places.Clear();
                p.Monitor = "";
                p.Align = 1;
                hidden = false;
                Save();
                Reload();
            });
            menu.Items.Add(new ToolStripSeparator());
            Item(T("退出 NOUN", "Quit NOUN"), Close);
            tray.ContextMenuStrip = menu;
            old?.Dispose();
            frame.Interval = 30;
        }

        async void Scan()
        {
            if (e.BusyRead)
                return;
            e.BusyRead = true;
            try
            {
                var batch = await Task.Run(() => reader.Poll());
                if (closing)
                    return;
                bool loaded = e.Ready;
                long prev = e.Total;
                long reset = e.LastReset;
                foreach (var row in batch)
                    e.Accept(row, loaded);
                e.FileCount = reader.Files;
                e.Errors = reader.Errors;
                e.Ready = true;
                if (batch.Count > 0)
                {
                    if (loaded && e.Total > prev && Json.Now - e.LastToken <= 12)
                        lastMotion = watch.ElapsedMilliseconds;
                    if (e.LastReset > reset)
                        resetTime = watch.ElapsedMilliseconds;
                    e.Persist();
                    forcePaint = true;
                    if (!loaded && batch.Count > 500)
                    {
                        batch.Clear();
                        await Task.Run(() => GC.Collect(2, GCCollectionMode.Forced, true, true));
                    }
                }

                if (!loaded)
                    forcePaint = true;
            }
            catch
            {
                e.Errors++;
            }
            finally
            {
                e.BusyRead = false;
            }
        }

        async void RefreshQuota()
        {
            query = true;
            rpcTime = watch.ElapsedMilliseconds;
            try
            {
                if (p.DisableRpc)
                {
                    e.RpcStatus = T("仅日志", "Logs only");
                    return;
                }

                cli = cli ?? await Task.Run(() => Rpc.Find(p));
                if (cli == null)
                {
                    e.RpcStatus = T("未找到 codex.exe · 本地日志", "No codex.exe · local logs");
                    return;
                }

                string current = cli;
                string home = p.Root;
                var data = await Task.Run(() => Rpc.Query(current, home, p.AccountDays));
                if (current != cli || p.DisableRpc)
                    return;
                if (closing)
                    return;
                if (data != null)
                {
                    e.CloudDays = data.Days ?? new System.Collections.Generic.Dictionary<DateTime, long>();
                    long old = e.LastReset;
                    e.Accept(data, true);
                    if (old != e.LastReset)
                        resetTime = watch.ElapsedMilliseconds;
                    e.LastSync = Json.Now;
                    e.RpcStatus = T("官方接口已同步", "Account synced");
                    e.Persist();
                }
                else
                {
                    e.CloudDays.Clear();
                    e.RpcStatus = T("账户查询无数据 · 本地日志", "No account result · logs");
                }
            }
            catch
            {
                e.CloudDays.Clear();
                e.RpcStatus = T("查询失败 · 本地日志", "Account unavailable · logs");
            }
            finally
            {
                query = false;
                forcePaint = true;
            }
        }

        Rectangle Place(int w, int h)
        {
            var b = screen.Bounds;
            var a = screen.WorkingArea;
            int margin = (int)(10 * scale);
            int x = p.Align == 0 ? a.Left + margin : p.Align == 2 ? a.Right - w - margin : a.Left + (a.Width - w) / 2, y = b.Top;
            if (!(occupancy == 1 && !p.NoShrink) && !art.Mini)
            {
                switch (p.Style)
                {
                    case 1:
                    case 2:
                    case 5:
                        if (p.Places.TryGetValue(screen.DeviceName, out var xy) && xy.Length >= 2)
                        {
                            x = a.Left + xy[0] - w / 2;
                            y = a.Top + xy[1];
                        }
                        else
                            y = a.Top + margin * 5;
                        if (p.Style == 5)
                            y = a.Bottom - h - margin;
                        y = Math.Max(a.Top, Math.Min(a.Bottom - h, y));
                        break;
                    case 3:
                        y = a.Top;
                        break;
                    case 4:
                        y = b.Bottom - a.Bottom > 0 ? b.Bottom - h - (b.Bottom - a.Bottom - h) / 2 : a.Bottom - h;
                        y = Math.Min(y, b.Bottom - h);
                        break;
                }
            }

            return new Rectangle(Math.Max(b.Left, Math.Min(b.Right - w, x)), y, w, h);
        }

        void Tick()
        {
            if (closing || drag)
                return;
            long ms = watch.ElapsedMilliseconds, n = Json.Now;
            if (ms - lastScan >= (e.Active ? 900 : 2600))
            {
                lastScan = ms;
                Scan();
            }

            if (e.Ready && !query && ms - rpcTime >= (e.Active ? 60000 : 300000))
                RefreshQuota();
            if (ms - lastCheck >= 630 || screen == null)
            {
                screen = Screen.AllScreens.FirstOrDefault(a => a.DeviceName == p.Monitor) ?? Screen.PrimaryScreen;
                scale = Win.Scale(screen);
                lastCheck = ms;
                int occ = Win.Occupancy(screen, Handle);
                if (occ != occupancy)
                    forcePaint = true;
                occupancy = occ;
            }

            if (hidden || occupancy == 2 && !p.ShowFull)
            {
                if (Visible)
                    Hide();
                frame.Interval = 320;
                return;
            }

            if (!Visible)
            {
                Show();
                forcePaint = true;
            }

            bool hit = Bounds.Contains(Cursor.Position) && !menu.Visible;
            if (hit != inside)
            {
                inside = hit;
                entered = ms;
            }

            float goal = inside && ms - entered >= 165 && !hold ? 1 : 0;
            if (hold)
                goal = zoom;
            float stride = (float)Math.Min(40, ms - lastStep) / 210;
            lastStep = ms;
            bool grow = Math.Abs(zoom - goal) > .001;
            if (grow)
                zoom = p.NoGrow ? goal : zoom < goal ? Math.Min(1, zoom + stride) : Math.Max(0, zoom - stride);
            bool mini = (occupancy == 1 && !p.NoShrink || p.Style == 3) && zoom == 0;
            bool open = zoom > .64;
            float u = zoom * zoom * (3 - 2 * zoom);
            if (zoom > 0 && zoom < 1 && goal == 1)
                u += .094f * (float)Math.Sin(Math.PI * zoom) * zoom;
            int baseW = p.Style == 2 ? 58 : Math.Max(p.Layout == 3 ? 202 : 160, art.Desired());
            int baseH = p.Style == 2 ? 58 : p.Style == 5 ? Math.Max(p.Height, 36) : p.Height;
            if (occupancy == 1 && !p.NoShrink || p.Style == 3)
            {
                baseW = 210;
                baseH = 4;
            }

            art.Mini = mini;
            art.Hover = open;
            art.Width = Math.Min(screen.Bounds.Width / scale, baseW + (Math.Max(368, baseW) - baseW) * u);
            art.Height = baseH + (148 - baseH) * u;
            var pos = Place((int)Math.Round(art.Width * scale), (int)Math.Round(art.Height * scale));
            bool changed = Bounds != pos;
            if (ms - lastTheme >= 3000)
            {
                lastTheme = ms;
                bool night = p.Theme == 3 || p.Theme == 0 && Win.Dark(pos);
                if (art.Dark != night || forcePaint)
                {
                    art.Dark = night;
                    Win.Frost(Handle, night, p.Theme);
                    forcePaint = true;
                }
            }

            double? val = e.Money(n);
            double level = e.Data.Five.Valid(n) ? e.Data.Five.Left / 100 : -1;
            if (val != lastValue || target != level)
            {
                art.OldValue = lastValue;
                lastValue = val;
                rollTime = ms;
                initial = art.Level < 0 ? level : art.Level;
                target = level;
                forcePaint = true;
            }

            art.Roll = Clamp((ms - rollTime) / 440d);
            art.Pop = 1 - Clamp((ms - lastMotion) / 1350d);
            art.Glint = Clamp((ms - resetTime) / 1020d);
            float f = Clamp((ms - rollTime) / 770d);
            art.Level = initial + (target - initial) * f * f * (3 - 2 * f);
            bool animate = grow || f < 1 || art.Pop > 0 || art.Glint < 1;
            bool breathing = !p.NoBreath && e.Alert(n) > 1;
            frame.Interval = animate ? 22 : breathing ? 90 : inside ? 80 : 180;
            if (!animate && !forcePaint && !changed && ms - lastPaint < (breathing ? 85 : 940))
                return;
            if (changed)
                Bounds = pos;
            using (var image = art.Frame(scale))
                Presented = Win.Present(Handle, image, pos.Location);
            if (forcePaint || ms - lastPaint > 800)
            {
                tray.Text = "NOUN  ·  5H " + Percent(e.Data.Five, n) + "  /  7D " + Percent(e.Data.Week, n) + "\n" + art.Source();
                if (dash != null && !dash.IsDisposed)
                    dash.Invalidate();
            }

            lastPaint = ms;
            forcePaint = false;
        }
    }
}
