// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

static class MarkGeometry
{
    public static RectangleF Bounds(Mark m)
    {
        float l = float.MaxValue, t = l, r = float.MinValue, b = r;
        foreach (Node p in m.points)
        {
            if (m.tool == Tool.Bucket)
            {
                l = Math.Min(l, p.x);
                t = Math.Min(t, p.y);
                r = Math.Max(r, p.x + p.w);
                b = Math.Max(b, p.y + 1);
            }
            else
            {
                float radius = p.w * .5f;
                l = Math.Min(l, p.x - radius);
                t = Math.Min(t, p.y - radius);
                r = Math.Max(r, p.x + radius);
                b = Math.Max(b, p.y + radius);
            }
        }

        if (m.tool == Tool.Arrow)
        {
            PointF left, right;
            Arrow(m, out left, out right);
            float radius = m.points[0].w / 2;
            l = Math.Min(l, Math.Min(left.X, right.X) - radius);
            r = Math.Max(r, Math.Max(left.X, right.X) + radius);
            t = Math.Min(t, Math.Min(left.Y, right.Y) - radius);
            b = Math.Max(b, Math.Max(left.Y, right.Y) + radius);
        }

        return RectangleF.FromLTRB(l, t, r, b);
    }

    public static void Arrow(Mark m, out PointF left, out PointF right)
    {
        Node a = m.points[0], b = m.points[m.points.Count - 1];
        double dx = b.x - a.x, dy = b.y - a.y, angle = Math.Atan2(dy, dx), len = Math.Min(Math.Sqrt(dx * dx + dy * dy) * .45, Math.Max(25, (a.w + b.w) * 2));
        left = new PointF(b.x - (float)(Math.Cos(angle + .48) * len), b.y - (float)(Math.Sin(angle + .48) * len));
        right = new PointF(b.x - (float)(Math.Cos(angle - .48) * len), b.y - (float)(Math.Sin(angle - .48) * len));
    }

    static float Segment(PointF p, PointF a, PointF b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y, len = dx * dx + dy * dy;
        float f = len < .0001f ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len));
        float x = p.X - a.X - f * dx, y = p.Y - a.Y - f * dy;
        return (float)Math.Sqrt(x * x + y * y);
    }

    public static float Distance(Mark m, PointF p)
    {
        var pts = m.points;
        if (pts.Count == 0)
            return float.MaxValue;
        if (m.tool == Tool.Bucket)
        {
            int y = (int)Math.Floor(p.Y);
            foreach (var n in pts)
            {
                if (n.y > y)
                    break;
                if (n.y == y && p.X >= n.x && p.X < n.x + n.w)
                    return 0;
            }

            return float.MaxValue;
        }

        Node a = pts[0], b = pts[pts.Count - 1];
        float rad = (a.w + b.w) * .25f;
        if (m.tool == Tool.Box || m.tool == Tool.Oval)
        {
            float rx = Math.Abs(b.x - a.x) * .5f, ry = Math.Abs(b.y - a.y) * .5f, dx = Math.Abs(p.X - (a.x + b.x) * .5f), dy = Math.Abs(p.Y - (a.y + b.y) * .5f);
            if (rx < .01 || ry < .01)
                return Segment(p, a.P, b.P) - rad;
            if (m.tool == Tool.Box)
            {
                float q = dx - rx, v = dy - ry;
                if (q <= 0 && v <= 0)
                    return -Math.Max(q, v) - rad;
                return (float)Math.Sqrt(Math.Max(q, 0) * Math.Max(q, 0) + Math.Max(v, 0) * Math.Max(v, 0)) - rad;
            }

            double angle = Math.Atan2(dy * rx, dx * ry);
            for (int i = 0; i < 5; i++)
            {
                double cos = Math.Cos(angle), sin = Math.Sin(angle);
                double eq = (ry * ry - rx * rx) * sin * cos + dx * rx * sin - dy * ry * cos;
                double deriv = (ry * ry - rx * rx) * (cos * cos - sin * sin) + dx * rx * cos + dy * ry * sin;
                if (Math.Abs(deriv) < .001)
                    break;
                angle = Math.Max(0, Math.Min(Math.PI / 2, angle - eq / deriv));
            }

            double qx = rx * Math.Cos(angle) - dx, qy = ry * Math.Sin(angle) - dy;
            return (float)Math.Sqrt(qx * qx + qy * qy) - rad;
        }

        if (m.tool == Tool.Line)
            return Segment(p, a.P, b.P) - rad;
        if (m.tool == Tool.Arrow)
        {
            PointF u, v;
            Arrow(m, out u, out v);
            return Math.Min(Segment(p, a.P, b.P), Math.Min(Segment(p, u, b.P), Segment(p, v, b.P))) - rad;
        }

        float best = Segment(p, a.P, a.P) - a.w / 2;
        for (int k = 1; k < pts.Count; k++)
        {
            Node u = pts[k - 1], v = pts[k];
            best = Math.Min(best, Segment(p, u.P, v.P) - (u.w + v.w) * .25f);
            if (best <= 0)
                return 0;
        }

        return best;
    }

    public static Mark Shift(Mark m, int x, int y)
    {
        var copy = new Mark
        {
            tool = m.tool,
            ink = m.ink,
            width = m.width,
            points = new List<Node>(m.points.Count)
        };
        if (m.original != null)
        {
            copy.original = m.original;
            copy.pose = m.pose;
            copy.pose.x += x;
            copy.pose.y += y;
        }

        foreach (Node n in m.points)
            copy.points.Add(new Node(n.x + x, n.y + y, n.w));
        return copy;
    }
}

