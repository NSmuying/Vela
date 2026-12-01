import io, sys
P = r"D:\agentplay\p2p\Vela\client\Vela.UI.cs"
u = io.open(P, encoding="utf-8").read()
miss = []
def rep(a, b, tag):
    global u
    if a not in u:
        miss.append(tag); return
    u = u.replace(a, b, 1)

# 新增主题色 Bar：状态栏与底部区域的浅色调
rep('        public static Color Accent, Accent2, Ok, Warn, Bad, Soft, Hover, Input, CapHover, CapClose, SelBg, SelFg, SelLine;',
    '        public static Color Accent, Accent2, Ok, Warn, Bad, Soft, Hover, Input, CapHover, CapClose, SelBg, SelFg, SelLine, Bar;', "decl")

rep('                Input = Color.FromArgb(247, 249, 253);',
    '                Input = Color.FromArgb(247, 249, 253);\n                Bar = Color.FromArgb(233, 237, 245);', "light")

rep('                Input = Color.FromArgb(24, 28, 38);',
    '                Input = Color.FromArgb(24, 28, 38);\n                Bar = Color.FromArgb(22, 25, 33);', "dark")

# 状态栏用 Bar，并加一条分隔线
rep('            var bar = new Panel { Bounds = new Rectangle(0, H - StatusH, W, StatusH), BackColor = T.Nav };',
'''            var bar = new Panel { Bounds = new Rectangle(0, H - StatusH, W, StatusH), BackColor = T.Bar };
            bar.Paint += delegate (object s0, PaintEventArgs e0)
            {
                using (var p = new Pen(T.Line)) e0.Graphics.DrawLine(p, 0, 0, bar.Width, 0);
            };''', "statusbar")

io.open(P, "w", encoding="utf-8", newline="\n").write(u)
print("miss:", ", ".join(miss) if miss else "none")
