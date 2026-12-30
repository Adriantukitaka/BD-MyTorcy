using System.Runtime.InteropServices;
using TorcyApp.Forms;

namespace TorcyApp;

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        SetProcessDPIAware();
        ApplicationConfiguration.Initialize();
        Application.Run(new LoginForm());
    }
}