partial class Studio
{
    public bool picking;
    public int moveMode, filter;
    public bool extend;
    public readonly HashSet<int> selected = new HashSet<int>();
    Shot owner;
    int ownerVersion;
    public int SelectionCount
    {
        get
        {
            ValidateSelection();
            return selected.Count;
        }
    }

    public void ValidateSelection()
    {
        if (owner != reel.Current || ownerVersion != reel.Current.version)
        {
            selected.Clear();
            owner = reel.Current;
            ownerVersion = owner.version;
        }
    }

    public void Deselect()
    {
        selected.Clear();
        owner = null;
        pad.Invalidate();
        Invalidate();
    }

    void SelectTool()
    {
        if (pad.Busy)
            return;
        EndEdit();
        Stop(false);
        pad.ClosePalette();
        showSettings = false;
        notice = "";
        hand = false;
        picking = true;
        pad.Cursor = Cursors.Default;
        ValidateSelection();
        Invalidate();
        pad.Invalidate();
    }

    public bool Accept(Mark m)
    {
        if (m.tool == Tool.Rubber)
            return filter == 0;
        return filter == 0 || (filter == 1 ? m.tool != Tool.Bucket : m.tool == Tool.Bucket);
    }

    public RectangleF GroupBounds()
    {
        ValidateSelection();
        RectangleF box = RectangleF.Empty;
        foreach (int i in selected)
        {
            var b = MarkGeometry.Bounds(reel.Current.marks[i]);
            box = box.IsEmpty ? b : RectangleF.Union(box, b);
        }

        return box;
    }

    public void LimitDelta(RectangleF b, ref int dx, ref int dy)
    {
        int minX = Math.Min(0, (int)Math.Ceiling(-b.Left)), minY = Math.Min(0, (int)Math.Ceiling(-b.Top));
        int maxX = Math.Max(0, (int)Math.Floor(reel.W - b.Right)), maxY = Math.Max(0, (int)Math.Floor(reel.H - b.Bottom));
        dx = Math.Min(maxX, Math.Max(minX, dx));
        dy = Math.Min(maxY, Math.Max(minY, dy));
    }

    public void MoveBy(int dx, int dy)
    {
        if (SelectionCount == 0)
            return;
        LimitDelta(GroupBounds(), ref dx, ref dy);
        if (dx == 0 && dy == 0)
            return;
        History();
        var list = reel.Current.marks;
        foreach (int i in selected)
            list[i] = MarkGeometry.Shift(list[i], dx, dy);
        reel.Current.version++;
        ownerVersion = reel.Current.version;
        pad.ForgetTint();
        Dirty();
        RefreshShot();
        pad.Rebuild();
    }

    void SelectAllMarks()
    {
        ValidateSelection();
        selected.Clear();
        var marks = reel.Current.marks;
        for (int i = 0; i < marks.Count; i++)
            if (Accept(marks[i]))
                selected.Add(i);
        Invalidate();
        pad.Invalidate();
    }
}
