using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace FuCi.Desktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                {
                    UiScale.Factor = Math.Max(1f, screen.DpiX / 96f);
                }
            }
            catch
            {
                UiScale.Factor = 1f;
            }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(
                    "程序遇到一个意外问题：\r\n\r\n" + e.Exception.Message
                    + "\r\n\r\n如果问题反复出现，请重新打开程序。已经生成但尚未保存的诗稿请在重开前先保存。",
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    "浮辞没能正常启动：\r\n\r\n" + exception.Message,
                    "浮辞", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
