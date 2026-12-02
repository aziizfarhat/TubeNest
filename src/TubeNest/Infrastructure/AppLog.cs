using System.Text;

namespace TubeNest.Infrastructure;

/// <summary>
/// Minimal, dependency-free crash log for the desktop process. It writes one plain-text file in
/// the data folder so a failure that would otherwise close the window can still be diagnosed.
/// </summary>
/// <remarks>
/// Only the exception type, message and stack trace are written. Secrets, the YouTube API key and
/// the library content are never read by this type. Logging is best effort: a read-only data folder
/// must never turn a diagnostic into another failure.
/// </remarks>
public static class AppLog
{
    /// <summary>Name of the log file inside the data folder.</summary>
    public const string FileName = "tubenest.log";

    private static readonly object Gate = new();

    private static string? _filePath;
    private static bool _echoToStderr;
    private static bool _handlersInstalled;

    /// <summary>The active log path, or <c>null</c> when logging was not initialized.</summary>
    public static string? FilePath
    {
        get
        {
            lock (Gate)
            {
                return _filePath;
            }
        }
    }

    /// <summary>Points the log at <paramref name="dataDirectory"/>; nothing is created until the first write.</summary>
    public static void Initialize(string dataDirectory, bool echoToStderr = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        lock (Gate)
        {
            _filePath = Path.Combine(dataDirectory, FileName);
            _echoToStderr = echoToStderr;
        }
    }

    /// <summary>
    /// Hooks the process-wide exception sources that no application code can catch. Safe to call
    /// more than once; the handlers are installed only once.
    /// </summary>
    public static void InstallGlobalHandlers()
    {
        lock (Gate)
        {
            if (_handlersInstalled)
            {
                return;
            }

            _handlersInstalled = true;
        }

        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    /// <summary>Records an exception under a short source label.</summary>
    public static void Error(string source, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Write(source, Format(exception));
    }

    /// <summary>Records a short diagnostic message.</summary>
    public static void Write(string source, string message)
    {
        string? path;
        bool echo;

        lock (Gate)
        {
            path = _filePath;
            echo = _echoToStderr;
        }

        if (path is null)
        {
            return;
        }

        var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{source}] {message}";
        Append(path, line);

        if (echo)
        {
            try
            {
                Console.Error.WriteLine(line);
            }
            catch (IOException)
            {
                // No console is attached in the desktop build; the file is the record.
            }
        }
    }

    /// <summary>Clears the configured path. Used by tests so one log file cannot leak into another.</summary>
    internal static void Reset()
    {
        lock (Gate)
        {
            _filePath = null;
            _echoToStderr = false;
        }
    }

    private static void Append(string path, string line)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            lock (Gate)
            {
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The log is a diagnostic aid, never a reason to fail or crash.
        }
    }

    private static string Format(Exception exception)
    {
        var builder = new StringBuilder();
        var current = exception;
        var depth = 0;

        while (current is not null && depth < 8)
        {
            if (depth > 0)
            {
                builder.AppendLine(" ---> ");
            }

            builder.Append(current.GetType().FullName);
            builder.Append(": ");
            builder.AppendLine(current.Message);

            if (!string.IsNullOrWhiteSpace(current.StackTrace))
            {
                builder.AppendLine(current.StackTrace);
            }

            current = current.InnerException;
            depth++;
        }

        return builder.ToString().TrimEnd();
    }

    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            Error("unhandled", exception);
        }
        else
        {
            Write("unhandled", "The process terminated with a non-exception failure.");
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Error("unobserved-task", e.Exception);

        // The exception was already surfaced through logging; observing it prevents the
        // default termination policy from closing the application.
        e.SetObserved();
    }
}
