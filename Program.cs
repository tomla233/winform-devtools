using System;
using System.Windows.Forms;

namespace DevTools;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        EmbeddedAssemblyResolver.Register();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
