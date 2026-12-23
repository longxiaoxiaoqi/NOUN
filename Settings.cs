using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

namespace Noun
{
    internal sealed class Settings : Form
    {
        Preferences p;
        public string Before;
        TabControl tabs = new TabControl();
        TabPage page;
        int y;
        List<Action> save = new List<Action>();
        string T(string a, string b) => p.T(a, b);
        public Settings(Engine e, bool hotkey)
        {
            p = e.P;
            Before = p.Root;
            Text = T("NOUN   设置", "NOUN   Settings");
            Icon = Draw.Icon();
            Font = new Font("Microsoft YaHei UI", 9);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ClientSize = new Size(548, 508);
            tabs.SetBounds(16, 15, 516, 430);
            Controls.Add(tabs);
            Tab(T("外观", "Display"));
            Combo(T("语言", "Language"), new[] { "简体中文", "English" }, p.English ? 1 : 0, i => p.English = i == 1);
            Combo(T("窗口形态", "Placement"), T("贴顶灵动岛|透明悬浮条|双环悬浮球|贴边隐藏|任务栏浮层|底部卡片", "Top notch|Floating strip|Dual rings|Edge reveal|Taskbar overlay|Bottom card").Split('|'), p.Style, i => p.Style = i);
            Combo(T("常驻高度", "Height"), new[] { "22 px", "24 px", "26 px", "30 px" }, Array.IndexOf(new[] { 22, 24, 26, 30 }, p.Height), i => p.Height = new[] { 22, 24, 26, 30 }[i]);
            Combo(T("玻璃", "Glass"), T("自适应|透明水晶|浅色磨砂|深色烟熏", "Adaptive|Clear|Frosted|Smoked").Split('|'), p.Theme, i => p.Theme = i);
            Combo(T("布局", "Layout"), T("纯数字|双圆环|双进度线|预警时优先显示余额", "Numbers|Mini rings|Dual rails|Priority on alert").Split('|'), p.Layout, i => p.Layout = i);
            var screens = Screen.AllScreens;
            Combo(T("显示器", "Monitor"), new[] { T("跟随主屏", "Primary") }.Concat(screens.Select(a => a.DeviceName + "   " + a.Bounds.Width + " × " + a.Bounds.Height)).ToArray(), Array.FindIndex(screens, s => s.DeviceName == p.Monitor) + 1, i => p.Monitor = i <= 0 ? "" : screens[i - 1].DeviceName);
            Combo(T("水平位置", "Alignment"), T("左|中|右", "Left|Center|Right").Split('|'), p.Align, i =>
            {
                if (p.Align != i)
                    p.Places.Remove(p.Monitor);
                p.Align = i;
            });
            Check(T("窗口最大化时缩为 4 px 细条", "Collapse when maximized"), !p.NoShrink, x => p.NoShrink = !x);
            Check(T("全屏游戏、视频及演示时隐藏", "Hide over fullscreen apps"), !p.ShowFull, x => p.ShowFull = !x);
            LabelAt(hotkey ? T("Ctrl+Alt+N 显示或隐藏。可拖动悬浮条与双环。", "Ctrl+Alt+N toggles visibility. Drag the strip or rings.") : T("快捷键冲突，请通过托盘切换。", "Hotkey unavailable. Use tray."), 25);
            Tab(T("显示项", "Fields"));
            LabelAt(T("勾选常驻内容，选中一行后可调整顺序。", "Check fields to show. Select a row to move it."), 32);
            var fields = new CheckedListBox
            {
                CheckOnClick = true,
                BorderStyle = BorderStyle.FixedSingle
            };
            fields.SetBounds(18, y, 345, 290);
            page.Controls.Add(fields);
            string[] keys = T("5 小时估算余额|5 小时重置倒计时|5 小时剩余额度|周剩余额度|周重置倒计时|今日 Token|当前或最近任务 Token|近 10 秒 Token 均速|最近使用模型|任务状态|5 小时额度预计用尽时间", "5h value|5h countdown|5h quota|Weekly quota|Weekly countdown|Today’s tokens|Current or last task|10s tokens/s|Latest model|Task status|Estimated depletion").Split('|');
            int[] selected = p.Keys();
            foreach (var i in selected.Concat(Enumerable.Range(0, keys.Length).Except(selected)))
                fields.Items.Add(keys[i], selected.Contains(i));
            void MoveRow(int d)
            {
                int i = fields.SelectedIndex, j = i + d;
                if (i < 0 || j < 0 || j >= keys.Length)
                    return;
                bool chk = fields.GetItemChecked(i);
                var val = fields.Items[i];
                fields.Items.RemoveAt(i);
                fields.Items.Insert(j, val);
                fields.SetItemChecked(j, chk);
                fields.SelectedIndex = j;
            }

            ButtonAt(page, T("上移", "Up"), 378, 60, 93, () => MoveRow(-1));
            ButtonAt(page, T("下移", "Down"), 378, 104, 93, () => MoveRow(1));
            save.Add(() => p.Fields = string.Join(",", fields.CheckedItems.Cast<string>().Select(s => Array.IndexOf(keys, s))));
            y += 300;
            LabelAt(T("双环模式收起时固定显示双额度。", "The ring view always shows both quotas."), 44);
            Tab(T("动效", "Motion"));
            Combo(T("强度", "Intensity"), T("柔和|标准|强烈", "Soft|Normal|Strong").Split('|'), p.Power, i => p.Power = i);
            Check(T("液面回摆", "Liquid rebound"), !p.NoWater, v => p.NoWater = !v);
            Check(T("消耗时散开水滴", "Droplets on consumption"), !p.NoParticles, v => p.NoParticles = !v);
            Check(T("微光脉动", "Soft pulse"), !p.NoPulse, v => p.NoPulse = !v);
            Check(T("数字滚动", "Rolling balance"), !p.NoRoll, v => p.NoRoll = !v);
            Check(T("悬停时平滑展开", "Animate hover"), !p.NoGrow, v => p.NoGrow = !v);
            Check(T("重置微光与指针高光", "Reset and pointer highlights"), !p.NoGlint, v => p.NoGlint = !v);
            Check(T("心电波形", "Pulse spike"), p.ECG, v => p.ECG = v);
            Check(T("边缘流光", "Rim light"), p.Beam, v => p.Beam = v);
            Check(T("临近重置时金额变色", "Color alerts"), !p.NoWarn, v => p.NoWarn = !v);
            Check(T("橙红色预警时轻微呼吸", "Breathe on urgent alerts"), !p.NoBreath, v => p.NoBreath = !v);
            Tab(T("估值", "Value"));
            Combo(T("估算方式", "Value mode"), T("API 等值 × 历史中位数|订阅月费分摊|自定义满额|最近一次 API 样本", "API / historical median|Monthly subscription|Custom value|Latest API sample").Split('|'), p.Pricing, i => p.Pricing = i);
            Number(T("美元兑人民币", "CNY per USD"), p.Fx, x => p.Fx = x);
            Number(T("自定义满额 ¥", "Custom 5h ¥"), p.Custom, x => p.Custom = x);
            Number(T("每月订阅费 ¥", "Monthly fee ¥"), p.Month, x => p.Month = x);
            Check(T("两次额度更新之间按 Token 预扣（API 模式）", "Estimate interim use in API modes"), !p.NoPredict, v => p.NoPredict = !v);
            Check(T("任务结束后显示本次 API 等值", "Show API estimate on completion"), !p.NoToast, v => p.NoToast = !v);
            Check(T("确认重置后记录上轮未用估值", "Record unused value at confirmed rollover"), !p.NoLoss, v => p.NoLoss = !v);
            Check(T("仪表盘显示累计未用估值", "Show cumulative unused value"), !p.HideCost, v => p.HideCost = !v);
            LabelAt(T("金额仅为估值。已取得 " + e.Data.Samples.Count + " 组校准样本。汇率与月费为可修改示例。未知模型不计价，云端或其他设备的活动可能影响准确度。", "Estimates only. " + e.Data.Samples.Count + " samples. Adjust example rates. Missing prices and remote usage can affect estimates."), 85);
            Tab(T("数据源", "Sources"));
            Check(T("通过官方 Codex App Server 更新账户额度", "Use Codex App Server for quota"), !p.DisableRpc, v => p.DisableRpc = !v);
            Check(T("周、月及热图优先使用账户日汇总（如可用）", "Prefer account daily totals for week, month and heatmap"), p.AccountDays, v => p.AccountDays = v);
            LabelAt(T("Codex 可执行文件（留空自动查找）", "Codex executable (blank for auto-detect)"), 28);
            var exe = new TextBox
            {
                Text = p.Exe
            };
            exe.SetBounds(18, y, 345, 28);
            page.Controls.Add(exe);
            ButtonAt(page, T("浏览", "Browse"), 370, y - 4, 100, () =>
            {
                using (var d = new OpenFileDialog
                {
                    Filter = "Codex|codex.exe"
                })
                    if (d.ShowDialog() == DialogResult.OK)
                        exe.Text = d.FileName;
            });
            y += 40;
            LabelAt(T("Codex 数据目录（包含 sessions，留空用默认目录）", "Codex home (contains sessions, blank for default)"), 30);
            var home = new TextBox
            {
                Text = p.Home
            };
            home.SetBounds(18, y, 345, 28);
            page.Controls.Add(home);
            ButtonAt(page, T("浏览", "Browse"), 370, y - 4, 100, () =>
            {
                using (var d = new FolderBrowserDialog())
                    if (d.ShowDialog() == DialogResult.OK)
                        home.Text = d.SelectedPath;
            });
            y += 39;
            LabelAt(T("当前状态   ", "Status   ") + e.RpcStatus + "\r\n" + T("会话文件   ", "Files   ") + e.FileCount + T("    解析或读取错误   ", "    Skipped   ") + e.Errors + T("    未定价记录   ", "    Unpriced   ") + e.UnknownCount + "\r\n" + T("5 小时更新   ", "5h observed   ") + Stamp(e.Data.Five) + "\r\n" + T("周更新   ", "Week observed   ") + Stamp(e.Data.Week) + "\r\n" + e.Stored, 115);
            LabelAt(T("星号表示额度超过 5 分钟未更新。修改数据目录会重新加载。只选择你信任的官方 codex.exe。", "* Quota age over 5 min. Changing home reloads NOUN. Choose only a trusted official codex.exe."), 57);
            ButtonAt(this, T("取消", "Cancel"), 300, 457, 100, Close);
            var ok = ButtonAt(this, T("保存", "Save"), 410, 457, 120, () =>
            {
                if (fields.CheckedItems.Count == 0)
                {
                    MessageBox.Show(T("至少选择一个常驻项", "Choose a field"));
                    return;
                }

                if (exe.Text != "" && (!Path.IsPathRooted(exe.Text) || !File.Exists(exe.Text) || !Path.GetFileName(exe.Text).Equals("codex.exe", StringComparison.OrdinalIgnoreCase)))
                {
                    MessageBox.Show(T("请选择有效的 codex.exe", "Select a valid codex.exe"));
                    return;
                }

                if (home.Text != "" && (!Path.IsPathRooted(home.Text) || !Directory.Exists(home.Text)))
                {
                    MessageBox.Show(T("数据目录不存在", "Missing directory"));
                    return;
                }

                foreach (var set in save)
                    set();
                p.Exe = exe.Text;
                p.Home = home.Text;
                DialogResult = DialogResult.OK;
                Close();
            });
            ok.BackColor = Draw.C(0x173750);
            ok.ForeColor = Color.White;
            ok.FlatStyle = FlatStyle.Flat;
            AcceptButton = ok;
        }

