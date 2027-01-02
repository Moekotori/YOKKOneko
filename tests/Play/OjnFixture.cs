using System.Text;

internal static class OjnFixture
{
    public static byte[] Chart()
    {
        using var file = new MemoryStream();
        using var w = new BinaryWriter(file);
        file.SetLength(300);
        file.Position = 4;
        w.Write("ojn\0"u8);
        file.Position = 16;
        w.Write(125f); // Actual BPM comes from the first package.
        w.Write((short)4); w.Write((short)9); w.Write((short)17);
        file.Position = 108;
        w.Write(CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetBytes("테스트"));
        file.Position = 236;
        w.Write("kit.ojm"u8);
        file.Position = 300;
        for (int i = 0; i < 3; i++)
        {
            int start = (int)file.Length;
            file.Position = 284 + 4 * i;
            w.Write(start);
            file.Position = 64 + 4 * i;
            w.Write(7);
            file.Position = start;
            Row(1, 5, 3 << 24 | 1);
            Row(0, 5, 0, 2 << 24 | 1 << 23 | 1, 0, 0);
            Row(0, (short)(2 + i), 0, 1, 0, 0, 0, 0, 0, 0);
            Row(2, 8, 1);
            Row(0, 9, 2);
            Row(1, 0, BitConverter.SingleToInt32Bits(.5f));
            Row(0, 1, BitConverter.SingleToInt32Bits(120f), BitConverter.SingleToInt32Bits(240f));
        }
        int offset = (int)file.Length;
        byte[] image = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        file.Position = 268;
        w.Write(image.Length);
        file.Position = 296;
        w.Write(offset);
        file.Position = offset;
        w.Write(image);
        return file.ToArray();

        void Row(int measure, short lane, params int[] values)
        {
            w.Write(measure); w.Write(lane); w.Write((short)values.Length);
            foreach (int value in values) w.Write(value);
        }
    }

    public static byte[] Bank()
    {
        using var file = new MemoryStream();
        using var w = new BinaryWriter(file);
        const int end = 20 + 2 * (56 + 1600);
        w.Write("OJM\0"u8); w.Write((short)2); w.Write((short)0);
        w.Write(20); w.Write(end); w.Write(end);
        for (int i = 0; i < 2; i++)
        {
            w.Write(new byte[32]);
            w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(16000);
            w.Write((short)2); w.Write((short)16); w.Write(0); w.Write(1600);
            w.Write(new byte[1600]);
        }
        return file.ToArray();
    }
}
