// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

// Document-space similarity. The linear part is [a -b; b a].
struct PenMap
{
    public double a, b, x, y;
    public double Size
    {
        get
        {
            return Math.Sqrt(a * a + b * b);
        }
    }

    public static PenMap Pivot(PointF origin, double size, double angle)
    {
        double c = Math.Cos(angle) * size, s = Math.Sin(angle) * size;
        if (Math.Abs(c) < 1e-12)
            c = 0;
        if (Math.Abs(s) < 1e-12)
            s = 0;
        return new PenMap
        {
            a = c,
            b = s,
            x = origin.X * (1 - c) + origin.Y * s,
            y = origin.Y * (1 - c) - origin.X * s
        };
    }

    public PointF Apply(double u, double v)
    {
        return new PointF((float)(a * u - b * v + x), (float)(b * u + a * v + y));
    }

    public PointF Apply(PointF q)
    {
        return Apply(q.X, q.Y);
    }

    public PenMap Then(PenMap next)
    {
        return new PenMap
        {
            a = next.a * a - next.b * b,
            b = next.b * a + next.a * b,
            x = next.a * x - next.b * y + next.x,
            y = next.b * x + next.a * y + next.y
        };
    }

    public RectangleF Bounds(RectangleF r)
    {
        PointF center = Apply(r.Left + .5 * r.Width, r.Top + .5 * r.Height);
        float w = (float)(Math.Abs(a) * r.Width + Math.Abs(b) * r.Height);
        float h = (float)(Math.Abs(b) * r.Width + Math.Abs(a) * r.Height);
        return new RectangleF(center.X - w / 2, center.Y - h / 2, w, h);
    }
}

// Keep the source of repeated adjustments for this session. Only ordinary editable
// strokes and horizontal paint runs are written to disk, as in previous releases.
static class InkTransform
{
    public static Mark Make(Mark input, PenMap map, int w, int h)
    {
        Mark src = input.original ?? input;
        if (input.original != null)
            map = input.pose.Then(map);
        float ratio = (float)map.Size;
        var output = new Mark
        {
            ink = src.ink,
            width = src.width * ratio,
            tool = src.tool,
            original = src,
            pose = map
        };
        if (src.tool == Tool.Bucket)
        {
            PaintRuns(src, output, map, w, h);
            return output;
        }

        var points = src.points;
        Node first = points[0], last = points[points.Count - 1];
        float weight = (first.w + last.w) * .5f;
        // Axis-aligned primitives can retain their two native endpoints after quarter turns.
        if ((src.tool == Tool.Oval || src.tool == Tool.Box) && Math.Abs(map.a) > 1e-8 && Math.Abs(map.b) > 1e-8)
        {
            points = new List<Node>();
            float dx = last.x - first.x, dy = last.y - first.y;
            if (Math.Abs(dx) < .1f || Math.Abs(dy) < .1f)
            {
                points.Add(new Node(first.x, first.y, weight));
                points.Add(new Node(last.x, last.y, weight));
            }
            else if (src.tool == Tool.Box)
            {
                points.Add(new Node(first.x, first.y, weight));
                points.Add(new Node(last.x, first.y, weight));
                points.Add(new Node(last.x, last.y, weight));
                points.Add(new Node(first.x, last.y, weight));
                points.Add(points[0]);
            }
            else
            {
                int count = Math.Max(40, (int)Math.Ceiling(5 * Math.Sqrt(ratio * Math.Max(Math.Abs(dx), Math.Abs(dy)))));
                for (int i = 0; i < count; i++)
                {
                    double t = 2 * Math.PI * i / count;
                    points.Add(new Node(first.x + dx * .5f * (1 + (float)Math.Cos(t)), first.y + dy * .5f * (1 + (float)Math.Sin(t)), weight));
                }

                points.Add(points[0]);
            }

            output.tool = Tool.Brush;
        }
        else if (src.tool == Tool.Arrow && Math.Abs(ratio - 1) > .00001 && weight < 6.25f / Math.Min(1, ratio))
        {
            // The native arrowhead has a 25 px minimum. Scale the complete outline instead.
            PointF left, right;
            MarkGeometry.Arrow(src, out left, out right);
            points = new List<Node>();
            foreach (PointF p in new[]
            {
                first.P,
                last.P,
                left,
                last.P,
                right
            }

            )
                points.Add(new Node(p.X, p.Y, weight));
            output.tool = Tool.Brush;
        }

        output.points.Capacity = points.Count;
        foreach (Node p in points)
        {
            PointF pos = map.Apply(p.x, p.y);
            output.points.Add(new Node(pos.X, pos.Y, Math.Max(.01f, Math.Min(999f, p.w * ratio))));
        }

        return output;
    }

    static void PaintRuns(Mark src, Mark output, PenMap map, int width, int height)
    {
        // Inverse sample the original coverage, not the screen preview. A destination
        // pixel is emitted only once so semi-transparent marker strokes stay even.
        RectangleF bounds = MarkGeometry.Bounds(src), dest = map.Bounds(bounds);
        int l = Math.Max(0, (int)Math.Floor(dest.Left)), r = Math.Min(width, (int)Math.Ceiling(dest.Right));
        int t = Math.Max(0, (int)Math.Floor(dest.Top)), b = Math.Min(height, (int)Math.Ceiling(dest.Bottom));
        int ox = (int)bounds.Left, oy = (int)bounds.Top;
        int sw = (int)Math.Ceiling(bounds.Right) - ox, sh = (int)Math.Ceiling(bounds.Bottom) - oy;
        byte[] mask = new byte[sw * sh];
        foreach (Node run in src.points)
        {
            int start = ((int)run.y - oy) * sw + (int)run.x - ox;
            for (int i = start; i < start + (int)run.w; i++)
                mask[i] = 1;
        }

        double det = map.a * map.a + map.b * map.b, ax = map.a / det, ay = -map.b / det;
        for (int row = t; row < b; row++)
        {
            double dx = l + .5 - map.x, dy = row + .5 - map.y;
            double u = dx * ax - dy * ay - ox, v = dx * ay + dy * ax - oy;
            int start = -1;
            for (int col = l; col < r; col++, u += ax, v += ay)
            {
                if (u >= 0 && u < sw && v >= 0 && v < sh && mask[(int)v * sw + (int)u] != 0)
                {
                    if (start < 0)
                        start = col;
                }
                else if (start >= 0)
                {
                    output.points.Add(new Node(start, row, col - start));
                    start = -1;
                }
            }

            if (start >= 0)
                output.points.Add(new Node(start, row, r - start));
        }

        if (output.points.Count == 0)
        {
            // Preserve a tiny isolated dab even when it falls between pixel centres.
            Node dot = src.points[src.points.Count / 2];
            PointF p = map.Apply(dot.x + dot.w * .5, dot.y + .5);
            output.points.Add(new Node(Math.Max(0, Math.Min(width - 1, (int)p.X)), Math.Max(0, Math.Min(height - 1, (int)p.Y)), 1));
        }
    }
}

partial class Studio
{
    public void TransformSelected(PenMap map)
    {
        if (!picking || playing || SelectionCount == 0)
            return;
        var list = reel.Current.marks;
        var result = selected.ToDictionary(i => i, i => InkTransform.Make(list[i], map, reel.W, reel.H));
        History();
        foreach (var item in result)
            list[item.Key] = item.Value;
        reel.Current.version++;
        ownerVersion = reel.Current.version;
        pad.ForgetTint();
        Dirty();
        RefreshShot();
        pad.Rebuild();
    }
}
