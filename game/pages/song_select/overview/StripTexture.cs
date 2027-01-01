using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Pages;

// One small, immutable RGBA atlas per open sheet. Drawing or moving the
// selection afterwards only needs one source rectangle per column.
public partial class StripTexture : RefCounted
{
    private const int Pitch = 6;
    public ImageTexture Make(byte[] cells, int columns, int rows, int lanes)
    {
        int width = columns * lanes * Pitch;
        byte[] pixels = new byte[width * rows * 4];
        for (int n = 0; n < cells.Length; n++)
        {
            byte kind = cells[n];
            if (kind == 0) continue;
            int time = n / lanes;
            int x = ((time / rows) * lanes + n % lanes) * Pitch;
            int y = rows - 1 - time % rows;
            uint ink = kind switch
            {
                ChartOverview.Body => 0x69969fff,
                ChartOverview.End => 0x88ebdcff,
                ChartOverview.Mine => 0xff648cff,
                ChartOverview.Lift => 0xffd784ff,
                _ => 0xf4f5ffff
            };
            int inset = kind == ChartOverview.Body ? 1 : 0;
            for (int dx = inset; dx < Pitch - 1 - inset; ++dx)
            {
                int offset = ((y * width) + x + dx) * 4;
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(pixels.AsSpan(offset, 4), ink);
                // Leave the neighbouring cell's head intact on very dense rows.
                if (kind != ChartOverview.Body && y + 1 < rows && cells[n - lanes] <= ChartOverview.Body)
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(pixels.AsSpan(offset + width * 4, 4), ink);
            }
        }
        using var image = Image.CreateFromData(width, rows, false, Image.Format.Rgba8, pixels);
        return ImageTexture.CreateFromImage(image);
    }
}
