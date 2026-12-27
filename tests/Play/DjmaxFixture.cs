using System.Text;

// Synthetic events with one sustained note spanning the tempo change.
internal static class DjmaxFixture
{
    internal static byte[] Make(int buttons, bool respect = false, bool sides = false, bool extended = false,
        bool samples = true)
    {
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        const ushort tracks = 15;
        ushort files = samples ? (ushort)2 : (ushort)0;
        if (respect) writer.Write(0L);
        else
        {
            writer.Write("PTFF"u8);
            writer.Write((ushort)(extended ? 1 : 0));
            writer.Write((ushort)192);
            writer.Write(120f);
            writer.Write(tracks);
            writer.Write(192);
            writer.Write(1.5f);
            writer.Write(files);
        }
        bool wide = respect || extended;
        int noteId = wide ? 333 : 3;
        void Instrument(int id, string name)
        {
            if (wide) writer.Write((ushort)id);
            else writer.Write((byte)id);
            writer.Write((byte)0);
            if (extended) writer.Write((byte)0);
            var buffer = new byte[64];
            Encoding.ASCII.GetBytes(name, buffer);
            writer.Write(buffer);
        }
        if (samples)
        {
            Instrument(1, "backing.wav");
            Instrument(noteId, "hit.ogg");
        }
        for (int track = 0; track < tracks; track++)
        {
            int standard = respect ? Math.Min(buttons, 6) : 5;
            bool key = track >= 3 && track < 3 + standard ||
                track is 10 or 11 && buttons is 7 or 8 || sides && track is 2 or 9;
            bool eventHere = track is 0 or 14 || key;
            if (!respect) writer.Write("EZTR"u8);
            writer.Write(new byte[66]);
            writer.Write(192);
            writer.Write(eventHere ? (respect ? 1 : extended ? 16 : 11) : 0);
            if (extended) writer.Write((ushort)0);
            if (!eventHere) continue;
            writer.Write(track switch { 0 => 96, 14 => 24, 5 => 48, _ => 144 });
            writer.Write((byte)(track == 0 ? 3 : 1));
            if (extended) writer.Write(new byte[3]);
            if (track == 0)
            {
                writer.Write(240f);
                writer.Write(new byte[wide ? 4 : 2]);
                continue;
            }
            int id = key ? noteId : 1;
            if (wide) writer.Write((ushort)id);
            else writer.Write((byte)id);
            writer.Write((byte)(key ? 64 : 127));
            writer.Write((byte)64);
            writer.Write((byte)0);
            writer.Write((ushort)(track == 5 ? 96 : 6));
            if (wide) writer.Write((byte)0);
        }
        if (respect)
        {
            int offset = (int)file.Position;
            writer.Write(files);
            writer.Write(tracks);
            writer.Write((ushort)192);
            writer.Write(120f);
            writer.Write(192);
            writer.Write(1.5f);
            writer.Write(192);
            writer.Write(0);
            file.Position = 4;
            writer.Write(offset);
        }
        return file.ToArray();
    }
}
