// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The canonical bitmap is independent of the sheet zoom, timeline and guides.
sealed class PaintPlane : IDisposable
{
    public readonly Shot shot;
    public int ver;
    int w, h;
    int[] top, bottom, result;
    byte[] allowed;
    Bitmap view;
    GCHandle handle;
    Queue<int> pending = new Queue<int>();
    int minX, minY, maxX, maxY, x0, y0, x1, y1;
    bool started, hasPrev;
    Node prev;
    int alpha, paint;
    public PaintPlane(Reel r)
    {
        shot = r.Current;
        ver = shot.version;
        w = r.W;
        h = r.H;
        int n = w * h;
        top = new int[n];
        bottom = new int[n];
        result = new int[n];
        allowed = new byte[n];
        using (Bitmap lines = Bucket.Layer(shot, w, h, w, 1, 0, 0, true))
            Bucket.Read(lines, top);
        using (Bitmap bg = Bucket.Layer(shot, w, h, w, 1, 0, 0, false))
            Bucket.Read(bg, bottom);
        for (int i = 0; i < n; i++)
            result[i] = top[i] == 0 ? bottom[i] : Layer(top[i], bottom[i]);
        handle = GCHandle.Alloc(result, GCHandleType.Pinned);
        view = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, handle.AddrOfPinnedObject());
    }

    public void Dispose()
    {
        if (view != null)
            view.Dispose();
        view = null;
        if (handle.IsAllocated)
            handle.Free();
    }

    static int Layer(int fg, int bg)
    {
        int k = 255 - (int)((uint)fg >> 24);
        if (k == 0)
            return fg;
        if (k == 255)
            return bg;
        int r = ((fg >> 16) & 255) + (((bg >> 16) & 255) * k + 127) / 255;
        int g = ((fg >> 8) & 255) + (((bg >> 8) & 255) * k + 127) / 255;
        int b = (fg & 255) + ((bg & 255) * k + 127) / 255;
        return unchecked((int)0xff000000) | (Math.Min(255, r) << 16) | (Math.Min(255, g) << 8) | Math.Min(255, b);
    }

    int Blend(int bg)
    {
        if (alpha == 255)
            return paint;
        int inv = 255 - alpha;
        int r = (((paint >> 16) & 255) * alpha + ((bg >> 16) & 255) * inv + 127) / 255;
        int g = (((paint >> 8) & 255) * alpha + ((bg >> 8) & 255) * inv + 127) / 255;
        int b = ((paint & 255) * alpha + (bg & 255) * inv + 127) / 255;
        return unchecked((int)0xff000000) | (r << 16) | (g << 8) | b;
    }

    public void Begin(int rgb)
    {
        paint = rgb;
        alpha = (int)((uint)rgb >> 24);
        Array.Clear(allowed, 0, allowed.Length);
        pending.Clear();
        minX = x0 = w;
        minY = y0 = h;
        maxX = maxY = x1 = y1 = -1;
        started = hasPrev = false;
    }

    bool Wall(int index)
    {
        return (uint)top[index] >> 24 >= 16;
    }

    void Touch(int idx, int x, int y, bool edge)
    {
        if (allowed[idx] >= 2)
            return;
        allowed[idx] = (byte)(edge ? 3 : 2);
        if (!edge)
            pending.Enqueue(idx);
        int colour = Blend(bottom[idx]);
        result[idx] = top[idx] == 0 ? colour : Layer(top[idx], colour);
        if (x < x0)
            x0 = x;
        if (x > x1)
            x1 = x;
        if (y < y0)
            y0 = y;
        if (y > y1)
            y1 = y;
    }

    void TryReach(int i, int x, int y)
    {
        if (allowed[i] == 1)
            Touch(i, x, y, false);
        else if (allowed[i] == 0 && Wall(i))
            Touch(i, x, y, true);
    }

    void Expand()
    {
        while (pending.Count != 0)
        {
            int i = pending.Dequeue(), y = i / w, x = i - y * w;
            if (x > 0)
                TryReach(i - 1, x - 1, y);
            if (x < w - 1)
                TryReach(i + 1, x + 1, y);
            if (y > 0)
                TryReach(i - w, x, y - 1);
            if (y < h - 1)
                TryReach(i + w, x, y + 1);
        }
    }

    // Only spread through the part of the canvas actually swept by this stroke.
    void Dab(float cx, float cy, float radius)
    {
        radius = Math.Max(.78f, radius);
        int ix = (int)Math.Floor(cx), iy = (int)Math.Floor(cy);
        if (!started)
        {
            if (ix < 0 || ix >= w || iy < 0 || iy >= h || Wall(iy * w + ix))
                return;
            started = true;
            Touch(iy * w + ix, ix, iy, false);
        }

        int ya = Math.Max(0, (int)Math.Ceiling(cy - radius - .5f)), yb = Math.Min(h - 1, (int)Math.Floor(cy + radius - .5f));
        for (int y = ya; y <= yb; y++)
        {
            double dy = y + .5 - cy;
            double dist = Math.Sqrt(Math.Max(0, radius * radius - dy * dy));
            int left = Math.Max(0, (int)Math.Ceiling(cx - dist - .5)), right = Math.Min(w - 1, (int)Math.Floor(cx + dist - .5));
            for (int x = left, i = y * w + x; x <= right; x++, i++)
            {
                if (allowed[i] != 0 || Wall(i))
                    continue;
                allowed[i] = 1;
                if ((x > 0 && allowed[i - 1] == 2) || (x < w - 1 && allowed[i + 1] == 2) || (y > 0 && allowed[i - w] == 2) || (y < h - 1 && allowed[i + w] == 2))
                    Touch(i, x, y, false);
            }
        }

        Expand();
    }

    public void Sweep(Node p, Graphics screen, Graphics paper)
    {
        if (alpha <= 0)
            return;
        if (!hasPrev)
        {
            Dab(p.x, p.y, p.w * .5f);
            prev = p;
            hasPrev = true;
        }
        else
        {
            float dx = p.x - prev.x, dy = p.y - prev.y, dw = p.w - prev.w;
            if (Math.Abs(dx) + Math.Abs(dy) < .25f && Math.Abs(dw) < .3f)
                return;
            int steps = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) / Math.Max(.5, Math.Min(p.w, prev.w) * .19));
            steps = Math.Max(1, Math.Min(steps, 8192));
            for (int j = 1; j <= steps; j++)
            {
                float t = j / (float)steps;
                Dab(prev.x + dx * t, prev.y + dy * t, (prev.w + dw * t) * .5f);
            }

            prev = p;
        }

        if (x1 < x0 || y1 < y0)
            return;
        minX = Math.Min(x0, minX);
        minY = Math.Min(y0, minY);
        maxX = Math.Max(x1, maxX);
        maxY = Math.Max(y1, maxY);
        int x = Math.Max(0, x0 - 2), y = Math.Max(0, y0 - 2);
        var dirty = new Rectangle(x, y, Math.Min(w, x1 + 3) - x, Math.Min(h, y1 + 3) - y);
        if (screen != null)
            DrawPatch(screen, dirty);
        DrawPatch(paper, dirty);
        x0 = w;
        y0 = h;
        x1 = y1 = -1;
    }

    void DrawPatch(Graphics g, Rectangle area)
    {
        GraphicsState saved = g.Save();
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.SmoothingMode = SmoothingMode.None;
        g.DrawImage(view, area, area.X, area.Y, area.Width, area.Height, GraphicsUnit.Pixel);
        g.Restore(saved);
    }

    public Mark Finish()
    {
        if (!started || minX > maxX || alpha == 0)
            return null;
        Mark mark = new Mark
        {
            tool = Tool.Bucket,
            width = 1,
            ink = paint
        };
        for (int y = minY; y <= maxY; y++)
        {
            int from = -1;
            for (int x = minX, i = y * w + x; x <= maxX; x++, i++)
            {
                if (allowed[i] >= 2)
                {
                    if (from < 0)
                        from = x;
                    bottom[i] = Blend(bottom[i]);
                }
                else if (from >= 0)
                {
                    mark.points.Add(new Node(from, y, x - from));
                    from = -1;
                }
            }

            if (from >= 0)
                mark.points.Add(new Node(from, y, maxX + 1 - from));
        }

        return mark.points.Count == 0 ? null : mark;
    }
}

partial class Pad
{
    PaintPlane tint;
    internal void ForgetTint()
    {
        if (tint != null)
            tint.Dispose();
        tint = null;
    }

    internal void PrepareTint()
    {
        var s = app.reel.Current;
        if (tint == null || tint.shot != s || tint.ver != s.version)
        {
            ForgetTint();
            tint = new PaintPlane(app.reel);
        }
    }

    void CommitTint()
    {
        Mark m = tint == null ? null : tint.Finish();
        if (m != null)
        {
            app.History();
            app.reel.Current.marks.Add(m);
            app.reel.Current.version++;
            tint.ver = app.reel.Current.version;
            app.Dirty();
            app.RefreshShot();
        }
        else if (app.paintOpacity > 0)
            app.Say("在线条内侧落笔开始涂色");
        Invalidate();
    }
}
