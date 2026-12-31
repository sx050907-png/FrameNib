// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;

partial class Pad
{
    bool editing, dragging, additive, marquee, wasDrag;
    int hit, offX, offY;
    Point pickStart, pickEnd;
    RectangleF initialBox;
    List<Point> loopPath = new List<Point>();
    Bitmap stationary, lifted;
    int previewX, previewY;
    public bool Editing
    {
        get
        {
            return editing;
        }
    }

    PointF ToDoc(Point point)
    {
        return new PointF((point.X - ox) / scale, (point.Y - oy) / scale);
    }

    RectangleF OnScreen(RectangleF b)
    {
        return new RectangleF(b.X * scale + ox, b.Y * scale + oy, b.Width * scale, b.Height * scale);
    }

    RectangleF Outline()
    {
        return Frame(app.GroupBounds());
    }

    int Pick(Point p)
    {
        PointF at = ToDoc(p);
        var marks = app.reel.Current.marks;
        float best = 5.5f * app.Magnification / scale;
        int index = -1, paint = -1;
        for (int j = marks.Count - 1; j >= 0; j--)
        {
            Mark m = marks[j];
            if (m.tool == Tool.Rubber)
            {
                if (MarkGeometry.Distance(m, at) <= 0)
                    break;
                continue;
            }

            if (!app.Accept(m))
                continue;
            if (m.tool == Tool.Bucket)
            {
                if (paint < 0 && MarkGeometry.Distance(m, at) == 0)
                    paint = j;
                continue;
            }

            float d = MarkGeometry.Distance(m, at);
            if (d <= 0)
                return j;
            if (d < best)
            {
                best = d;
                index = j;
            }
        }

        return index >= 0 ? index : paint;
    }

    void SelectInArea()
    {
        RectangleF r = DragBox();
        GraphicsPath lasso = null;
        if (app.moveMode == 2 && loopPath.Count >= 3)
        {
            lasso = new GraphicsPath(FillMode.Alternate);
            lasso.AddPolygon(loopPath.ToArray());
            r = lasso.GetBounds();
        }

        if (!additive)
            app.selected.Clear();
        var marks = app.reel.Current.marks;
        for (int i = 0; i < marks.Count; i++)
        {
            var m = marks[i];
            if (!app.Accept(m))
                continue;
            RectangleF b = OnScreen(MarkGeometry.Bounds(m));
            RectangleF limit = r;
            limit.Inflate(2, 2);
            if (!limit.Contains(b))
                continue;
            if (lasso != null && !Inside(m, lasso))
                continue;
            app.selected.Add(i);
        }

        if (lasso != null)
            lasso.Dispose();
        if (app.selected.Count == 0)
            app.Say("请完整圈住需要移动的笔画");
    }

    bool Inside(Mark m, GraphicsPath loop)
    {
        Func<float, float, bool> has = (x, y) => loop.IsVisible(x * scale + ox, y * scale + oy);
        if (m.tool == Tool.Bucket)
        {
            foreach (var n in m.points)
                if (!has(n.x, n.y) || !has(n.x + n.w - 1, n.y) || !has(n.x + n.w * .5f, n.y))
                    return false;
            return true;
        }

        if (m.tool == Tool.Oval || m.tool == Tool.Box)
        {
            var a = m.points[0];
            var b = m.points[m.points.Count - 1];
            for (int k = 0; k < 64; k++)
            {
                if (m.tool == Tool.Oval)
                {
                    if (!has((a.x + b.x) / 2 + (float)Math.Cos(Math.PI * k / 32) * (b.x - a.x) / 2, (a.y + b.y) / 2 + (float)Math.Sin(Math.PI * k / 32) * (b.y - a.y) / 2))
                        return false;
                }
                else
                {
                    float f = k / 64f, x = a.x + (b.x - a.x) * f, y = a.y + (b.y - a.y) * f;
                    if (!has(x, a.y) || !has(x, b.y) || !has(a.x, y) || !has(b.x, y))
                        return false;
                }
            }

            return true;
        }

        Node prev = m.points[0];
        foreach (Node n in m.points)
        {
            if (!has(n.x, n.y))
                return false;
            int count = (int)(Math.Max(Math.Abs(n.x - prev.x), Math.Abs(n.y - prev.y)) * scale / 4);
            for (int j = 1; j < count; j++)
                if (!has(prev.x + (n.x - prev.x) * j / count, prev.y + (n.y - prev.y) * j / count))
                    return false;
            prev = n;
        }

        return true;
    }

