using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using YokkoNeko.Core;

namespace YokkoNeko.Runtime;

/// <summary>Keep system text in diagnostics. Worker threads return a reason, never a chosen language.</summary>
public static class FailureReason
{
    public static Exception Unwrap(Exception error)
    {
        while (error is AggregateException { InnerExceptions.Count: 1 } task)
            error = task.InnerExceptions[0];
        return error;
    }

    public static string Describe(Exception exception)
    {
        var error = Unwrap(exception);
        // A domain error can wrap a parser's less specific inner exception.
        var reason = Issue.FromMessage(error.Message);
        if (error is FileNotFoundException { FileName.Length: > 0 } missing)
            return Issue.With("issue.file", Path.GetFileName(missing.FileName), reason ?? "issue.system.file");
        if (reason != null) return reason;
        if (error.Message is "skins.decode_error" or "edit.file_busy") return error.Message;
        Trace.TraceWarning("{0}: {1}", error.GetType().Name, error.Message);
        var code = $"0x{error.HResult:X8}";
        return error switch
        {
            FileNotFoundException => "issue.system.file",
            DirectoryNotFoundException or DriveNotFoundException => "issue.system.folder",
            UnauthorizedAccessException or System.Security.SecurityException => "issue.system.permission",
            PathTooLongException => "issue.system.path",
            EndOfStreamException => "issue.system.short",
            InvalidDataException => "issue.system.data",
            IOException when (error.HResult & 0xffff) is 32 or 33 => "issue.system.locked",
            IOException when (error.HResult & 0xffff) is 39 or 112 => "issue.system.full",
            IOException => Issue.With("issue.system.io", code),
            JsonException { LineNumber: long line, BytePositionInLine: long column } =>
                Issue.With("issue.system.json", $"{line + 1}", $"{column + 1}"),
            JsonException or FormatException or System.Text.DecoderFallbackException => "issue.system.format",
            ArgumentOutOfRangeException or OverflowException or IndexOutOfRangeException => "issue.system.range",
            ArgumentException => "issue.system.argument",
            DllNotFoundException or EntryPointNotFoundException or BadImageFormatException => "issue.system.library",
            NotSupportedException => "issue.system.unavailable",
            InvalidOperationException => "issue.system.state",
            OutOfMemoryException => "issue.system.memory",
            TimeoutException or TaskCanceledException { InnerException: TimeoutException } => "issue.system.timeout",
            OperationCanceledException => "issue.system.cancelled",
            HttpRequestException { StatusCode: { } status } => Issue.With("issue.system.http", $"{(int)status}"),
            HttpRequestException or SocketException => "issue.system.network",
            System.Security.Cryptography.CryptographicException => "issue.system.verify",
            ExternalException => Issue.With("issue.system.device", code),
            _ => Issue.With("issue.system.unknown", code)
        };
    }
}
