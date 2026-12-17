using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Windows;

namespace QandilW
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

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

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            DiagnosticLogger.Error("Unhandled WPF dispatcher exception.", e.Exception);
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            DiagnosticLogger.Error("Unhandled application-domain exception. IsTerminating=" + e.IsTerminating, exception);
        }

        private void TaskScheduler_UnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            DiagnosticLogger.Error("Unobserved task exception.", e.Exception);
            e.SetObserved();
        }
    }
}
