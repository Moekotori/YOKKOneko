using System.Globalization;

namespace YokkoNeko.Runtime.Play;

public enum ControlKind { Button, Positive, Negative, Note, Controller }

// Port is a model/name plus an occurrence number, never the transient OS device ID.
public readonly record struct DeviceKey(string Port, ControlKind Kind, int Number, int Channel = 0)
{
    private const string Kinds = "B+-NC";
    private static readonly string[] Notes = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
    public bool Midi => Kind is ControlKind.Note or ControlKind.Controller;

    public string Caption => Kind switch
    {
        ControlKind.Button => $"B{Number + 1}",
        ControlKind.Positive => $"A{Number + 1}+",
        ControlKind.Negative => $"A{Number + 1}−",
        ControlKind.Note => $"{Notes[Number % 12]}{Number / 12 - 1} · {Channel + 1}",
        _ => $"CC{Number} · {Channel + 1}"
    };

    public string Token => FormattableString.Invariant($"{Kinds[(int)Kind]}{Number}:{Channel}:{Port}");

    public static bool TryParse(string? token, out DeviceKey key)
    {
        key = default;
        if (token is not { Length: >= 6 and <= 512 }) return false;
        int kind = Kinds.IndexOf(token[0]);
        int first = token.IndexOf(':');
        int last = token.IndexOf(':', first + 1);
        if (kind < 0 || first < 2 || last <= first + 1 || last == token.Length - 1 ||
            !int.TryParse(token.AsSpan(1, first - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ||
            !int.TryParse(token.AsSpan(first + 1, last - first - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int channel))
            return false;
        key = new(token[(last + 1)..], (ControlKind)kind, number, channel);
        return channel <= (key.Midi ? 15 : 0) && number < (key.Kind switch
        {
            ControlKind.Note => 128,
            ControlKind.Controller => 120,
            ControlKind.Button => 256,
            _ => 32
        }) && key.Token == token;
    }
}
