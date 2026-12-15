using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sectorum.Services
{
    /// <summary>
    /// Manages rolling 5-day exturn log files for debugging and monitoring.
    /// Log files are stored in C:\SectorumData\ExturnLogs\ with daily rotation.
    /// </summary>
    public static class ExturnLogger
    {
        private static readonly string LogDirectory = @"C:\SectorumData\ExturnLogs";
        private static readonly int MaxLogAgeDays = 5;
        private static readonly object _lock = new object();

        /// <summary>
        /// Log an exturn message with timestamp
        /// </summary>
        public static void Log(long galaxyID, string message)
        {
            try
            {
                lock (_lock)
                {
                    EnsureDirectoryExists();
                    CleanupOldLogs();

                    string logFile = GetLogFilePath(DateTime.Now);
                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    string logEntry = $"[{timestamp}] Galaxy {galaxyID}: {message}";

                    File.AppendAllText(logFile, logEntry + Environment.NewLine);
                }
            }
            catch (Exception ex)
            {
                // Don't let logging errors crash the exturn
                System.Diagnostics.Debug.WriteLine($"ExturnLogger error: {ex.Message}");
            }
        }

        /// <summary>
        /// Log an exturn phase start
        /// </summary>
        public static void LogPhaseStart(long galaxyID, string phaseName)
        {
            Log(galaxyID, $"▶ {phaseName} started");
        }

        /// <summary>
        /// Log an exturn phase completion with optional count
        /// </summary>
        public static void LogPhaseComplete(long galaxyID, string phaseName, int? count = null)
        {
            if (count.HasValue)
            {
                Log(galaxyID, $"✓ {phaseName} completed ({count} items)");
            }
            else
            {
                Log(galaxyID, $"✓ {phaseName} completed");
            }
        }

        /// <summary>
        /// Log an error during exturn
        /// </summary>
        public static void LogError(long galaxyID, string phase, string errorMessage)
        {
            Log(galaxyID, $"✗ ERROR in {phase}: {errorMessage}");
        }

        /// <summary>
        /// Get combined log content from the last 5 days
        /// </summary>
        public static string GetRecentLogs()
        {
            try
            {
                lock (_lock)
                {
                    EnsureDirectoryExists();

                    var logEntries = new List<string>();
                    var cutoffDate = DateTime.Now.AddDays(-MaxLogAgeDays);

                    // Get all log files sorted by date (newest first)
                    var logFiles = Directory.GetFiles(LogDirectory, "exturn_log_*.txt")
                        .Select(f => new FileInfo(f))
                        .Where(f => f.LastWriteTime >= cutoffDate)
                        .OrderByDescending(f => f.Name)
                        .ToList();

                    if (logFiles.Count == 0)
                    {
                        return "No exturn logs found in the last 5 days.";
                    }

                    foreach (var file in logFiles)
                    {
                        string dateHeader = Path.GetFileNameWithoutExtension(file.Name)
                            .Replace("exturn_log_", "")
                            .Replace("_", "-");
                        
                        logEntries.Add($"═══════════════════════════════════════");
                        logEntries.Add($"  {dateHeader}");
                        logEntries.Add($"═══════════════════════════════════════");
                        
                        string[] lines = File.ReadAllLines(file.FullName);
                        logEntries.AddRange(lines);
                        logEntries.Add("");
                    }

                    return string.Join(Environment.NewLine, logEntries);
                }
            }
            catch (Exception ex)
            {
                return $"Error reading exturn logs: {ex.Message}";
            }
        }

        private static string GetLogFilePath(DateTime date)
        {
            string fileName = $"exturn_log_{date:yyyy-MM-dd}.txt";
            return Path.Combine(LogDirectory, fileName);
        }

        private static void EnsureDirectoryExists()
        {
            if (!Directory.Exists(LogDirectory))
            {
                Directory.CreateDirectory(LogDirectory);
            }
        }

        private static void CleanupOldLogs()
        {
            try
            {
                var cutoffDate = DateTime.Now.AddDays(-MaxLogAgeDays);
                var oldFiles = Directory.GetFiles(LogDirectory, "exturn_log_*.txt")
                    .Select(f => new FileInfo(f))
                    .Where(f => f.LastWriteTime < cutoffDate);

                foreach (var file in oldFiles)
                {
                    file.Delete();
                }
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }
}
