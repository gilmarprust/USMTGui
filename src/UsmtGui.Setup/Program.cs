using System;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using UsmtGui.Setup.UI;

namespace UsmtGui.Setup;

internal static class Program
{
    /// <summary>
    /// Sem argumentos: se o runtime do .NET e o USMT estão na pasta, abre o UsmtGui.exe direto e sai.
    /// Com /setup (ou quando falta algo): mostra a janela do assistente.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var context = new SetupContext(AppDomain.CurrentDomain.BaseDirectory);
        var forceUi = args.Any(a =>
            a.Equals("/setup", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--setup", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-setup", StringComparison.OrdinalIgnoreCase));

        if (!forceUi && context.ReadyToLaunch && context.TryLaunchMain(out _))
            return 0;

        Application.Run(new SetupForm(context));
        return 0;
    }
}
