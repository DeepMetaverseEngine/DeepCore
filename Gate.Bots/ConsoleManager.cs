using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Common.Bots
{
    public static class ConsoleManager
    {
        [DllImport("kernel32.dll")]
        public static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        public static extern bool FreeConsole();

        // (可选) 获取当前控制台窗口的句柄，用于更高级的操作
        [DllImport("kernel32.dll")]
        public static extern IntPtr GetConsoleWindow();
    }
}
