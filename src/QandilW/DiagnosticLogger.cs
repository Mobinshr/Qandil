using System;
using System.IO;
using System.Text;

namespace QandilW
{
    internal static class DiagnosticLogger
    {
        private static readonly object Sync = new object();
        private const long MaximumLogBytes = 1024L * 1024L;

        public static string LogFilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Qandil-W", "Logs", "qandil-w.log");
            }
        }

        public static void Info(string message) { Write("INFO", message, null); }
        public static void Warning(string message, Exception exception = null) { Write("WARN", message, exception); }
        public static void Error(string message, Exception exception = null) { Write("ERROR", message, exception); }

        private static void Write(string level, string message, Exception exception)
        {
            try
            {
                lock (Sync)
                {
                    var path = LogFilePath;
                    var directory = Path.GetDirectoryName(path);
                    if (string.IsNullOrWhiteSpace(directory)) return;
                    Directory.CreateDirectory(directory);

                    if (File.Exists(path) && new FileInfo(path).Length >= MaximumLogBytes)
                    {
                        var backup = path + ".1";
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(path, backup);
                    }

                    var builder = new StringBuilder();
                    builder.Append(DateTimeOffset.UtcNow.ToString("O"));
                    builder.Append(" [").Append(level).Append("] ");
                    builder.Append((message ?? "").Replace("\r", " ").Replace("\n", " "));
                    if (exception != null)
                    {
                        builder.AppendLine();
                        builder.Append(exception);
                    }
                    builder.AppendLine();
                    File.AppendAllText(path, builder.ToString(), new UTF8Encoding(false));
                }
            }
            catch
            {
                // Diagnostics must never prevent the application from starting or closing.
            }
        }
    }
}
