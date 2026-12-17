using System;
using System.Linq;
using System.Windows;

namespace QandilW
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase)))
            {
                int exitCode = 1;
                try
                {
                    exitCode = SmokeTests.Run();
                }
                catch (Exception ex)
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Qandil-W-smoke-test-error.txt"),
                        ex.ToString());
                    exitCode = 1;
                }

                Shutdown(exitCode);
                return;
            }

            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
    }
}
