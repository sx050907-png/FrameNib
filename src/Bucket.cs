// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;

static class Bucket
{
    // Solid colour lives under the pen strokes. Only the eraser affects both passes.
    public static Bitmap Layer(Shot s, int w, int h, int full, float zoom, float ox, float oy, bool lines)
    {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(lines ? Color.Transparent : Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(w * zoom / full, w * zoom / full);
            foreach (Mark m in s.marks)
            {
                if (m.tool == Tool.Bucket)
                {
                    if (!lines)
                        Draw(g, m);
                    continue;
                }

                if (m.tool == Tool.Rubber)
                {
                    if (lines)
                        g.CompositingMode = CompositingMode.SourceCopy;
                    m.Paint(g);
                    if (lines)
                        g.CompositingMode = CompositingMode.SourceOver;
                }
                else if (lines)
                    m.Paint(g);
            }
        }

        return b;
    }

    public static Bitmap Composite(Shot s, int w, int h, int full, float zoom, float ox, float oy)
    {
        Bitmap back = Layer(s, w, h, full, zoom, ox, oy, false);
        using (Graphics g = Graphics.FromImage(back))
        {
            if (s.marks.Any(m => m.tool == Tool.Rubber))
            {
                using (Bitmap lines = Layer(s, w, h, full, zoom, ox, oy, true))
                    g.DrawImageUnscaled(lines, 0, 0);
            }
            else
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(w * zoom / full, w * zoom / full);
                foreach (Mark m in s.marks)
                    if (m.tool != Tool.Bucket)
                        m.Paint(g);
            }
        }