        string Stamp(Window w) => w.Seen > 0 ? Json.Local(w.Seen).ToString("yyyy-MM-dd HH:mm:ss") + (w.Official ? " · RPC" : " · JSONL") : "—";
        Button ButtonAt(Control parent, string value, int x, int yy, int width, Action fn)
        {
            var b = new Button
            {
                Text = value
            };
            b.SetBounds(x, yy, width, 33);
            b.Click += (o, a) => fn();
            parent.Controls.Add(b);
            return b;
        }

        void Tab(string name)
        {
            page = new TabPage(name)
            {
                BackColor = Color.White,
                AutoScroll = true
            };
            tabs.TabPages.Add(page);
            y = 15;
        }

        void LabelAt(string s, int h)
        {
            var b = new Label
            {
                Text = s,
                ForeColor = Draw.C(0x40566c)
            };
            b.SetBounds(18, y, 451, h);
            page.Controls.Add(b);
            y += h;
        }

        void Pair(string s, Control c)
        {
            var label = new Label
            {
                Text = s
            };
            label.SetBounds(19, y + 3, 152, 28);
            page.Controls.Add(label);
            c.SetBounds(171, y, 294, 26);
            page.Controls.Add(c);
            y += 36;
        }

        void Combo(string s, string[] vals, int at, Action<int> put)
        {
            var b = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            b.Items.AddRange(vals);
            b.SelectedIndex = Math.Min(vals.Length - 1, Math.Max(0, at));
            Pair(s, b);
            save.Add(() => put(b.SelectedIndex));
        }

        void Check(string s, bool v, Action<bool> put)
        {
            var b = new CheckBox
            {
                Text = s,
                Checked = v
            };
            b.SetBounds(19, y, 446, 26);
            page.Controls.Add(b);
            save.Add(() => put(b.Checked));
            y += 30;
        }

        void Number(string s, double val, Action<double> put)
        {
            var b = new NumericUpDown
            {
                Minimum = .01m,
                Maximum = 100000,
                DecimalPlaces = 2,
                Increment = .1m,
                Value = (decimal)Math.Max(.01, Math.Min(100000, val))
            };
            Pair(s, b);
            save.Add(() => put((double)b.Value));
        }
    }
}
