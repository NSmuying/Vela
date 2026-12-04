using System;
using System.IO;

namespace Vela
{
    internal static class TutCheck
    {
        static int Main()
        {
            var p = Tutorial.Extract();
            if (p == null) { Console.WriteLine("EXTRACT FAIL"); return 2; }
            var len = new FileInfo(p).Length;
            Console.WriteLine("path=" + p);
            Console.WriteLine("size=" + len);
            var head = "";
            using (var r = new StreamReader(p)) head = r.ReadLine();
            Console.WriteLine("first=" + head);
            return len > 1000 ? 0 : 3;
        }
    }
}
