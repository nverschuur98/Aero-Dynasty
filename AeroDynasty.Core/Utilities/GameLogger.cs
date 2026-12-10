using System;
using System.IO;

namespace AeroDynasty.Core.Utilities
{
    /// <summary>
    /// Minimal file-based logger for the simulation's own diagnostics (route demand recalculation,
    /// slow game-loop ticks, etc.). Console.WriteLine is already used throughout GameTasks in DEBUG
    /// builds, but it's invisible in a normal run of this app - it's a WinExe with no console attached,
    /// so those lines go nowhere unless you're specifically watching Visual Studio's Output window
    /// under a debugger. This writes to an actual file instead, so it's checkable any time, in any
    /// build configuration, regardless of how the game was launched.
    /// </summary>
    public static class GameLogger
    {
        private static readonly object _lock = new object();

        private static readonly string _logFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AeroDynasty",
            "game.log");

        /// <summary>Where the log file lives - shown once at startup (see GameData's constructor) so it's easy to find.</summary>
        public static string LogFilePath => _logFilePath;

        public static void Log(string message)
        {
            lock (_lock)
            {
                try
                {
                    string directory = Path.GetDirectoryName(_logFilePath);

                    if (!Directory.Exists(directory))
                        Directory.CreateDirectory(directory);

                    File.AppendAllText(_logFilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
                }
                catch
                {
                    // Logging must never crash the game - if the file can't be written to for any
                    // reason (locked, permissions, disk full), silently drop the line rather than
                    // taking anything else down with it.
                }
            }
        }
    }
}
