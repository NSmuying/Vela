using System;
using System.Drawing;
using System.Windows.Forms;

namespace Vela
{
    static class LvProbe
    {
        [STAThread]
        static int Main()
        {
            ClientPrefs.Set("theme", "dark");
            Application.EnableVisualStyles();
            var f = new MainForm();
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(0, 0);
            f.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(300);

            var lv = Find(f, typeof(ListView)) as ListView;
            if (lv == null) { Console.WriteLine("none"); return 1; }
            Console.WriteLine("parent=" + (lv.Parent == null ? "null" : lv.Parent.GetType().Name + "@" + lv.Parent.Bounds));
            Console.WriteLine("bounds=" + lv.Bounds + " visible=" + lv.Visible + " handle=" + lv.IsHandleCreated);
            Console.WriteLine("headerStyle=" + lv.HeaderStyle + " cols=" + lv.Columns.Count + " client=" + lv.ClientSize);
            foreach (Control c in lv.Parent.Controls)
                Console.WriteLine("  sibling " + c.GetType().Name + " " + c.Bounds + " vis=" + c.Visible + " idx=" + lv.Parent.Controls.GetChildIndex(c));
            f.Close();
            return 0;
        }

        static Control Find(Control root, Type t)
        {
            foreach (Control c in root.Controls)
            {
                if (t.IsInstanceOfType(c)) return c;
                var r = Find(c, t);
                if (r != null) return r;
            }
            return null;
        }
    }
}