    RectangleF DragBox()
    {
        return RectangleF.FromLTRB(Math.Min(pickStart.X, pickEnd.X), Math.Min(pickStart.Y, pickEnd.Y), Math.Max(pickStart.X, pickEnd.X), Math.Max(pickStart.Y, pickEnd.Y));
    }

    public void BeginPick(Point q, bool pen)
    {
        if (editing)
            CancelPick();
        app.EndEdit();
        app.Focus();
        app.Stop(true);
        app.ValidateSelection();
        pickStart = pickEnd = q;
        editing = true;
        wasDrag = false;
        fromPen = pen;
        offX = offY = 0;
        additive = app.extend || (ModifierKeys & Keys.Shift) == Keys.Shift;
        loopPath.Clear();
        loopPath.Add(q);
        grip = GrabHandle(q);
        if (grip != 0)
        {
            dragging = true;
            marquee = false;
            initialBox = app.GroupBounds();
            StartTransform();
            StopHold();
            if (!pen)
                Capture = true;
            Invalidate();
            return;
        }

        hit = Pick(q);
        bool group = (!additive || app.selected.Contains(hit)) && app.selected.Count > 0 && Outline().Contains(q);
        dragging = group || (!additive && hit >= 0 && app.moveMode == 0);
        marquee = !dragging;
        if (dragging && !group)
        {
            app.selected.Clear();
            app.selected.Add(hit);
        }

        initialBox = app.GroupBounds();
        if (!pen)
            Capture = true;
        BeginHold(q);
        Invalidate();
        app.Invalidate();
    }

    public void PickMove(Point q)
    {
        if (!editing || q == pickEnd)
            return;
        pickEnd = q;
        if (!wasDrag)
        {
            if (Math.Abs(q.X - pickStart.X) + Math.Abs(q.Y - pickStart.Y) < 4 * app.Magnification)
                return;
            wasDrag = true;
            StopHold();
            if (dragging)
                StartPreview();
        }

        if (grip != 0)
        {
            if (grip == Turn)
                TurnGroup(q);
            else
                ResizeGroup(q);
        }
        else if (dragging)
        {
            int dx = (int)Math.Round((q.X - pickStart.X) / scale), dy = (int)Math.Round((q.Y - pickStart.Y) / scale);
            app.LimitDelta(initialBox, ref dx, ref dy);
            if (offX == dx && offY == dy)
                return;
            offX = dx;
            offY = dy;
        }
        else if (app.moveMode == 2)
        {
            Point last = loopPath[loopPath.Count - 1];
            if (Math.Abs(q.X - last.X) + Math.Abs(q.Y - last.Y) >= 2)
                loopPath.Add(q);
        }

        Invalidate();
    }

    public void EndPick(Point p)
    {
        if (!editing)
            return;
        StopHold();
        PickMove(p);
        bool commit = dragging && wasDrag;
        if (!wasDrag && grip == 0)
        {
            if (!additive)
                app.selected.Clear();
            if (hit >= 0 && (!additive || !app.selected.Remove(hit)))
                app.selected.Add(hit);
        }
        else if (marquee)
            SelectInArea();
        editing = dragging = marquee = false;
        if (Capture)
            Capture = false;
        ReleasePreview();
        if (commit)
        {
            if (grip != 0)
                CommitTransform();
            else if (offX == 0 && offY == 0)
                app.Say("已到画面边界，可改选线稿或减小选区");
            else
                app.MoveBy(offX, offY);
        }

        grip = 0;
        offX = offY = 0;
        Invalidate();
        app.Invalidate();
    }

    void ReleasePreview()
    {
        if (stationary != null)
            stationary.Dispose();
        if (lifted != null)
            lifted.Dispose();
        stationary = lifted = null;
    }