        return back;
    }

    public static void Draw(Graphics g, Mark m)
    {
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.None;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        // Merge identical consecutive strips, including a whole blank sheet.
        using (Brush brush = new SolidBrush(Color.FromArgb(m.ink)))
        {
            int i = 0;
            while (i < m.points.Count)
            {
                Node n = m.points[i++];
                int count = 1;
                while (i < m.points.Count)
                {
                    Node next = m.points[i];
                    if (next.x != n.x || next.w != n.w || next.y != n.y + count)
                        break;
                    count++;
                    i++;
                }

                g.FillRectangle(brush, n.x, n.y, n.w, count);
            }
        }

        g.Restore(st);
    }

    public static void Read(Bitmap b, int[] data)
    {
        BitmapData raw = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            if (raw.Stride == b.Width * 4)
                Marshal.Copy(raw.Scan0, data, 0, data.Length);
            else
                for (int y = 0; y < b.Height; y++)
                    Marshal.Copy(IntPtr.Add(raw.Scan0, y * raw.Stride), data, y * b.Width, b.Width);
        }
        finally
        {
            b.UnlockBits(raw);
        }
    }

    static void Neighbours(byte[] state, int w, int h, int index, Stack<int> pending, int left, int right, int step)
    {
        int from = left + step, to = right + step;
        if (from < 0 || to >= state.Length)
            return;
        bool continuous = false;
        for (int p = from; p <= to; p++)
        {
            if (state[p] == 1)
            {
                if (!continuous)
                    pending.Push(p);
                continuous = true;
            }
            else
                continuous = false;
        }
    }

    // Non-recursive four-connected scanline fill. 0 other colour, 1 open, 2 ink, 3 filled.
    static void Flood(byte[] state, int w, int h, int seed)
    {
        Stack<int> pending = new Stack<int>();
        pending.Push(seed);
        while (pending.Count > 0)
        {
            int p = pending.Pop();
            if (state[p] != 1)
                continue;
            int row = p / w * w, left = p, right = p;
            while (left > row && state[left - 1] == 1)
                left--;
            while (right + 1 < row + w && state[right + 1] == 1)
                right++;
            for (int k = left; k <= right; k++)
                state[k] = 3;
            Neighbours(state, w, h, p, pending, left, right, w);
            Neighbours(state, w, h, p, pending, left, right, -w);
        }
    }

    static bool Adjacent(byte[] a, int i, int x, int w, byte from, byte to)
    {
        if (x > 0 && a[i - 1] >= from && a[i - 1] <= to)
            return true;
        if (x + 1 < w && a[i + 1] >= from && a[i + 1] <= to)
            return true;
        if (i >= w && a[i - w] >= from && a[i - w] <= to)
            return true;
        return i + w < a.Length && a[i + w] >= from && a[i + w] <= to;
    }

    public static Mark Region(Reel r, int x, int y, int ink, int radius, int tolerance, bool local, out string hint)
    {
        hint = "";
        int w = r.W, h = r.H, len = checked(w * h);
        if (x < 0 || y < 0 || x >= w || y >= h)
            return null;
        int seed = y * w + x;
        var colors = new int[len];
        var a = new byte[len];
        using (Bitmap picture = Layer(r.Current, w, h, w, 1, 0, 0, true))
            Read(picture, colors);
        if (((uint)colors[seed] >> 24) >= 18)
        {
            hint = "请点在线条围住的区域内";
            return null;
        }

        for (int k = 0; k < len; k++)
            a[k] = (byte)(((uint)colors[k] >> 24) >= 18 ? 2 : 1);
        using (Bitmap bg = Layer(r.Current, w, h, w, 1, 0, 0, false))
            Read(bg, colors);
        int source = colors[seed];
        if ((uint)ink >> 24 == 0)
        {
            hint = "不透明度为零";
            return null;
        }

        if ((source & 0xffffff) == (ink & 0xffffff) && tolerance == 0)
            return null;
        int sr = (source >> 16) & 255, sg = (source >> 8) & 255, sb = source & 255;
        for (int k = 0; k < len; k++)
            if (a[k] == 1 && colors[k] != source)
            {
                int b = colors[k];
                if (tolerance == 0 || Math.Abs(((b >> 16) & 255) - sr) > tolerance || Math.Abs(((b >> 8) & 255) - sg) > tolerance || Math.Abs((b & 255) - sb) > tolerance)
                    a[k] = 0;
            }

        // Optional gap protection widens the ink barrier only for the flood operation.
        radius = local ? Math.Min(Math.Max(radius, 0), 3) : 0;
        for (int pass = 0; pass < radius; pass++)
        {
            byte prev = pass == 0 ? (byte)2 : (byte)(9 + pass);
            for (int k = 0; k < len; k++)
                if (a[k] == 1 && Adjacent(a, k, k % w, w, prev, prev))
                    a[k] = (byte)(10 + pass);
        }

        if (a[seed] != 1)
        {
            hint = "靠边太近，请点在中间或减小补缝";
            return null;
        }

        if (local)
            Flood(a, w, h, seed);
        else
            for (int k = 0; k < len; k++)
                if (a[k] == 1)
                    a[k] = 3;
        for (int pass = 0; pass < radius; pass++)
        {
            for (int k = 0; k < len; k++)
                if (a[k] >= 10 && Adjacent(a, k, k % w, w, 3, (byte)(3 + pass)))
                    a[k] = (byte)(4 + pass);
        }

        Mark result = new Mark
        {
            tool = Tool.Bucket,
            ink = ink,
            width = 1
        };
        for (int row = 0; row < h; row++)
        {
            int begin = -1;
            for (int col = 0, i = row * w; col < w; col++, i++)
            {
                // One pixel under the contour prevents a white seam at antialiased edges.
                bool yes = (a[i] >= 3 && a[i] < 10) || (a[i] == 2 && Adjacent(a, i, col, w, 3, 6));
                if (yes)
                {
                    if (begin < 0)
                        begin = col;
                }
                else if (begin >= 0)
                {
                    result.points.Add(new Node(begin, row, col - begin));
                    begin = -1;
                }
            }

            if (begin >= 0)
                result.points.Add(new Node(begin, row, w - begin));
        }

        return result;
    }
}

partial class Studio
{
    int gapRadius = 0;
    void SetGap(int radius)
    {
        gapRadius = Math.Max(0, Math.Min(3, radius));
        Invalidate();
    }

    public void FillAt(int x, int y, int ink)
    {
        string hint;
        Mark m = Bucket.Region(reel, x, y, PaintInk(ink), gapRadius, tolerance, connectedFill, out hint);
        if (m == null)
        {
            if (hint != "")
                Say(hint);
            return;
        }

        History();
        reel.Current.marks.Add(m);
        reel.Current.version++;
        Dirty();
        DropThumb(reel.Current);
        pad.Rebuild();
        Invalidate();
    }
}
