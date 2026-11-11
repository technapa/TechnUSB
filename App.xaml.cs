using System.Windows;

namespace TechnUSB;
public partial class App : Application
{
    bool reporting;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TechnUSB-error.log"), args.Exception + "\n");
            if (reporting || e.Args.Contains("--smoke-test")) { Shutdown(1); return; }
            reporting = true;
            MessageBox.Show(args.Exception.Message, "TechnUSB", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        };
    }
}
