using System.Buffers;
using System.Text;
using System.Text.Json;

namespace YokkoNeko.Core;

/// <summary>
/// A locale-independent reason for string-only exception and report fields.
/// Simple reasons are just keys. Keep arguments separate even if a filename
/// contains quotes, a separator, or text that happens to be a translation key.
/// </summary>
public static class Issue
{
    // ArgumentException can append a translated parameter name. Never pass
    // this OS-specific suffix on as part of the translation key or its data.
    public static string? FromMessage(string message)
    {
        if (message.StartsWith("issue.", StringComparison.Ordinal))
        {
            int end = 6;
            while (end < message.Length && (char.IsAsciiLetterOrDigit(message[end]) || message[end] is '.' or '_'))
                end++;
            return message[..end];
        }
        if (message.StartsWith("[\"issue.", StringComparison.Ordinal) && message.LastIndexOf(']') is > 0 and var last)
            return message[..(last + 1)];
        return null;
    }

    public static string With(string key, params string?[] arguments)
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartArray();
            writer.WriteStringValue(key);
            foreach (var value in arguments) writer.WriteStringValue(value ?? "");
            writer.WriteEndArray();
        }
        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }
}
