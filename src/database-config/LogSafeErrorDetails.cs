using System.Diagnostics;

namespace Downs.Database.Config;

/// <summary>
/// Describes an error without its message, which can hold a server name, an address or an ID.
/// The logs are public.
/// </summary>
internal static class LogSafeErrorDetails
{
    /// <summary>The error's type, then the type of each error inside it.</summary>
    public static string ListTypes(Exception exception) =>
        string.Join(" > ", WithInnerExceptions(exception).Select(error => error.GetType().Name));

    /// <summary>The first line of our own code in the stack trace, as "File.cs:12".</summary>
    public static string FindSourceLine(Exception exception)
    {
        // Libraries come without the debug files that name a source file
        var frame = new StackTrace(exception, fNeedFileInfo: true)
            .GetFrames()
            .FirstOrDefault(frame => frame.GetFileName() is not null);
        return frame is null
            ? "unknown line"
            : $"{Path.GetFileName(frame.GetFileName())}:{frame.GetFileLineNumber()}";
    }

    public static IEnumerable<Exception> WithInnerExceptions(Exception exception)
    {
        for (var error = exception; error is not null; error = error.InnerException)
        {
            yield return error;
        }
    }
}
