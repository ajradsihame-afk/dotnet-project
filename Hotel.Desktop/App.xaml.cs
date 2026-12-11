using System.Windows;
using Hotel.Data.Logging;
using Serilog;

namespace Hotel.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        LogConfig.Init();                                   // fichiers logs partagés
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Erreur non gérée dans l'application Desktop");
            MessageBox.Show(args.Exception.Message, "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
