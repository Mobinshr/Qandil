using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace QandilW
{
    public enum UpdateCheckStatus { NoOfficialRelease, UpToDate, UpdateAvailable }
    public sealed class UpdateCheckResult { public UpdateCheckStatus Status { get; set; } public UpdateReleaseInfo Release { get; set; } }
    public sealed class UpdateReleaseInfo
    {
        public Version Version { get; set; }
        public string TagName { get; set; }
        public string Title { get; set; }
        public string Notes { get; set; }
        public string ReleasePageUrl { get; set; }
        public string AssetName { get; set; }
        public string AssetUrl { get; set; }
        public long AssetSize { get; set; }
        public string Sha256Digest { get; set; }
    }
    public sealed class UpdateDownloadProgress { public long BytesReceived { get; set; } public long TotalBytes { get; set; } }

    public sealed class UpdateService
    {
        private const string Repository = "Mobinshr/Qandil";
        private const string LatestReleaseApi = "https://api.github.com/repos/Mobinshr/Qandil/releases/latest";
        private static readonly HttpClient ApiClient = CreateClient(TimeSpan.FromSeconds(25));
        private static readonly HttpClient DownloadClient = CreateClient(TimeSpan.FromMinutes(8));

        private static HttpClient CreateClient(TimeSpan timeout)
        {
            var client = new HttpClient();
            client.Timeout = timeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Qandil-Updater");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2026-03-10");
            return client;
        }

        public static Version GetCurrentVersion()
        {
            var version = typeof(UpdateService).Assembly.GetName().Version;
            return version == null ? new Version(1, 0, 0) : new Version(version.Major, version.Minor, Math.Max(0, version.Build));
        }

        public async Task<UpdateCheckResult> CheckLatestReleaseAsync(Version currentVersion)
        {
            if (currentVersion == null) throw new ArgumentNullException("currentVersion");
            using (var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi))
            {
                request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                using (var response = await ApiClient.SendAsync(request).ConfigureAwait(false))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return new UpdateCheckResult { Status = UpdateCheckStatus.NoOfficialRelease };
                    response.EnsureSuccessStatusCode();
                    return ParseLatestReleaseJson(await response.Content.ReadAsStringAsync().ConfigureAwait(false), currentVersion);
                }
            }
        }

        public static UpdateCheckResult ParseLatestReleaseJson(string json, Version currentVersion)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Empty GitHub release response.");
            var root = JObject.Parse(json);
            if ((root["draft"] != null && root["draft"].Value<bool>()) ||
                (root["prerelease"] != null && root["prerelease"].Value<bool>()))
                return new UpdateCheckResult { Status = UpdateCheckStatus.NoOfficialRelease };

            var tag = Convert.ToString(root["tag_name"], CultureInfo.InvariantCulture);
            var match = Regex.Match(tag ?? "", @"^v(?<version>\d+\.\d+\.\d+)$", RegexOptions.CultureInvariant);
            Version releaseVersion;
            if (!match.Success || !Version.TryParse(match.Groups["version"].Value, out releaseVersion))
                throw new InvalidDataException("Invalid stable version tag.");
            if (releaseVersion <= currentVersion)
                return new UpdateCheckResult { Status = UpdateCheckStatus.UpToDate };

            var expectedName = "Qandil-v" + releaseVersion + "-win-x64-Setup.exe";
            var assets = root["assets"] as JArray ?? new JArray();
            JObject selected = null;
            foreach (var token in assets)
            {
                var asset = token as JObject;
                if (asset != null && string.Equals((string)asset["name"], expectedName, StringComparison.Ordinal))
                { selected = asset; break; }
            }
            if (selected == null) throw new InvalidDataException("Windows Setup asset is missing.");

            var assetUrl = (string)selected["browser_download_url"];
            Uri assetUri;
            if (!Uri.TryCreate(assetUrl, UriKind.Absolute, out assetUri) ||
                assetUri.Scheme != Uri.UriSchemeHttps ||
                !string.Equals(assetUri.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
                !assetUri.AbsolutePath.StartsWith("/" + Repository + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The update URL is not an official Qandil release asset.");

            var releaseUrl = (string)root["html_url"];
            Uri releaseUri;
            if (!Uri.TryCreate(releaseUrl, UriKind.Absolute, out releaseUri) ||
                releaseUri.Scheme != Uri.UriSchemeHttps ||
                !string.Equals(releaseUri.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
                !releaseUri.AbsolutePath.StartsWith("/" + Repository + "/releases/tag/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The release page URL is not an official Qandil release.");

            long size;
            if (!long.TryParse(Convert.ToString(selected["size"], CultureInfo.InvariantCulture), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out size) || size <= 0)
                throw new InvalidDataException("Invalid release asset size.");
            var digest = (string)selected["digest"];
            if (!string.IsNullOrWhiteSpace(digest) &&
                !Regex.IsMatch(digest, @"^sha256:[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant))
                throw new InvalidDataException("Unsupported release checksum.");

            return new UpdateCheckResult
            {
                Status = UpdateCheckStatus.UpdateAvailable,
                Release = new UpdateReleaseInfo
                {
                    Version = releaseVersion, TagName = tag,
                    Title = (string)root["name"] ?? ("Qandil " + releaseVersion),
                    Notes = (string)root["body"] ?? "",
                    ReleasePageUrl = releaseUrl, AssetName = expectedName, AssetUrl = assetUrl,
                    AssetSize = size, Sha256Digest = string.IsNullOrWhiteSpace(digest) ? null : digest.Substring(7)
                }
            };
        }

        public async Task<string> DownloadInstallerAsync(UpdateReleaseInfo release, IProgress<UpdateDownloadProgress> progress, CancellationToken token)
        {
            if (release == null) throw new ArgumentNullException("release");
            if (release.AssetSize < 1000000) throw new InvalidDataException("Installer is unexpectedly small.");

            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Qandil-W", "Updates");
            Directory.CreateDirectory(directory);
            var output = Path.Combine(directory, release.AssetName);
            CleanupStaleDownloads(directory, output);
            var partial = output + "." + Guid.NewGuid().ToString("N") + ".partial";
            try
            {
                using (var response = await DownloadClient.GetAsync(release.AssetUrl, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value != release.AssetSize)
                        throw new InvalidDataException("Download length differs from release metadata.");

                    using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var target = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        var buffer = new byte[81920];
                        long received = 0;
                        int count;
                        while ((count = await source.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                        {
                            await target.WriteAsync(buffer, 0, count, token).ConfigureAwait(false);
                            received += count;
                            if (progress != null) progress.Report(new UpdateDownloadProgress { BytesReceived = received, TotalBytes = release.AssetSize });
                        }
                        await target.FlushAsync(token).ConfigureAwait(false);
                        if (received != release.AssetSize) throw new InvalidDataException("Downloaded installer is incomplete.");
                    }
                }

                if (!string.IsNullOrWhiteSpace(release.Sha256Digest))
                {
                    string actual;
                    using (var sha = SHA256.Create())
                    using (var stream = File.OpenRead(partial))
                        actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(actual, release.Sha256Digest, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Installer SHA-256 checksum does not match.");
                }

                if (File.Exists(output)) File.Delete(output);
                File.Move(partial, output);
                return output;
            }
            catch (Exception downloadError)
            {
                DiagnosticLogger.Warning("The update installer download did not complete.", downloadError);
                try { if (File.Exists(partial)) File.Delete(partial); }
                catch (Exception cleanupError) { DiagnosticLogger.Warning("Could not remove a partial update download.", cleanupError); }
                throw;
            }
        }

        private static void CleanupStaleDownloads(string directory, string keepPath)
        {
            var keep = Path.GetFullPath(keepPath);
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var extension = Path.GetExtension(file);
                if (!extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".partial", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (string.Equals(Path.GetFullPath(file), keep, StringComparison.OrdinalIgnoreCase))
                    continue;

                // Do not remove a download another running Qandil process may still be using.
                if (File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-1))
                    continue;

                try { File.Delete(file); }
                catch (Exception ex)
                {
                    DiagnosticLogger.Warning("Could not remove a stale update download: " + file, ex);
                }
            }
        }

        public static void LaunchInstallerAndRestart(string installerPath, string applicationPath)
        {
            if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
                throw new FileNotFoundException("Downloaded installer not found.", installerPath);
            if (string.IsNullOrWhiteSpace(applicationPath))
                throw new ArgumentException("Application path is required.", "applicationPath");

            var applicationDirectory = Path.GetDirectoryName(applicationPath);
            if (string.IsNullOrWhiteSpace(applicationDirectory))
                throw new ArgumentException("Application directory could not be resolved.", "applicationPath");
            // The updater may be running from Qandil-W.exe before the branding migration.
            // Reopen the new Qandil.exe after the in-place installer has replaced the old files.
            var nextApplicationPath = Path.Combine(applicationDirectory, "Qandil.exe");
            var logPath = Path.Combine(Path.GetDirectoryName(installerPath), "update-install.log");
            var script =
                "$ErrorActionPreference = 'Stop'\r\n" +
                "$installer = " + PowerShellLiteral(installerPath) + "\r\n" +
                "$application = " + PowerShellLiteral(nextApplicationPath) + "\r\n" +
                "$log = " + PowerShellLiteral(logPath) + "\r\n" +
                "Start-Sleep -Seconds 3\r\n" +
                "try {\r\n" +
                "  'Starting Qandil update installation.' | Out-File -FilePath $log -Encoding utf8\r\n" +
                "  $logArg = '/LOG=' + [char]34 + $log + [char]34\r\n" +
                "  $setup = Start-Process -FilePath $installer -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/CURRENTUSER','/CLOSEAPPLICATIONS',$logArg) -Wait -PassThru\r\n" +
                "  if ($setup.ExitCode -ne 0) { throw ('Setup exited with code ' + $setup.ExitCode) }\r\n" +
                "  Start-Sleep -Seconds 1\r\n" +
                "  if (!(Test-Path -LiteralPath $application)) { throw 'Updated Qandil executable was not found.' }\r\n" +
                "  Start-Process -FilePath $application\r\n" +
                "  'Update installed and Qandil restarted.' | Out-File -FilePath $log -Append -Encoding utf8\r\n" +
                "} catch {\r\n" +
                "  ($_ | Out-String) | Out-File -FilePath $log -Append -Encoding utf8\r\n" +
                "  if (Test-Path -LiteralPath $application) { Start-Process -FilePath $application -ArgumentList '--update-install-failed' }\r\n" +
                "} finally {\r\n" +
                "  Remove-Item -LiteralPath $installer -Force -ErrorAction SilentlyContinue\r\n" +
                "}\r\n";
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var info = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
            };
            var process = Process.Start(info);
            if (process == null) throw new InvalidOperationException("Updater helper could not be started.");
        }

        private static string PowerShellLiteral(string value) { return "'" + (value ?? "").Replace("'", "''") + "'"; }
    }
}
