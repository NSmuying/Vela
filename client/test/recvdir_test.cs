using System;
using System.IO;
namespace Vela {
  static class RecvDirTest {
    static int bad = 0;
    static void Check(string name, bool ok, string detail) {
      Console.WriteLine((ok ? "  [OK]   " : "  [FAIL] ") + name + (detail.Length > 0 ? "  — " + detail : ""));
      if (!ok) bad++;
    }
    static int Main() {
      string tmp = Path.Combine(Path.GetTempPath(), "vela-recv-" + Guid.NewGuid().ToString("N").Substring(0, 6));
      ClientPrefs.Set("recvdir", tmp);
      var hub = new TransferHub();
      Check("自定义目录生效", hub.SaveDir == tmp, hub.SaveDir);
      Check("目录已自动创建", Directory.Exists(tmp), tmp);

      ClientPrefs.Set("recvdir", "Z:\\definitely-not-exist\\vela");
      var hub2 = new TransferHub();
      Check("无效目录回落默认", hub2.SaveDir == TransferHub.DefaultSaveDir(), hub2.SaveDir);

      ClientPrefs.Set("recvdir", "");
      var hub3 = new TransferHub();
      Check("清空后回到默认", hub3.SaveDir == TransferHub.DefaultSaveDir(), hub3.SaveDir);

      Console.WriteLine(bad == 0 ? "结果: 通过" : ("结果: " + bad + " 项失败"));
      return bad;
    }
  }
}
