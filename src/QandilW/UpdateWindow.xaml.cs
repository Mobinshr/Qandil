using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;

namespace QandilW
{
    public partial class UpdateWindow : Window
    {
        private readonly UpdateReleaseInfo _release;
        private readonly Version _currentVersion;
        private readonly string _language;
        private readonly UpdateService _service;
        private CancellationTokenSource _downloadCancellation;
        private string _installerPath;
        private bool _isDownloading;

        internal UpdateWindow(UpdateReleaseInfo release, Version currentVersion, string language)
        {
            if (release == null) throw new ArgumentNullException("release");
            InitializeComponent();
            _release = release;
            _currentVersion = currentVersion ?? new Version(1, 0, 0);
            _language = language ?? "fa";
            _service = new UpdateService();
            FlowDirection = Localization.IsRightToLeft(_language) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Title = Localization.Get(_language, "UpdateDialogTitle");
            TitleText.Text = Localization.Get(_language, "UpdateDialogTitle");
            SubtitleText.Text = Localization.Get(_language, "UpdateAvailable");
            CurrentVersionLabel.Text = Localization.Get(_language, "CurrentVersion");
            LatestVersionLabel.Text = Localization.Get(_language, "LatestVersion");
            CurrentVersionText.Text = _currentVersion.ToString();
            LatestVersionText.Text = _release.Version.ToString();
            ReleaseNotesLabel.Text = Localization.Get(_language, "ReleaseNotes");
            ReleaseNotesText.Text = string.IsNullOrWhiteSpace(_release.Notes) ? Localization.Get(_language, "NoReleaseNotes") : _release.Notes.Trim();
            DownloadButton.Content = Localization.Get(_language, "DownloadUpdate");
            InstallButton.Content = Localization.Get(_language, "InstallUpdate");
            CloseButton.Content = Localization.Get(_language, "Close");
            StatusText.Text = Localization.Get(_language, "UpdateAvailable");
        }

        private async void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isDownloading) return;
            _isDownloading = true;
            _downloadCancellation = new CancellationTokenSource();
            DownloadButton.IsEnabled = false;
            InstallButton.IsEnabled = false;
            DownloadProgress.Value = 0;
            DownloadProgress.IsIndeterminate = true;
            StatusText.Text = Localization.Get(_language, "DownloadingUpdate");

            var progress = new Progress<UpdateDownloadProgress>(value =>
            {
                if (!IsVisible || value.TotalBytes <= 0) return;
                DownloadProgress.IsIndeterminate = false;
                DownloadProgress.Value = Math.Min(100.0, value.BytesReceived * 100.0 / value.TotalBytes);
                StatusText.Text = Localization.Get(_language, "DownloadingUpdate") + " " +
                    Math.Round(DownloadProgress.Value).ToString("0", CultureInfo.InvariantCulture) + "%";
            });

            try
            {
                _installerPath = await _service.DownloadInstallerAsync(_release, progress, _downloadCancellation.Token);
                if (!IsVisible) return;
                DownloadProgress.IsIndeterminate = false;
                DownloadProgress.Value = 100;
                StatusText.Text = Localization.Get(_language, "UpdateDownloaded");
                InstallButton.IsEnabled = true;
                DownloadButton.IsEnabled = true;
            }
            catch (OperationCanceledException)
            {
                if (IsVisible) { StatusText.Text = Localization.Get(_language, "UpdateDownloadFailed"); DownloadButton.IsEnabled = true; }
            }
            catch (Exception downloadError)
            {
                DiagnosticLogger.Warning("Update download window failed.", downloadError);
                if (IsVisible) { StatusText.Text = Localization.Get(_language, "UpdateDownloadFailed"); DownloadButton.IsEnabled = true; }
            }
            finally
            {
                _isDownloading = false;
                if (_downloadCancellation != null) { _downloadCancellation.Dispose(); _downloadCancellation = null; }
            }
        }

        private void InstallButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_installerPath)) return;
            try
            {
                var exe = Process.GetCurrentProcess().MainModule.FileName;
                UpdateService.LaunchInstallerAndRestart(_installerPath, exe);
                InstallButton.IsEnabled = false;
                DownloadButton.IsEnabled = false;
                StatusText.Text = Localization.Get(_language, "InstallUpdate");
                Application.Current.Shutdown();
            }
            catch (Exception installError)
            {
                DiagnosticLogger.Error("Could not start the update installer.", installError);
                StatusText.Text = Localization.Get(_language, "UpdateInstallFailed");
                InstallButton.IsEnabled = true;
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) { Close(); }
        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isDownloading && _downloadCancellation != null) _downloadCancellation.Cancel();
        }
    }
}