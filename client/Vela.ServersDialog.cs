using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>服务器地址簿：列出已保存的服务器、测速、增删并选用。</summary>
    internal class ServersDialog : MiniForm
    {
        public string Chosen = "";

        ListView _lv;
        TextBox _tbName, _tbAddr;
        Btn _btnProbe, _btnDel, _btnUse;
        Label _lblEmpty;
        string _group;

        public ServersDialog(string current, string group) : base("服务器列表", 620, 472)
        {
            _group = group;

            _lv = new ListView
            {
                Bounds = new Rectangle(18, 52, 584, 244),
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.None,
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(9f)
            };
            _lv.Columns.Add("备注", 150);
            _lv.Columns.Add("服务器", 246);
            _lv.Columns.Add("延迟", 90);
            _lv.Columns.Add("", 90);
            _lv.DrawColumnHeader += delegate (object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (var b = new SolidBrush(T.Card2)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var b = new SolidBrush(T.Sub)) e.Graphics.DrawString(e.Header.Text, T.F(8.6f), b, e.Bounds.X + 8, e.Bounds.Y + 6);
                using (var p = new Pen(T.Line)) e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            };
            _lv.DrawItem += delegate (object s, DrawListViewItemEventArgs e) { e.DrawDefault = false; };
            _lv.DrawSubItem += delegate (object s, DrawListViewSubItemEventArgs e)
            {
                var g = e.Graphics;
                using (var b = new SolidBrush(e.Item.Selected ? T.Soft : T.Card)) g.FillRectangle(b, e.Bounds);
                var entry = e.Item.Tag as ServerEntry;
                string text = e.SubItem.Text;
                Color color = T.Text;
                if (e.ColumnIndex == 2 && entry != null)
                    color = entry.Rtt < 0 ? T.Dim : (entry.Rtt < 80 ? T.Ok : (entry.Rtt < 200 ? T.Warn : T.Bad));
                using (var b = new SolidBrush(color))
                    g.DrawString(text, T.F(8.9f), b, e.Bounds.X + 8, e.Bounds.Y + 5);
            };
            Body.Controls.Add(_lv);
            _lvScroll = new MiniListScroll(_lv, true) { Bounds = new Rectangle(18 + 584 - 12, 78, 12, 218) };
            Body.Controls.Add(_lvScroll);
            _lvScroll.BringToFront();

            _lblEmpty = new Label
            {
                Text = "还没有保存的服务器。\r\n在下面输入地址后点「保存」，之后可以直接选用并测速。",
                Font = T.F(8.8f),
                ForeColor = T.Dim,
                BackColor = T.Bg,
                AutoSize = false,
                Bounds = new Rectangle(26, 62, 560, 48)
            };
            Body.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();

            _tbName = NewInput(18, 366, 150, _nameHint);
            _tbAddr = NewInput(176, 366, 242, _addrHint);

            _btnProbe = new Btn { Text = "测速", Kind = Btn.Style.Soft, Bounds = new Rectangle(18, 312, 72, 32), Font = T.F(8.8f) };
            _btnProbe.Click += delegate { ProbeAll(); };
            _btnDel = new Btn { Text = "删除", Kind = Btn.Style.Ghost, Bounds = new Rectangle(98, 312, 72, 32), Font = T.F(8.8f) };
            _btnDel.Click += delegate { RemoveSelected(); };
            _btnUse = new Btn { Text = "使用此服务器", Kind = Btn.Style.Primary, Bounds = new Rectangle(258, 312, 132, 32), Font = T.F(8.8f) };
            _btnUse.Click += delegate { UseSelected(); };
            var btnAdd2 = new Btn { Text = "保存", Kind = Btn.Style.Primary, Bounds = new Rectangle(436, 366, 96, 32), Font = T.F(8.6f) };
            btnAdd2.Click += delegate { AddCurrent(); };
            var btnClose = new Btn { Text = "关闭", Kind = Btn.Style.Ghost, Bounds = new Rectangle(540, 366, 64, 32), Font = T.F(8.6f) };
            btnClose.Click += delegate { DialogResult = DialogResult.Cancel; };

            Body.Controls.Add(_btnProbe);
            Body.Controls.Add(_btnDel);
            Body.Controls.Add(_btnUse);
            Body.Controls.Add(btnAdd2);
            Body.Controls.Add(btnClose);

            _lv.DoubleClick += delegate { UseSelected(); };
            _lv.SelectedIndexChanged += delegate { FillInputs(); };

            if (current.Length > 0) { _tbAddr.Text = current; _tbAddr.ForeColor = T.Text; }

            Reload();
        }

        MiniListScroll _lvScroll;
        string _nameHint = "备注（可留空）";
        string _addrHint = "服务器地址，如 1.2.3.4:9528";

        TextBox NewInput(int x, int y, int w, string hint)
        {
            var box = new Card
            {
                Bounds = new Rectangle(x, y, w, 34),
                Radius = 10,
                Back = Surface,
                FillColor = T.Card2,
                BorderColor = T.Mix(T.Line, T.Text, 0.28f)
            };
            var tb = new TextBox
            {
                Bounds = new Rectangle(12, 9, w - 24, 20),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card2,
                ForeColor = T.Dim,
                Font = T.F(9f),
                Text = hint,
                Tag = hint
            };
            box.Controls.Add(tb);
            box.Click += delegate { tb.Focus(); };
            tb.GotFocus += delegate
            {
                if ((string)tb.Tag == tb.Text) { tb.Text = ""; tb.ForeColor = T.Text; }
            };
            tb.LostFocus += delegate
            {
                if (tb.Text.Trim().Length == 0)
                {
                    tb.Text = (string)tb.Tag;
                    tb.ForeColor = T.Dim;
                }
            };
            Body.Controls.Add(box);
            return tb;
        }

        string Value(TextBox tb)
        {
            if (tb == null) return "";
            return tb.Text == (string)tb.Tag ? "" : tb.Text.Trim();
        }

        void Reload()
        {
            _lv.BeginUpdate();
            _lv.Items.Clear();
            foreach (var e in ServerBook.Items)
            {
                var it = new ListViewItem(e.Name);
                it.SubItems.Add(e.Address);
                it.SubItems.Add(e.Latency);
                it.SubItems.Add("");
                it.Tag = e;
                _lv.Items.Add(it);
            }
            _lv.EndUpdate();
            bool empty = _lv.Items.Count == 0;
            if (_lblEmpty != null) _lblEmpty.Visible = empty;
            _lv.Visible = !empty;
            if (_lvScroll != null) _lvScroll.RefreshFromList();
        }

        void FillInputs()
        {
            var e = Selected;
            if (e == null) return;
            _tbName.Text = e.Name.Length > 0 ? e.Name : _nameHint;
            _tbName.ForeColor = e.Name.Length > 0 ? T.Text : T.Dim;
            _tbAddr.Text = e.Address;
            _tbAddr.ForeColor = T.Text;
        }

        ServerEntry Selected
        {
            get { return _lv.SelectedItems.Count > 0 ? _lv.SelectedItems[0].Tag as ServerEntry : null; }
        }

        void AddCurrent()
        {
            string addr = Value(_tbAddr);
            if (addr.Length == 0) return;
            string name = Value(_tbName);
            var e = ServerBook.Remember(addr);
            if (e != null)
            {
                if (name.Length > 0) { e.Name = name; ServerBook.Save(); }
            }
            _tbName.Text = _nameHint;
            _tbName.ForeColor = T.Dim;
            Reload();
        }

        void RemoveSelected()
        {
            var e = Selected;
            if (e == null) return;
            ServerBook.Remove(e);
            Reload();
        }

        void UseSelected()
        {
            var e = Selected;
            if (e == null) return;
            Chosen = e.Address;
            DialogResult = DialogResult.OK;
        }

        void ProbeAll()
        {
            if (_lv.Items.Count == 0) return;
            _btnProbe.Busy = true;
            _btnProbe.BusyText = "测速";
            var list = new List<ServerEntry>();
            foreach (ListViewItem it in _lv.Items) list.Add(it.Tag as ServerEntry);
            string group = _group;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (var e in list)
                {
                    if (e == null) continue;
                    e.Rtt = Latency.Probe(e.Host, e.Port, group);
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        _btnProbe.Busy = false;
                        Reload();
                        for (int i = 0; i < _lv.Items.Count; i++)
                        {
                            var e = _lv.Items[i].Tag as ServerEntry;
                            if (e == null) continue;
                            _lv.Items[i].SubItems[2].Text = e.Latency;
                        }
                    });
                }
                catch (Exception) { }
            });
        }
    }
}
