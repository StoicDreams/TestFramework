using System.Text;

namespace StoicDreams;

internal class ConsoleHelper
{
    /// <summary>
    /// Run the action, then fail with <see cref="ConsoleWatchException"/> if the console output it produced contains a watched message.
    /// </summary>
    internal void WatchConsole(Action proc)
    {
        StringWriter logs = new();
        CaptureConsole(logs, proc);
        CheckConsoleLogs(logs.ToString());
    }

    /// <summary>
    /// Run the action and return the exception it threw, or null if it threw none.
    /// The console output is only checked for watched messages when the action threw nothing,
    /// and a <see cref="ConsoleWatchException"/> from that check is thrown, never returned.
    /// </summary>
    internal Exception? CatchException(Action proc)
    {
        StringWriter logs = new();
        try
        {
            CaptureConsole(logs, proc);
        }
        catch (Exception ex)
        {
            return ex;
        }
        CheckConsoleLogs(logs.ToString());
        return null;
    }

    private static void CaptureConsole(StringWriter logs, Action proc)
    {
        ConsoleRouter.Install();
        StringWriter? previous = ConsoleRouter.Capture.Value;
        ConsoleRouter.Capture.Value = logs;
        try
        {
            proc.Invoke();
        }
        finally
        {
            ConsoleRouter.Capture.Value = previous;
        }
    }

    private void CheckConsoleLogs(string logs)
    {
        if (ConsoleWatch.Length == 0) return;
        if (string.IsNullOrWhiteSpace(logs)) return;
        foreach (string message in ConsoleWatch)
        {
            if (logs.Contains(message, StringComparison.OrdinalIgnoreCase))
            {
                throw new ConsoleWatchException($"Test Failed: Console contained `{message}`");
            }
        }
    }

    internal string[] ConsoleWatch { get; set; } = [];

    /// <summary>
    /// Console.Out replacement that still writes everything to the original output,
    /// and also copies it to the capture of the current async flow, so tests running in parallel each see only their own output.
    /// </summary>
    private sealed class ConsoleRouter(TextWriter original) : TextWriter
    {
        internal static readonly AsyncLocal<StringWriter?> Capture = new();
        private static readonly Lock InstallLock = new();
        private static TextWriter? Installed;

        internal static void Install()
        {
            lock (InstallLock)
            {
                if (Installed is not null && ReferenceEquals(Console.Out, Installed)) return;
                Console.SetOut(new ConsoleRouter(Console.Out));
                Installed = Console.Out;
            }
        }

        public override Encoding Encoding => original.Encoding;

        public override void Write(char value)
        {
            original.Write(value);
            if (Capture.Value is StringWriter capture)
            {
                lock (capture) { capture.Write(value); }
            }
        }

        public override void Write(char[] buffer, int index, int count)
        {
            original.Write(buffer, index, count);
            if (Capture.Value is StringWriter capture)
            {
                lock (capture) { capture.Write(buffer, index, count); }
            }
        }

        public override void Write(string? value)
        {
            original.Write(value);
            if (Capture.Value is StringWriter capture)
            {
                lock (capture) { capture.Write(value); }
            }
        }

        public override void Flush() => original.Flush();
    }
}
