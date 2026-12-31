// SPDX-License-Identifier: GPL-3.0-only
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

class IconBuilder
{
    static void Main(string[] args)
    {
        int[] sizes =
        {
            16,
            24,
            32,
            48,
            64,
            128,
            256
        };
        var frames = new List<byte[]>();
        foreach (int n in sizes)
            using (var img = new Bitmap(n, n, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(img))
            using (var buf = new MemoryStream())
            {
                Brand.Draw(g, 0, 0, n);
                img.Save(buf, ImageFormat.Png);
                frames.Add(buf.ToArray());
            }

        using (var b = new BinaryWriter(File.Create(args[0])))
        {
            b.Write((ushort)0);
            b.Write((ushort)1);
            b.Write((ushort)sizes.Length);
            int pos = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                b.Write((byte)sizes[i]);
                b.Write((byte)sizes[i]);
                b.Write((ushort)0);
                b.Write((ushort)1);
                b.Write((ushort)32);
                b.Write(frames[i].Length);
                b.Write(pos);
                pos += frames[i].Length;
            }

            foreach (var data in frames)
                b.Write(data);
        }
    }
}
