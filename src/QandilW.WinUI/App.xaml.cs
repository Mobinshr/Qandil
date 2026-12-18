using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using QandilW;

namespace QandilW.WinUI
{
    public partial class App : Application
    {
        private Window _window;

        public App()
        {
            InitializeComponent();
            UnhandledException += (sender, args) =>
                DiagnosticLogger.Error("Unhandled WinUI dispatcher exception.", args.Exception);
            AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
                DiagnosticLogger.Error(
                    "Unhandled application-domain exception. IsTerminating=" + args.IsTerminating,
                    args.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (sender, args) =>
            {
                DiagnosticLogger.Error("Unobserved task exception.", args.Exception);
                args.SetObserved();
            };
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            if (Environment.GetCommandLineArgs().Any(a =>
                string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase)))
            {
                var exitCode = 1;
                try
                {
                    exitCode = CoreSmokeTests.Run();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(
                        Path.Combine(Path.GetTempPath(), "Qandil-W-smoke-test-error.txt"),
                        ex.ToString());
                }
                Environment.Exit(exitCode);
                return;
            }

            _window = new MainWindow();
            _window.Activate();
        }
    }
}
