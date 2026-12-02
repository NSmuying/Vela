#!/usr/bin/env python3
# ---------------------------------------------------------------------------
# Vela 组管理小工具（服务端本机使用）
#
#   python3 manage-groups.py list
#   python3 manage-groups.py add  "mygroup:密码"
#   python3 manage-groups.py set  "mygroup:新密码"
#   python3 manage-groups.py remove mygroup
#   python3 manage-groups.py list --conf /opt/vela/groups.conf
#
# 只改 /opt/vela/groups.conf，不重启服务；改完按提示 restart 才生效。
# ---------------------------------------------------------------------------
import argparse
import io
import os
import sys

DEFAULT_CONF = "/opt/vela/groups.conf"


def parse_line(line):
    """返回 (组名, 原始行)；注释与空行返回 (None, line)。"""
    raw = line.rstrip("\n")
    t = raw.strip()
    if not t or t.startswith("#"):
        return None, raw
    ieq, icolon = t.find("="), t.find(":")
    if ieq >= 0 and (icolon < 0 or ieq < icolon):
        name = t[:ieq].strip()
    elif icolon >= 0:
        name = t[:icolon].strip()
    elif "\t" in t:
        name = t.split("\t", 1)[0].strip()
    else:
        parts = t.split()
        name = parts[0].strip() if parts else ""
    return (name or None), raw


def load(path):
    if not os.path.exists(path):
        return []
    with io.open(path, "r", encoding="utf-8-sig") as f:
        return f.read().splitlines()


def save(path, lines):
    tmp = path + ".tmp"
    with io.open(tmp, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    try:
        os.chmod(tmp, 0o600)
    except OSError:
        pass
    os.replace(tmp, path)


def split_item(item):
    if ":" not in item:
        raise SystemExit("格式应为 组名:密码，例如 \"mygroup:yourpass\"")
    name, pw = item.split(":", 1)
    name, pw = name.strip(), pw
    if not name or not pw.strip():
        raise SystemExit("组名和密码都不能为空")
    if any(c.isspace() for c in name):
        raise SystemExit("组名里不要有空格")
    return name, pw


def cmd_list(args):
    lines = load(args.conf)
    names = []
    for line in lines:
        name, _ = parse_line(line)
        if name:
            names.append(name)
    if not names:
        print("（还没有任何组）")
        return 0
    print("当前组（%d 个）：" % len(names))
    for n in names:
        print("  - " + n)
    print("")
    print("每个组是一个独立的虚拟网络：组内可以互访，组与组之间完全隔离。")
    return 0


def cmd_add(args):
    name, pw = split_item(args.item)
    lines = load(args.conf)
    for i, line in enumerate(lines):
        n, _ = parse_line(line)
        if n == name:
            print("组 %s 已存在，未做改动。" % name)
            print("要改密码请用：python3 manage-groups.py set \"%s:新密码\"" % name)
            return 1
    lines.append("%s=%s" % (name, pw))
    save(args.conf, lines)
    print("已添加组 %s（共 %d 个组）" % (name, count_groups(lines)))
    hint_restart()
    return 0


def cmd_set(args):
    name, pw = split_item(args.item)
    lines = load(args.conf)
    for i, line in enumerate(lines):
        n, _ = parse_line(line)
        if n == name:
            lines[i] = "%s=%s" % (name, pw)
            save(args.conf, lines)
            print("已更新组 %s 的密码" % name)
            hint_restart()
            return 0
    print("没有找到组 %s；用 add 命令添加。" % name)
    return 1


def cmd_remove(args):
    name = args.name.strip()
    lines = load(args.conf)
    out = [line for line in lines if parse_line(line)[0] != name]
    if len(out) == len(lines):
        print("没有找到组 %s" % name)
        return 1
    save(args.conf, out)
    print("已删除组 %s（剩余 %d 个组）" % (name, count_groups(out)))
    hint_restart()
    return 0


def count_groups(lines):
    return sum(1 for line in lines if parse_line(line)[0])


def hint_restart():
    print("")
    print("重启服务后生效：  systemctl restart vela")
    print("看日志确认：      tail -n 20 /opt/vela/vela.log")


def main(argv=None):
    p = argparse.ArgumentParser(description="Vela 组管理")
    p.add_argument("--conf", default=os.environ.get("VELA_CONF", DEFAULT_CONF),
                   help="groups.conf 路径（默认 %s）" % DEFAULT_CONF)
    sub = p.add_subparsers(dest="cmd")

    sp = sub.add_parser("list", help="列出所有组")
    sp.set_defaults(func=cmd_list)

    sp = sub.add_parser("add", help="添加一个组，参数 \"组名:密码\"")
    sp.add_argument("item")
    sp.set_defaults(func=cmd_add)

    sp = sub.add_parser("set", help="修改某个组的密码，参数 \"组名:新密码\"")
    sp.add_argument("item")
    sp.set_defaults(func=cmd_set)

    sp = sub.add_parser("remove", help="删除一个组")
    sp.add_argument("name")
    sp.set_defaults(func=cmd_remove)

    args = p.parse_args(argv)
    if not getattr(args, "func", None):
        p.print_help()
        return 2
    if not os.path.exists(args.conf) and args.cmd != "list":
        print("找不到配置文件：%s" % args.conf, file=sys.stderr)
        return 1
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
