using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
static class ProbeFont
{
    static void Try(string file)
    {
        var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var p = Path.Combine(dir, file);
        if (!File.Exists(p)) { Console.WriteLine(file + " : 文件不存在"); return; }
        var pfc = new PrivateFontCollection();
        pfc.AddFontFile(p);
        Console.WriteLine(file + " : families=" + pfc.Families.Length +
            (pfc.Families.Length > 0 ? " -> " + pfc.Families[0].Name : ""));
    }
    static void Main()
    {
        Try("STHUPO.TTF"); Try("simyou.ttf"); Try("SIMYOU.TTF");
    }
}
