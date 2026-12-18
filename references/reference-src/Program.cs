using System;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("窗口投屏")]
[assembly: AssemblyDescription("窗口投屏 - 轻量级窗口镜像投屏工具")]
[assembly: AssemblyProduct("窗口投屏")]
[assembly: AssemblyCompany("")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace WindowRelay
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                try
                {
                    MessageBox.Show("程序遇到一个错误：\r\n" + e.Exception.Message, "窗口投屏", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            };
            Application.Run(new MainForm());
        }
    }
}