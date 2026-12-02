using System;
using System.Drawing;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Vela
{
    /// <summary>更新源设置：留空 = 自动（公共加速 → GitHub）；填自己的镜像可彻底绕开 GitHub。</summary>
    internal class MirrorForm : MiniForm
    {
        TextBox _tb;
        Label _state;

        public MirrorForm()
            : base("更新源", 560, 300)
        {
            Body.Controls.Add(new Label
            {
                Text = "更新包从哪里下载。「留空」= 自动：先试国内公共加速，再回退到 GitHub；\r\n" +
                       "填你自己的镜像地址，就完全不经过 GitHub（推荐，国内最快最稳）。",
                Font = T.F(8.8f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(20, 6, 520, 44)
            });

            var box = new Card
            {
                Bounds = new Rectangle(20, 58, 520, 42),
                Radius = 10,
                FillColor = T.Input,
                BorderColor = T.Line,
                Back = Surface
            };
            Body.Controls.Add(box);

            _tb = new TextBox
            {
                Bounds = new Rectangle(12, 11, 496, 20),
                BorderStyle = BorderStyle.None,
                BackColor = T.Card2,
                ForeColor = T.Text,
                Font = T.F(9.6f),
                Text = Updater.MirrorPref
            };
            var ph = new Label
            {
                Text = "http://<你的服务器>:8080（留空 = 自动）",
                Font = T.F(9.2f),
                ForeColor = T.Dim,
                BackColor = T.Input,
                AutoSize = false,
                Bounds = new Rectangle(13, 12, 480, 20)
            };
            box.Controls.Add(ph);

            box.Controls.Add(_tb);
            box.Click += delegate { _tb.Focus(); };
            ph.Click += delegate { _tb.Focus(); };
            _tb.BringToFront();
            _tb.TextChanged += delegate { ph.Visible = _tb.Text.Length == 0; };
            ph.Visible = _tb.Text.Length == 0;

            Body.Controls.Add(new Label
            {
                Text = "例：http://47.108.224.61:8080（在服务器上跑 server/mirror.py 就是这个地址）\r\n" +
                       "格式只填到端口，不要带结尾的斜杠；不填就是自动。",
                Font = T.F(8.3f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(20, 106, 520, 40)
            });

            _state = new Label
            {
                Text = "",
                Font = T.F(8.6f),
                ForeColor = T.Sub,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(20, 150, 520, 22)
            };
            Body.Controls.Add(_state);

            var ok = new Btn { Text = "保存", Kind = Btn.Style.Primary, Bounds = new Rectangle(20, 186, 96, 34), Font = T.F(8.8f) };
            ok.Click += delegate
            {
                string v = _tb.Text.Trim();
                if (v.Length > 0 && !v.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    _state.ForeColor = T.Bad;
                    _state.Text = "要写完整地址，例如 http://1.2.3.4:8080";
                    return;
                }
                Updater.MirrorPref = v;
                _state.ForeColor = T.Ok;
                _state.Text = v.Length == 0 ? "已设为自动（公共加速 → GitHub）" : "已保存：" + Updater.MirrorPref;
            };
            Body.Controls.Add(ok);

            var test = new Btn { Text = "测试", Kind = Btn.Style.Ghost, Bounds = new Rectangle(124, 186, 80, 34), Font = T.F(8.8f) };
            test.Click += delegate
            {
                string v = _tb.Text.Trim().TrimEnd('/');
                if (v.Length == 0)
                {
                    _state.ForeColor = T.Sub;
                    _state.Text = "自动模式下不用测，直接连就行。";
                    return;
                }
                _state.ForeColor = T.Sub;
                _state.Text = "正在连接 " + v + " …";
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string msg;
                    Color col;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    try
                    {
                        var req = (HttpWebRequest)WebRequest.Create(v + "/health");
                        req.Timeout = 4000;
                        req.ReadWriteTimeout = 4000;
                        req.UserAgent = "Vela/" + Brand.Version;
                        using (var resp = (HttpWebResponse)req.GetResponse())
                        using (var sr = new System.IO.StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        {
                            string body = sr.ReadToEnd().Trim();
                            msg = "连上了（" + sw.ElapsedMilliseconds + " ms）：" + (body.Length > 60 ? body.Substring(0, 60) : body);
                            col = T.Ok;
                        }
                    }
                    catch (Exception e)
                    {
                        msg = "连不上：" + Updater.FriendlyError(e);
                        col = T.Bad;
                    }
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            if (IsDisposed) return;
                            _state.ForeColor = col;
                            _state.Text = msg;
                        }));
                    }
                    catch (Exception) { }
                });
            };
            Body.Controls.Add(test);

            var cancel = new Btn { Text = "关闭", Kind = Btn.Style.Ghost, Bounds = new Rectangle(216, 186, 80, 34), Font = T.F(8.8f) };
            cancel.Click += delegate { Close(); };
            Body.Controls.Add(cancel);

            Body.Controls.Add(new Label
            {
                Text = "提示：镜像只转发 Vela 的更新文件，下载后仍会用官方清单里的 SHA-256 校验，镜像改包会被拒绝。",
                Font = T.F(8.2f),
                ForeColor = T.Dim,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(20, 232, 520, 22)
            });
        }
    }
}
