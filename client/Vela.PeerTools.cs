using System;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>成员 → 右键「Ping 10 次」：独立小窗，逐条显示每次的结果与汇总。</summary>
    sealed class PingBox : Form
    {
        readonly ListBox _list;
        readonly Label _sum;
        readonly string _vip;

        public PingBox(string who, string vip, string head)
        {
            _vip = vip;
            Text = "Ping " + who + " (" + vip + ")";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(380, 320);
            BackColor = T.Card; ForeColor = T.Text;
            Font = T.F(9f);

            var headLbl = new Label
            {
                Text = head, Bounds = new Rectangle(14, 10, 352, 20),
                ForeColor = T.Sub, BackColor = Color.Transparent, AutoSize = false,
                Font = T.F(9f)
            };
            Controls.Add(headLbl);
            _list = new ListBox
            {
                Bounds = new Rectangle(14, 36, 352, 218),
                BackColor = T.Bg, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f), IntegralHeight = false
            };
            _sum = new Label
            {
                Bounds = new Rectangle(14, 260, 268, 20), Text = "正在 Ping…",
                ForeColor = T.Sub, BackColor = Color.Transparent, AutoSize = false
            };
            var btn = new Btn { Text = "关闭", Kind = Btn.Style.Ghost, Bounds = new Rectangle(290, 258, 76, 28), Font = T.F(8.8f) };
            btn.Click += delegate { Close(); };
            Controls.Add(_list); Controls.Add(_sum); Controls.Add(btn);
            CancelButton = null;
            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

            var th = new Thread(Run) { IsBackground = true };
            th.Start();
        }

        void Add(string line, Color c)
        {
            if (IsDisposed) return;
            BeginInvoke((Action)delegate
            {
                if (IsDisposed) return;
                _list.Items.Add(line);
                int i = _list.Items.Count - 1;
                if (i >= 0) { _list.Items[i] = line; }
                _list.TopIndex = _list.Items.Count - 1;
            });
        }

        void Run()
        {
            int ok = 0; long min = long.MaxValue, max = 0, sum = 0;
            for (int i = 1; i <= 10; i++)
            {
                long ms = -1;
                try
                {
                    using (var pg = new Ping())
                    {
                        var r = pg.Send(_vip, 1200);
                        if (r != null && r.Status == IPStatus.Success) ms = r.RoundtripTime;
                    }
                }
                catch (Exception) { }
                if (ms >= 0) { ok++; sum += ms; if (ms < min) min = ms; if (ms > max) max = ms; }
                Add((i < 10 ? "0" : "") + i + "   " + (ms >= 0 ? ms + " ms" : "超时"), ms >= 0 ? T.Ok : T.Bad);
            }
            string s;
            int lost = 10 - ok; double lossPct = lost * 10.0;
            if (ok == 0) s = "成功 0/10 · 丢包 100% · 对方可能开了防火墙（需放行 ICMP）";
            else s = "成功 " + ok + "/10 · 丢包 " + lossPct.ToString("0") + "% · 平均 " + (sum / ok) + " ms · 最小 " + min + " · 最大 " + max;
            if (!IsDisposed)
                BeginInvoke((Action)delegate { if (!IsDisposed) { _sum.Text = s; _sum.ForeColor = ok == 0 ? T.Bad : (ok == 10 ? T.Ok : T.Warn); } });
        }
    }

    /// <summary>设置自己的昵称（显示给组内其他人）。</summary>
    sealed class NickDialog : Form
    {
        readonly TextBox _tb;

        public string Value { get { return _tb.Text.Trim(); } }

        public NickDialog(string current) : this(current, "设置昵称", "群里其他人会看到这个名字（最长 24 字节，留空则显示 MAC）") { }

        public NickDialog(string current, string title, string hint)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(340, 170);
            BackColor = T.Card; ForeColor = T.Text;
            Font = T.F(9f);

            var lab = new Label
            {
                Text = hint,
                Bounds = new Rectangle(16, 14, 308, 36), ForeColor = T.Sub,
                BackColor = Color.Transparent, AutoSize = false
            };
            _tb = new TextBox
            {
                Bounds = new Rectangle(16, 56, 308, 26), Text = current ?? "",
                BackColor = T.Bg, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle,
                MaxLength = 24, Font = T.F(9.5f)
            };
            var ok = new Btn { Text = "保存", Kind = Btn.Style.Primary, Bounds = new Rectangle(166, 118, 76, 30), Font = T.F(8.8f) };
            var cancel = new Btn { Text = "取消", Kind = Btn.Style.Ghost, Bounds = new Rectangle(250, 118, 76, 30), Font = T.F(8.8f) };
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = null;
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); }
                else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            Controls.Add(lab); Controls.Add(_tb); Controls.Add(ok); Controls.Add(cancel);
            Shown += delegate { _tb.Focus(); _tb.SelectAll(); };
        }
    }
}
