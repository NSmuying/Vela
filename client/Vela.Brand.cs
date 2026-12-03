using System;

namespace Vela
{
    /// <summary>品牌与全局常量。改名只需要改这一个文件 + 文件名。</summary>
    public static class Brand
    {
        public const string Name = "Vela";
        public const string CnName = "维拉";
        public const string Version = "1.6.10";

        /// <summary>构建时注入的默认更新镜像（仓库里恒为空，由 CI 变量 VELA_MIRROR 写入）。</summary>
        public static string DefaultMirror = BuildInfo.Mirror;
        public const string ProtoName = "VELA/2";
        public const string Tagline = "自建服务器的虚拟局域网与组内文件传输";

        // 发布后把下面三个地址换成你自己的 GitHub 仓库
        public const string RepoUrl = "https://github.com/NSmuying/Vela";
        public const string UpdateUrl = "https://github.com/NSmuying/Vela/releases/latest/download/update.json";
        public const string IssuesUrl = "https://github.com/NSmuying/Vela/issues";
        public const string ReleasesUrl = "https://github.com/NSmuying/Vela/releases";

        public const string Copyright = "Copyright (c) 2026 Vela contributors · MIT License";
    }
}
