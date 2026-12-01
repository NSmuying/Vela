using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Vela
{
    internal static class Probe
    {
        [STAThread]
        static void Main()
        {
            Environment.SetEnvironmentVariable("VELA_NO_TRAY", "1");
            Application.EnableVisualStyles();
            var f = new MainForm();
            f.ClientSize = new Size(1600, 900);
            f.CreateControl();
            Print(f, 0);
            Console.WriteLine("---- after Show ----");
            f.Show();
            Application.DoEvents();
            Print(f, 0);
        }

        static void Print(Control c, int depth)
        {
            if (c is RichTextBox || c.GetType().Name == "Card")
            {
                if (c.GetType().Name == "Card" || c is RichTextBox)
                {
                    string extra = "";
                    if (c is RichTextBox) extra = "  [rtb]";
                    Console.WriteLine("{0}{1} {2}{3}", new string(' ', depth * 2), c.GetType().Name, c.Bounds, extra);
                }
            }
            foreach (Control k in c.Controls) Print(k, depth + 1);
        }
    }
}
