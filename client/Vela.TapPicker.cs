using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Windows.Forms;

namespace Vela
{
    // 选择使用哪一张 TAP 虚拟网卡（迅游 / 网易UU 等加速器也用 tap0901，会跟我们的抢）
    internal class TapPickerDialog : MiniForm
    {
        ListView _lv;
        List<TapInfo> _items = new List<TapInfo>();
        Label _hint;
        Btn _btnRefresh, _btnUse, _btnCancel;

        public string Chosen;

        public TapPickerDialog(string current) : base("选择虚拟网卡", 600, 420)
        {
            _hint = new Label
            {
                Text = "下面列出系统里所有 TAP 类虚拟网卡。标「推荐」的是 Vela 自己的网卡；迅游、网易 UU 等加速器的网卡不要选。",
                Font = T.F(8.6f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(18, 12, 564, 34)
            };
            Body.Controls.Add(_hint);

            _lv = new ListView
            {
                Bounds = new Rectangle(18, 52, 564, 276),
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                OwnerDraw = true,
                BorderStyle = BorderStyle.None,
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(8.8f)
            };
            _lv.Columns.Add("连接名", 170);
            _lv.Columns.Add("描述", 262);
            _lv.Columns.Add("状态", 128);
            _lv.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (var b = new SolidBrush(T.Card2)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var f = T.FB(8.4f))
                using (var b = new SolidBrush(T.Sub))
                    e.Graphics.DrawString(e.Header.Text, f, b, e.Bounds.X + 8, e.Bounds.Y + 6);
                using (var p = new Pen(T.Line))
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            };
            _lv.DrawItem += delegate(object s, DrawListViewItemEventArgs e)
            {
                e.DrawDefault = false;
                using (var b = new SolidBrush(e.Item.Selected ? T.SelBg : (e.ItemIndex % 2 == 0 ? T.Card : T.Card2)))
                    e.Graphics.FillRectangle(b, e.Bounds);
            };
            _lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e)
            {
                using (var b = new SolidBrush(e.Item.Selected ? T.SelFg
                    : (e.ColumnIndex == 2 && e.SubItem.Text == "已连接" ? T.Ok : T.Text)))
                using (var f = T.F(8.8f))
                    e.Graphics.DrawString(e.SubItem.Text, f, b, e.Bounds.X + 8, e.Bounds.Y + 5);
            };
            Body.Controls.Add(_lv);
            _lvScroll = new MiniListScroll(_lv, true) { Bounds = new Rectangle(18 + 564 - 12, 78, 12, 250) };
            Body.Controls.Add(_lvScroll);
            _lvScroll.BringToFront();

            _btnRefresh = new Btn { Text = "重新扫描", Kind = Btn.Style.Soft, Bounds = new Rectangle(18, 344, 84, 32), Font = T.F(8.8f) };
            _btnRefresh.Click += delegate { Reload(current); };
            _btnUse = new Btn { Text = "使用此网卡", Kind = Btn.Style.Primary, Bounds = new Rectangle(240, 344, 118, 32), Font = T.F(8.8f) };
            _btnUse.Click += delegate
            {
                if (_lv.SelectedIndices.Count == 0) return;
                Chosen = _items[_lv.SelectedIndices[0]].ConnName;
                DialogResult = DialogResult.OK;
                Close();
            };
            _btnCancel = new Btn { Text = "取消", Kind = Btn.Style.Ghost, Bounds = new Rectangle(368, 344, 76, 32), Font = T.F(8.8f) };
            _btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Body.Controls.Add(_btnRefresh);
            Body.Controls.Add(_btnUse);
            Body.Controls.Add(_btnCancel);
            AcceptButton = null;   // Btn 不是 IButtonControl，回车/ESC 由下面的按键处理
            CancelButton = null;

            Reload(current);
        }

        MiniListScroll _lvScroll;

        void Reload(string current)
        {
            _items = Tap.List();
            _lv.Items.Clear();
            int sel = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                var t = _items[i];
                bool best = i == 0 && t.Score >= 50;
                var it = new ListViewItem(new string[] {
                    (best ? "★ " : "") + t.ConnName,
                    t.Desc,
                    Tap.StatusOf(t)
                });
                _lv.Items.Add(it);
                if (!string.IsNullOrEmpty(current) && t.ConnName == current) sel = i;
            }
            if (sel < 0 && _items.Count > 0) sel = 0;
            if (sel >= 0) { _lv.Items[sel].Selected = true; _lv.Items[sel].Focused = true; }
            if (_items.Count == 0)
                _hint.Text = "没有找到任何 TAP 虚拟网卡。请先安装虚拟网卡驱动（客户端目录下 tools\\安装虚拟网卡.bat）。";
            if (_lvScroll != null) _lvScroll.RefreshFromList();
        }
    }
}