    public void CancelPick()
    {
        if (!editing)
            return;
        StopHold();
        editing = dragging = marquee = wasDrag = false;
        grip = 0;
        offX = offY = 0;
        if (Capture)
            Capture = false;
        ReleasePreview();
        Invalidate();
        app.Invalidate();
    }

    void StartPreview()
    {
        ReleasePreview();
        var rest = new Shot();
        var chunk = new List<Mark>();
        var src = app.reel.Current.marks;
        for (int i = 0; i < src.Count; i++)
        {
            if (app.selected.Contains(i))
                chunk.Add(src[i]);
            else
                rest.marks.Add(src[i]);
        }

        stationary = rest.Render(Width, Height, app.reel.W, zoom, ox, oy);
        int l, t, right, bottom;
        float originX, originY;
        if (grip == 0)
        {
            RectangleF b = OnScreen(initialBox);
            b.Inflate(4, 4);
            l = Math.Max(-Width, (int)Math.Floor(b.Left));
            t = Math.Max(-Height, (int)Math.Floor(b.Top));
            right = Math.Min(Width * 2, (int)Math.Ceiling(b.Right));
            bottom = Math.Min(Height * 2, (int)Math.Ceiling(b.Bottom));
            previewScale = scale;
            originX = ox - l;
            originY = oy - t;
        }
        else
        {
            // Keep the full selection in the preview, including parts outside a zoomed viewport.
            previewScale = Math.Min(Math.Max(1, scale), 2304f / Math.Max(initialBox.Width, initialBox.Height));
            l = (int)Math.Floor(initialBox.Left * previewScale) - 4;
            t = (int)Math.Floor(initialBox.Top * previewScale) - 4;
            right = (int)Math.Ceiling(initialBox.Right * previewScale) + 4;
            bottom = (int)Math.Ceiling(initialBox.Bottom * previewScale) + 4;
            originX = -l;
            originY = -t;
        }

        previewX = l;
        previewY = t;
        if (right <= l || bottom <= t)
            return;
        lifted = new Bitmap(right - l, bottom - t, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(lifted))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(originX, originY);
            g.ScaleTransform(previewScale, previewScale);
            foreach (Mark m in chunk)
                if (m.tool == Tool.Bucket)
                    Bucket.Draw(g, m);
            foreach (Mark m in chunk)
            {
                if (m.tool == Tool.Bucket)
                    continue;
                if (m.tool == Tool.Rubber)
                    g.CompositingMode = CompositingMode.SourceCopy;
                m.Paint(g);
                g.CompositingMode = CompositingMode.SourceOver;
            }
        }
    }

    void DrawSelection(Graphics g)
    {
        if (!app.picking || app.playing || !app.CurrentPad(this))
            return;
        bool area = marquee && wasDrag, free = area && app.moveMode == 2 && loopPath.Count >= 3;
        if (!area && app.SelectionCount == 0)
            return;
        RectangleF b = area ? DragBox() : editing ? Frame(initialBox) : Outline();
        if (!area)
            b.Offset(offX * scale, offY * scale);
        Color blue = Color.FromArgb(4, 119, 215);
        var backup = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (!area)
        {
            DrawGripOverlay(g, b, blue);
            g.Restore(backup);
            return;
        }

        using (Pen dark = new Pen(blue, 1.8f))
        using (Pen inner = new Pen(Color.White, 1.4f))
        using (Brush highlight = new SolidBrush(Color.FromArgb(38, 10, 149, 252)))
        {
            inner.DashPattern = new float[]
            {
                3.4f,
                3.4f
            };
            if (free)
            {
                var p = loopPath.ToArray();
                g.FillPolygon(highlight, p);
                g.DrawPolygon(dark, p);
                g.DrawPolygon(inner, p);
            }
            else
            {
                g.FillRectangle(highlight, b);
                g.DrawRectangle(dark, b.X, b.Y, b.Width, b.Height);
                g.DrawRectangle(inner, b.X, b.Y, b.Width, b.Height);
            }
        }

        g.Restore(backup);
    }
}
