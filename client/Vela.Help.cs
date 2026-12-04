using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Vela
{
    // ============================================================ 文档块接口
    internal interface IHelpBlock
    {
        void SetWidth(int w);
        string SearchText { get; }
    }

    // ============================================================ 自动换行文本
    internal sealed class WText : Label, IHelpBlock
    {
        readonly Font _font;
        readonly int _gap;

        public WText(string text, Font font, Color fg, int gap)
        {
            _font = font; _gap = gap;
            Text = text;
            Font = font;
            ForeColor = fg;
            BackColor = Color.Transparent;
            AutoSize = false;
            UseMnemonic = false;
        }

        public string SearchText { get { return Text; } }

        public void SetWidth(int w)
        {
            if (w < 60) w = 60;
            Width = w;
            int h = TextRenderer.MeasureText(Text, _font, new Size(w, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            Height = h + _gap;
        }
    }

    // ============================================================ 表格
    internal sealed class WTable : Control, IHelpBlock
    {
        readonly string[] _head;
        readonly string[][] _rows;
        readonly int[] _weights;
        readonly Font _f;
        const int RowH = 26;

        public WTable(string[] head, string[][] rows, int[] weights, Font f)
        {
            _head = head; _rows = rows; _weights = weights; _f = f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = T.Card;
            Height = RowH * (_rows.Length + 1) + 2;
        }

        public string SearchText
        {
            get
            {
                string s = string.Join(" ", _head);
                for (int i = 0; i < _rows.Length; i++) s += " " + string.Join(" ", _rows[i]);
                return s;
            }
        }

        public void SetWidth(int w)
        {
            if (w < 120) w = 120;
            Width = w;
            Height = RowH * (_rows.Length + 1) + 2;
        }

        int ColW(int i, int total)
        {
            int sum = 0;
            for (int k = 0; k < _weights.Length; k++) sum += _weights[k];
            if (sum <= 0) sum = _weights.Length;
            return (int)((long)(total - _weights.Length * 8) * _weights[i] / sum);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(T.Card);
            using (var pen = new Pen(T.Line)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            using (var bg = new SolidBrush(T.Card2)) g.FillRectangle(bg, 1, 1, Width - 2, RowH);

            int x = 0;
            for (int c = 0; c < _head.Length; c++)
            {
                int cw = ColW(c, Width);
                var r = new Rectangle(x + 8, 1, cw - 12, RowH);
                TextRenderer.DrawText(g, _head[c], _f, r, T.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                x += cw;
                if (c < _head.Length - 1)
                    using (var pen = new Pen(T.Line)) g.DrawLine(pen, x, 1, x, Height - 2);
            }

            for (int r2 = 0; r2 < _rows.Length; r2++)
            {
                int y = RowH + 1 + r2 * RowH;
                if (r2 % 2 == 1)
                    using (var bg = new SolidBrush(T.Mix(T.Card, T.Card2, 0.35f)))
                        g.FillRectangle(bg, 1, y, Width - 2, RowH);

                x = 0;
                for (int c = 0; c < _head.Length && c < _rows[r2].Length; c++)
                {
                    int cw = ColW(c, Width);
                    var r = new Rectangle(x + 8, y, cw - 12, RowH);
                    TextRenderer.DrawText(g, _rows[r2][c], _f, r, c == 0 ? T.Text : T.Sub,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    x += cw;
                }

                if (r2 < _rows.Length - 1)
                    using (var pen = new Pen(T.Mix(T.Line, T.Card, 0.45f))) g.DrawLine(pen, 1, y + RowH, Width - 2, y + RowH);
            }
        }
    }

    // ============================================================ 提示条
    internal sealed class WNote : Control, IHelpBlock
    {
        readonly string _text;
        readonly bool _warn;
        readonly Font _f;

        public WNote(string text, bool warn, Font f)
        {
            _text = text; _warn = warn; _f = f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = T.Card;
        }

        public string SearchText { get { return _text; } }

        public void SetWidth(int w)
        {
            if (w < 80) w = 80;
            Width = w;
            int h = TextRenderer.MeasureText(_text, _f, new Size(w - 34, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            Height = h + 20;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(T.Card);
            Color tint = _warn ? T.Warn : T.Accent;
            using (var b = new SolidBrush(T.Mix(T.Card, tint, T.Light ? 0.12f : 0.10f)))
            using (var path = T.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
                g.FillPath(b, path);
            using (var b = new SolidBrush(tint)) g.FillRectangle(b, 0, 4, 3, Height - 8);
            TextRenderer.DrawText(g, _text, _f, new Rectangle(14, 10, Width - 26, Height - 20),
                _warn ? T.Warn : T.Text,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    // ============================================================ 可折叠问答
    internal sealed class WFaq : Control, IHelpBlock
    {
        readonly string _q;
        readonly string _a;
        readonly Font _fq;
        readonly Font _fa;
        readonly int _closedH = 42;
        bool _open;

        public WFaq(string q, string a, Font fq, Font fa)
        {
            _q = q; _a = a; _fq = fq; _fa = fa;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = T.Card;
            Height = _closedH;
            Cursor = Cursors.Hand;
        }

        public string SearchText { get { return _q + " " + _a; } }

        public void SetWidth(int w)
        {
            if (w < 120) w = 120;
            Width = w;
            Height = _open ? AnswerHeight() + _closedH : _closedH;
        }

        int AnswerHeight()
        {
            int h = TextRenderer.MeasureText(_a, _fa, new Size(Width - 44, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            return h + 26;
        }

        protected override void OnClick(EventArgs e)
        {
            _open = !_open;
            Height = _open ? AnswerHeight() + _closedH : _closedH;
            Invalidate();
            if (Parent != null) Parent.PerformLayout();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(T.Card);
            using (var pen = new Pen(_open ? T.Accent : T.Line))
            using (var path = T.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
                g.DrawPath(pen, path);

            TextRenderer.DrawText(g, (_open ? "\u25BE  " : "\u25B8  ") + _q, _fq, new Rectangle(14, 12, Width - 30, 22),
                T.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_open)
            {
                using (var pen = new Pen(T.Line)) g.DrawLine(pen, 14, _closedH, Width - 15, _closedH);
                TextRenderer.DrawText(g, _a, _fa, new Rectangle(18, _closedH + 12, Width - 36, Height - _closedH - 22),
                    T.Sub, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ============================================================ 目录项
    internal sealed class WToc : Control
    {
        readonly string _text;
        public bool Active = false;
        public Action OnPick;

        public WToc(string text)
        {
            _text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = T.Card;
            Height = 30;
            Cursor = Cursors.Hand;
        }

        protected override void OnClick(EventArgs e)
        {
            if (OnPick != null) OnPick();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(T.Card);
            if (Active)
            {
                using (var b = new SolidBrush(T.SelBg))
                using (var path = T.Round(new Rectangle(4, 2, Width - 9, Height - 5), 7))
                    g.FillPath(b, path);
            }
            TextRenderer.DrawText(g, _text, T.F(9.0f), new Rectangle(14, 0, Width - 20, Height),
                Active ? T.SelFg : T.Sub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // ============================================================ 帮助页
    internal sealed class HelpView
    {
        public readonly Card TocCard;
        public readonly Card BodyCard;
        public readonly FlowLayoutPanel Flow;
        public readonly TextBox Search;

        readonly List<Control> _blocks = new List<Control>();
        readonly List<WToc> _toc = new List<WToc>();
        readonly List<Control> _targets = new List<Control>();
        readonly Label _tip;
        readonly Card _searchCard;

        public HelpView(int w, int h)
        {
            Font fH = T.FB(11.4f);
            Font fP = T.F(9.0f);
            Font fQ = T.FB(9.4f);
            Font fS = T.F(8.4f);

            TocCard = new Card { Bounds = new Rectangle(10, 64, 186, Math.Max(240, h - 72)), Title = "目录", Hint = "点击跳到对应章节" };
            BodyCard = new Card { Bounds = new Rectangle(206, 64, Math.Max(320, w - 216), Math.Max(240, h - 72)), Title = "使用帮助", Hint = "离线文档，可按关键字搜索" };

            Search = new TextBox
            {
                Text = "搜索问题关键词…",
                Bounds = new Rectangle(12, 6, 208, 20),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card2,
                ForeColor = T.Dim,
                Font = T.F(9.2f)
            };
            Search.GotFocus += delegate
            {
                if (Search.Text == "搜索问题关键词…") { Search.Text = ""; Search.ForeColor = T.Text; }
            };
            Search.LostFocus += delegate
            {
                if (Search.Text.Length == 0) { Search.Text = "搜索问题关键词…"; Search.ForeColor = T.Dim; }
            };

            _searchCard = new Card { Bounds = new Rectangle(260, 12, 240, 32), Radius = 10, Back = T.Card, FillColor = T.Card2, BorderColor = T.Line };
            _searchCard.Controls.Add(Search);
            Search.TextChanged += delegate
            {
                string q = Search.Text == "搜索问题关键词…" ? "" : Search.Text.Trim();
                Apply(q);
            };

            _tip = new Label
            {
                Text = "",
                Font = T.F(8.6f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(512, 22, 200, 20)
            };

            Flow = new FlowLayoutPanel
            {
                Bounds = new Rectangle(16, 58, BodyCard.Width - 32, BodyCard.Height - 70),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = T.Card,
                Padding = new Padding(0, 0, 6, 0)
            };

            Flow.ClientSizeChanged += delegate
            {
                Reflow();
                MiniScrollHost.HideNativeBars(Flow);
                if (_flowRail != null) _flowRail.RefreshFromHost();
            };
            Flow.HandleCreated += delegate
            {
                MiniScrollHost.HideNativeBars(Flow);
                if (_flowRail != null) _flowRail.RefreshFromHost();
            };
            BodyCard.Controls.Add(_searchCard);
            BodyCard.Controls.Add(_tip);
            BodyCard.Controls.Add(Flow);
            _flowRail = new MiniScrollHost(Flow, true);
            BodyCard.Controls.Add(_flowRail);
            _flowRail.BringToFront();
            BodyCard.Controls.Add(TocCard);

            Build(fH, fP, fQ, fS);
        }

        void Section(string id, string title, Font fH)
        {
            var lb = new WText(title, fH, T.Text, 10);
            lb.Margin = new Padding(0, 16, 0, 2);
            _blocks.Add(lb);
            Flow.Controls.Add(lb);

            var toc = new WToc(title);
            Control t = lb;
            toc.OnPick = delegate { Flow.ScrollControlIntoView(t); };
            _toc.Add(toc);
            _targets.Add(lb);
        }

        void P(string text, Font fP)
        {
            var lb = new WText(text, fP, T.Sub, 8);
            lb.Margin = new Padding(0, 0, 0, 2);
            _blocks.Add(lb);
            Flow.Controls.Add(lb);
        }

        void Note(string text, bool warn, Font fP)
        {
            var n = new WNote(text, warn, fP);
            n.Margin = new Padding(0, 4, 0, 8);
            _blocks.Add(n);
            Flow.Controls.Add(n);
        }

        void Table(string[] head, string[][] rows, int[] weights, Font fS)
        {
            var t = new WTable(head, rows, weights, fS);
            t.Margin = new Padding(0, 4, 0, 10);
            _blocks.Add(t);
            Flow.Controls.Add(t);
        }

        void Faq(string q, string a, Font fQ, Font fP)
        {
            var f = new WFaq(q, a, fQ, fP);
            f.Margin = new Padding(0, 0, 0, 8);
            _blocks.Add(f);
            Flow.Controls.Add(f);
        }

        void Build(Font fH, Font fP, Font fQ, Font fS)
        {
            // ---------------------------------------------------- 快速上手
            Section("start", "三分钟上手", fH);
            P("Vela 由两部分组成：一台服务端（放在你的云服务器上）和若干个客户端（每人一个）。"
              + "服务端只负责牵线与中转，数据本身是加密的，它解不开。", fP);
            P("1  在服务器上装一次服务端（Linux 一条命令，Windows 一个脚本），记下公网 IP 与端口。", fP);
            P("2  双击客户端，确认首页「虚拟网卡」显示「已就绪」；没有就点一次安装。", fP);
            P("3  在「连接」页填服务器地址、组名、密码、自己的虚拟 IP（如 192.168.12.2），点「连接」。", fP);
            P("4  「连接过程」逐条变绿、状态显示「已连接」，就成功了；之后像在同一个局域网里一样互相访问。", fP);
            Note("组内每台机器的虚拟 IP 必须不同，建议 .2 / .3 / .4 依次排；组名和密码必须完全一致（区分大小写）。", false, fP);

            // ---------------------------------------------------- 连接不上
            Section("connect", "连接不上怎么查", fH);
            P("先看「连接过程」里哪一步变红，再对照下表。也可以点连接页的「自检」，它会把下面这些环节从头跑一遍并列出来。", fP);
            Table(new[] { "现象", "原因", "处理" },
                new[]
                {
                    new[] { "第一步就失败", "地址或端口写错", "形如 1.2.3.4:9528；端口默认 9528" },
                    new[] { "一直「正在连接」", "UDP 被防火墙挡住", "云控制台安全组放行 UDP 9528 入方向" },
                    new[] { "提示密码错误", "组名或密码不一致", "与服务端 groups.conf 完全一致" },
                    new[] { "提示组不存在", "服务端没配这个组", "在服务端配置里加 组名=密码 后重启" },
                    new[] { "回声超时", "服务端在但没转发", "看服务端日志是否有 join 记录" },
                    new[] { "IP 冲突", "两人填了同一个虚拟 IP", "改成不同的最后一位" },
                    new[] { "网卡未就绪", "TAP 网卡没装或被禁用", "首页点安装 / 设备管理器启用" }
                },
                new[] { 3, 3, 5 }, fS);
            Note("如果服务端是自己开的，先在服务器上执行 --check，确认端口在监听、防火墙已放行，再查客户端。", false, fP);

            // ---------------------------------------------------- 速度与丢包
            Section("speed", "速度慢、延迟高、丢包", fH);
            P("Vela 优先让两台机器点对点直连，只有双方都在运营商 NAT 后面时才走服务器中转。两种模式的速度上限完全不同：", fP);
            Table(new[] { "模式", "速度上限", "延迟" },
                new[]
                {
                    new[] { "直连", "min(上行, 对方下行)", "两机之间的网络延迟" },
                    new[] { "中转", "服务器的出网带宽", "你+对方 到服务器的延迟和" }
                },
                new[] { 2, 5, 6 }, fS);
            P("云主机常见的出网带宽是 1–5 Mbps，换算下来约 128–640 KB/s，这是中转时最容易被忽略的瓶颈；"
              + "家宽的上行通常是 30–100 Mbps，所以直连往往快得多。", fP);
            P("「组内成员」列表里能看到每个人是「直连」还是「中转」，以及延迟与丢包。若某人一直显示中转，"
              + "多半是双方之一处于运营商的对称 NAT 或 CGNAT 后面，这种情况无法强行直连。", fP);
            Note("如果是固定时段（例如每晚 20–23 点）丢包，且同一时段访问其他公网服务也慢，那就是运营商链路的拥塞，"
               + "换服务器位置或换运营商比调软件更有效。", true, fP);

            // ---------------------------------------------------- 文件传输
            Section("transfer", "文件传输", fH);
            P("连上之后切到「传输」页：选收件人，把文件或文件夹拖进虚线框即可。支持多文件排队、整个文件夹自动打包、断点续传与限速。", fP);
            Table(new[] { "功能", "说明" },
                new[]
                {
                    new[] { "多文件", "一次拖入多个文件，按顺序逐个发送" },
                    new[] { "文件夹", "点「选择文件夹」，自动打包成 zip 后发送" },
                    new[] { "断点续传", "中断后重新发送同一个文件，从已传位置继续" },
                    new[] { "限速", "不限 / 2 / 5 / 10 MB/s，避免抢占游戏带宽" },
                    new[] { "校验", "每个文件带 SHA-256，坏包会被丢弃并提示重发" }
                },
                new[] { 3, 8 }, fS);
            Note("传输走同一条加密通道，但速度同样受上面的三方限制：你的上行、对方下行、以及中转时的服务器带宽。", false, fP);

            // ---------------------------------------------------- 服务器
            Section("server", "服务器：地址簿与部署", fH);
            P("「连接」页服务器地址右侧的下拉按钮会打开服务器列表，可以保存多台服务器、一键测速、直接选用。"
              + "连接成功后当前服务器会自动记入列表。", fP);
            P("Linux 部署：把 server 目录上传后执行 deploy.sh，按提示填入组名与密码，脚本会装好系统服务并放行防火墙。"
              + "Windows 部署：以管理员运行 install-windows.ps1，同样注册为开机自启服务。", fP);
            P("部署完成后在服务器上执行 --check 自检，四个检查点全部通过即表示服务端就绪：进程在跑、端口在听、配置已读到、自检通过。", fP);

            // ---------------------------------------------------- 日志
            Section("logs", "日志与问题上报", fH);
            P("「日志」页会实时显示连接过程中的每一步。排查时先切到「全部」，把出错前后的十几行看清楚；"
              + "红色是错误、橙色是警告，都会加粗显示。", fP);
            P("右侧的「上报日志」会生成一份报告（版本、系统、连接参数、自检结果、最近日志），保存到桌面并帮你打开邮件草稿，"
              + "把附件发出去即可。报告里不含任何文件内容与密码以外的隐私数据。", fP);
            Note("报告中的密码字段会原样写入。如果不希望出现密码，先清空密码框再点「上报日志」，或手动删除报告里的那一行。", true, fP);

            // ---------------------------------------------------- 更新
            Section("update", "更新与版本回退", fH);
            P("「关于」页的「检查更新」会读取发布页的版本信息：有新版本时弹窗，可选择「立即更新」「稍后提醒」「暂不更新」，"
              + "还可以勾选「本版本不再提醒」。", fP);
            P("更新前会先把当前版本备份到版本库，然后下载、校验 SHA-256、替换程序并重启。替换失败会自动回滚。", fP);
            P("下载更新包时如果提示超时（国内直连 GitHub 较慢），程序会问「重新下载 / 打开下载页 / 稍后再说」；"
              + "选「打开下载页」手动下载 Vela-win64.zip，退出程序后覆盖 Vela.exe 即可，配置与历史版本都会保留。", fP);
            P("也可以在 vela.prefs 里加一行 mirror=https://你的镜像前缀，更新包就会改从镜像下载。", fP);
            P("「历史版本」里能看到最近几个版本，选中后点「回退到此版本」即可换回旧程序；配置与虚拟网卡设置不受影响。", fP);

            // ---------------------------------------------------- 托盘
            Section("tray", "托盘与窗口", fH);
            P("关闭窗口时会询问：最小化到托盘（后台继续运行，双击托盘图标恢复，右键可退出）、退出程序、或取消。", fP);
            P("窗口可以拖动四边与四角改变大小，也可以点右上角最大化或双击标题栏切换；系统缩放为 125% / 150% 时界面会整体等比放大。", fP);
            P("右上角的太阳 / 月亮按钮切换深色与浅色主题，选择会被记住。", fP);

            // ---------------------------------------------------- 安全
            Section("security", "安全与杀软误报", fH);
            P("客户端是未签名的可执行文件，Windows SmartScreen 与部分杀软可能提示「未知发布者」。这是缺少代码签名证书导致的常见误报。", fP);
            P("自证方法：对比发布页 SHA256SUMS.txt 里的哈希与本地文件哈希是否一致；用 netstat 观察程序只连接你填写的服务器；"
              + "或者直接按源码自行编译。", fP);
            Note("如果被 SmartScreen 拦住：点「更多信息」→「仍要运行」；如果是从压缩包解压的，可先右键 zip → 属性 → 勾选「解除锁定」再解压。", false, fP);

            // ---------------------------------------------------- 原理
            Section("terms", "原理与术语", fH);
            P("虚拟网卡：程序在系统里创建的一块虚拟网卡，给它分配 192.168.x.x 之类的内网地址，"
              + "数据从这块网卡进出，于是游戏与共享文件软件以为大家在同一个局域网。", fP);
            P("服务端（中转中心）：负责认证与牵线。它知道谁在线、各自的公网地址，然后把包转给目标；它不解密数据。", fP);
            P("打洞与中转：两端互相发包尝试直连，成功后走直连；失败则一律经服务端中转。CGNAT（运营商级 NAT）下几乎无法直连。", fP);
            P("虚拟 IP：组内的内网地址，只在本组内有意义，与你的真实公网 IP 无关。", fP);

            // ---------------------------------------------------- FAQ
            Section("faq", "常见问题", fH);
            Faq("连接成功但游戏里看不到房间？",
                "确认双方组名、密码一致且虚拟 IP 不同；游戏若支持「局域网」模式，进入后刷新房间列表；"
                + "部分游戏需要同一虚拟网段（前三段相同），并关闭 Windows 防火墙对游戏的拦截。", fQ, fP);
            Faq("提示「虚拟 IP 冲突」？",
                "组内有人用了同一个虚拟 IP。换一个最后一位（建议 .2 起依次排列），重新连接即可。", fQ, fP);
            Faq("能不能不开服务器，只用客户端？",
                "不能。Vela 需要一个双方都能访问的 UDP 端口来牵线，服务端就是干这个的；"
                + "一台 1 核 1G 的云主机足够几十人使用。", fQ, fP);
            Faq("服务器需要多大带宽？",
                "取决于有多少流量走中转。若大家都直连，服务端只转发少量信令，1 Mbps 也够；"
                + "若有人被迫中转，按「人数 × 单人流量的峰值」估算，云主机常见 1–5 Mbps 会很快成为瓶颈。", fQ, fP);
            Faq("为什么我的虚拟网卡老是未就绪？",
                "常见于网卡被禁用、驱动安装失败、或与其它虚拟网卡（如其它组网工具）抢同一块适配器。"
                + "在设备管理器里启用「TAP-Windows Adapter V9」，或右键「以管理员身份运行」后点「重新检测」。", fQ, fP);
            Faq("以管理员运行有必要吗？",
                "分配虚拟 IP、配置网卡需要管理员权限。普通权限下能连上服务器，但网卡拿不到地址，表现为「已连接却 ping 不通」。", fQ, fP);
            Faq("提示端口被占用？",
                "默认使用 UDP 9528/9530；如果与其它程序冲突，可在服务端启动参数里换端口，并在客户端填写对应端口。", fQ, fP);
            Faq("能不能多台电脑共用一个虚拟 IP？",
                "不可以。同一时刻一个虚拟 IP 只能对应一个客户端，否则服务器会拒绝后加入的那台。", fQ, fP);
            Faq("换电脑后需要重新配置吗？",
                "需要重新填服务器与组名密码；配置保存在程序目录的 vela.cfg 里，把该文件拷过去也可以。", fQ, fP);
            Faq("为什么文件传输速度只有几百 KB/s？",
                "多半是走了中转，而服务器带宽只有 1–5 Mbps。看「组内成员」里对方显示的是「直连」还是「中转」；"
                + "直连时速度取决于你家宽的上行。", fQ, fP);
            Faq("数据会被服务器看到吗？",
                "不会。数据用组名+密码派生的密钥加密，服务端只转发密文，既解不开也改不了。", fQ, fP);
            Faq("卸载后留下了什么？",
                "程序目录（含 vela.cfg 与 versions 版本库）、我的文档下的接收文件夹、以及 TAP 虚拟网卡驱动。"
                + "删除前两者即可；网卡驱动可在设备管理器里卸载。", fQ, fP);

            // 目录按钮
            for (int i = 0; i < _toc.Count; i++)
            {
                var t = _toc[i];
                t.Bounds = new Rectangle(12, 54 + i * 32, 162, 30);
                TocCard.Controls.Add(t);
            }

            // 首次布局
            Layout(0, 0);
            Apply("");
        }

        int _lastW;

        public void Layout(int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            TocCard.Bounds = new Rectangle(10, 6, 186, Math.Max(240, h - 12));
            BodyCard.Bounds = new Rectangle(206, 6, Math.Max(320, w - 216), Math.Max(240, h - 12));
            Flow.Bounds = new Rectangle(16, 58, Math.Max(200, BodyCard.Width - 48), Math.Max(80, BodyCard.Height - 70));
            if (_flowRail != null)
                _flowRail.Bounds = new Rectangle(Math.Max(120, BodyCard.Width - 26), 58, 12, Math.Max(60, BodyCard.Height - 70));
            _searchCard.Bounds = new Rectangle(Math.Max(120, BodyCard.Width - 268), 12, 252, 32);
            Search.Bounds = new Rectangle(12, 6, 224, 20);
            _tip.Bounds = new Rectangle(16, 20, Math.Max(60, BodyCard.Width - 300), 20);

            Reflow();
        }

        public void Reflow()
        {
            int inner = Math.Max(160, Flow.Width - 40);
            if (inner == _lastW) return;
            _lastW = inner;
            for (int i = 0; i < _blocks.Count; i++)
            {
                var b = _blocks[i] as IHelpBlock;
                if (b != null) b.SetWidth(inner);
            }
            Flow.PerformLayout();
            MiniScrollHost.HideNativeBars(Flow);
            if (_flowRail != null) _flowRail.RefreshFromHost();
        }

        void Apply(string q)
        {
            int shown = 0;
            for (int i = 0; i < _blocks.Count; i++)
            {
                var b = _blocks[i] as IHelpBlock;
                bool hit = q.Length == 0 || (b != null && b.SearchText.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                _blocks[i].Visible = hit;
                if (hit) shown++;
            }
            _tip.Text = q.Length == 0 ? "" : ("匹配 " + shown + " 段");
            Flow.PerformLayout();
            MiniScrollHost.HideNativeBars(Flow);
            if (_flowRail != null) _flowRail.RefreshFromHost();
        }

        MiniScrollHost _flowRail;
    }
}
