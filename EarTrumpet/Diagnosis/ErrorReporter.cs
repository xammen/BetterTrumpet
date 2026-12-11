using EarTrumpet.DataModel.Storage;
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace EarTrumpet.Diagnosis
{
    class ErrorReporter
    {
        private static ErrorReporter s_instance;
        private readonly CircularBufferTraceListener _listener;
        private readonly FileTraceListener _fileListener;

        public ErrorReporter()
        {
            Debug.Assert(s_instance == null);
            s_instance = this;

            _listener = new CircularBufferTraceListener();
            Trace.Listeners.Clear();
            Trace.Listeners.Add(_listener);

            // File logging with rotation (5 files x 5MB)
            var logDir = GetLogDirectory();
            _fileListener = new FileTraceListener(logDir);
            Trace.Listeners.Add(_fileListener);

            Trace.WriteLine($"BetterTrumpet v{App.PackageVersion} starting — " +
                $"OS: {Environment.OSVersion}, " +
                $".NET: {Environment.Version}, " +
                $"Portable: {StorageFactory.IsPortableMode}");
        }

        public void DisplayDiagnosticData()
        {
            try
            {
                var confirm = MessageBox.Show(
                    EarTrumpet.Properties.Resources.DiagnosticsExportConfirmMessage,
                    EarTrumpet.Properties.Resources.DiagnosticsExportConfirmTitle,
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Information);
                if (confirm != MessageBoxResult.OK)
                {
                    return;
                }

                Trace.Flush();
                var stagingPath = LocalDataExporter.CreateStagingFolder(
                    _listener.GetLogText(),
                    GetLogDirectoryPath(),
                    null,
                    "manual-export",
                    includeLiveSnapshot: true);

                LocalDataExporter.ShowInExplorer(stagingPath);

                var review = MessageBox.Show(
                    EarTrumpet.Properties.Resources.DiagnosticsExportReviewMessage,
                    EarTrumpet.Properties.Resources.DiagnosticsExportReviewTitle,
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Information);
                if (review != MessageBoxResult.OK)
                {
                    CopyPathToClipboard(stagingPath);
                    MessageBox.Show(
                        string.Format(EarTrumpet.Properties.Resources.DiagnosticsExportStagingKeptMessage, PathSanitizer.Sanitize(stagingPath)),
                        EarTrumpet.Properties.Resources.DiagnosticsExportSuccessTitle,
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                var bundlePath = LocalDataExporter.ZipDirectory(stagingPath);
                CopyPathToClipboard(bundlePath);
                LocalDataExporter.ShowInExplorer(bundlePath);

                MessageBox.Show(
                    string.Format(EarTrumpet.Properties.Resources.DiagnosticsExportSuccessMessage, PathSanitizer.Sanitize(bundlePath)),
                    EarTrumpet.Properties.Resources.DiagnosticsExportSuccessTitle,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"ErrorReporter DisplayDiagnosticData failed: {ex}");

                MessageBox.Show(
                    string.Format(EarTrumpet.Properties.Resources.DiagnosticsExportFailedMessage, ex.Message),
                    EarTrumpet.Properties.Resources.DiagnosticsExportFailedTitle,
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        public static string ExportDiagnosticBundle(Exception exception = null, string reason = null, bool includeLiveSnapshot = true)
        {
            if (s_instance != null)
            {
                return s_instance.ExportDiagnosticBundleInstance(exception, reason, includeLiveSnapshot);
            }

            return LocalDataExporter.CreateSupportBundle(
                null,
                GetLogDirectory(),
                exception,
                reason,
                includeLiveSnapshot);
        }

        private string ExportDiagnosticBundleInstance(Exception exception, string reason, bool includeLiveSnapshot)
        {
            Trace.Flush();

            return LocalDataExporter.CreateSupportBundle(
                _listener.GetLogText(),
                GetLogDirectoryPath(),
                exception,
                reason,
                includeLiveSnapshot);
        }

        public static void CopyPathToClipboard(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                Clipboard.SetText(path);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"ErrorReporter CopyPathToClipboard failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Returns the log directory path. For portable mode, logs go next to the exe.
        /// For normal mode, logs go in %APPDATA%\BetterTrumpet\logs.
        /// </summary>
        public static string GetLogDirectory()
        {
            if (StorageFactory.IsPortableMode)
            {
                var exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                return Path.Combine(exeDir, "config", "logs");
            }
            else
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "BetterTrumpet", "logs");
            }
        }

        /// <summary>
        /// Returns the log directory path for the "Export logs" feature.
        /// </summary>
        public string GetLogDirectoryPath() => _fileListener?.GetLogDirectory();

        public static void LogWarning(Exception ex)
        {
            s_instance?.LogWarningInstance(ex);
        }
        
        private void LogWarningInstance(Exception ex)
        {
            Trace.WriteLine($"## Warning Notify ##: {ex}");
        }
    }
}
