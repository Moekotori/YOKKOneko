using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Play;

// A lane remains an instrument between scored notes. Search the already
// arranged lane so mirror, random, practice and replay all use the same notes.
internal static class BmsKeySound
{
    public static int Layer(ReadOnlySpan<Note> notes, double at, KeyChange? hidden)
    {
        if (notes.IsEmpty) return hidden?.Layer ?? 0;
        int left = 0, right = notes.Length;
        while (left < right)
        {
            int mid = left + (right - left) / 2;
            if (notes[mid].StartMs <= at) left = mid + 1;
            else right = mid;
        }
        ref readonly var note = ref notes[Math.Max(0, left - 1)];
        if (hidden is { } key && (left == 0 || key.At > note.StartMs)) return key.Layer;
        // Never retrigger a sustained stem on re-grip, or play WAV00 as a key.
        if (note.Kind != NoteKind.Normal || note.Sample.Muted || left > 0 && note.IsHold) return 0;
        return note.Sample.Layer;
    }
}
