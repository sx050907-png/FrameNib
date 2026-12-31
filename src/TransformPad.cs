// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Globalization;

partial class Pad
{
    // 0 moves, 1..4 scale (clockwise from top left), 5 turns around the centre.
    const int Turn = 5;
    int grip;
    bool sizeLimited;
    PenMap currentMap;
    double turnDegrees, resizeFactor;
    PointF pivot;
    RectangleF pressFrame;
    PointF knobStart, knobRoot;
    float previewScale;
    bool transforming
    {
        get
        {
            return grip != 0 && editing && wasDrag;
        }
    }

    static PointF Corner(RectangleF r, int index)
    {
        return new PointF(index == 1 || index == 4 ? r.Left : r.Right, index <= 2 ? r.Top : r.Bottom);
    }

    static PointF Middle(RectangleF r)
    {
        return new PointF(r.Left + r.Width * .5f, r.Top + r.Height * .5f);
    }

    static float Distance2(PointF a, PointF b)
    {
        float x = a.X - b.X, y = a.Y - b.Y;
        return x * x + y * y;
    }

    RectangleF Frame(RectangleF group)
    {
        float k = app.Magnification;
        RectangleF r = OnScreen(group);
        r.Inflate(6 * k, 6 * k);
        if (r.Width < 32 * k)
            r.Inflate((32 * k - r.Width) / 2, 0);
        if (r.Height < 32 * k)
            r.Inflate(0, (32 * k - r.Height) / 2);
        // Keep handles away from the very edge without pretending a zoomed-out-of-view corner is visible.
        float pad = 7 * k;
        if (r.IntersectsWith(ClientRectangle))
        {
            float l = r.Left, t = r.Top, u = r.Right, v = r.Bottom;
            if (l >= -18 * k && l < pad)
            {
                l = pad;
                u = Math.Max(u, l + 32 * k);
            }

            if (t >= -18 * k && t < pad)
            {
                t = pad;
                v = Math.Max(v, t + 32 * k);
            }

            if (u <= Width + 18 * k && u > Width - pad)
            {
                u = Width - pad;
                l = Math.Min(l, u - 32 * k);
            }

            if (v <= Height + 18 * k && v > Height - pad)
            {
                v = Height - pad;
                t = Math.Min(t, v - 32 * k);
            }

            r = RectangleF.FromLTRB(l, t, u, v);
        }

        return r;
    }

    PointF TurnKnob(RectangleF box, out PointF stem)
    {
        PointF c = Middle(box);
        float k = app.Magnification, d = 30 * k, margin = 13 * k;
        if (box.Top >= d + margin)
        {
            stem = new PointF(c.X, box.Top);
            return new PointF(c.X, box.Top - d);
        }

        if (box.Bottom + d + margin < Height)
        {
            stem = new PointF(c.X, box.Bottom);
            return new PointF(c.X, box.Bottom + d);
        }

        if (box.Right + d + margin < Width)
        {
            stem = new PointF(box.Right, c.Y);
            return new PointF(box.Right + d, c.Y);
        }

        if (box.Left > d + margin)
        {
            stem = new PointF(box.Left, c.Y);
            return new PointF(box.Left - d, c.Y);
        }

        stem = new PointF(c.X, box.Top);
        return new PointF(c.X, box.Top + d);
    }

    internal PointF HandleLocation(int index)
    {
        RectangleF b = Frame(app.GroupBounds());
        PointF stem;
        return index == Turn ? TurnKnob(b, out stem) : Corner(b, index);
    }

    int GrabHandle(Point q)
    {
        if (app.selected.Count == 0)
            return 0;
        pressFrame = Frame(app.GroupBounds());
        knobStart = TurnKnob(pressFrame, out knobRoot);
        float k = app.Magnification;
        if (Distance2(q, knobStart) <= 14 * 14 * k * k)
            return Turn;
        for (int n = 1; n <= 4; n++)
            if (Distance2(q, Corner(pressFrame, n)) <= 11 * 11 * k * k)
                return n;
        return 0;
    }

    void StartTransform()
    {
        turnDegrees = 0;
        resizeFactor = 1;
        sizeLimited = false;
        pivot = grip == Turn ? Middle(initialBox) : Corner(initialBox, 1 + (grip + 1) % 4);
        currentMap = PenMap.Pivot(pivot, 1, 0);
    }

    void ResizeGroup(Point q)
    {
        PointF end = Corner(pressFrame, grip), start = Corner(pressFrame, 1 + (grip + 1) % 4);
        double dx = end.X - start.X, dy = end.Y - start.Y;
        double ratio = 1 + ((q.X - pickStart.X) * dx + (q.Y - pickStart.Y) * dy) / (dx * dx + dy * dy);
        double roomX = dx < 0 ? pivot.X : app.reel.W - pivot.X, roomY = dy < 0 ? pivot.Y : app.reel.H - pivot.Y;
        double maximum = Math.Max(1, Math.Min(32, Math.Min(roomX / initialBox.Width, roomY / initialBox.Height)));
        double minimum = Math.Min(1, Math.Max(.025, 2 / Math.Max(initialBox.Width, initialBox.Height)));
        sizeLimited = ratio > maximum + .005 && maximum < 32;
        resizeFactor = Math.Max(minimum, Math.Min(maximum, ratio));
        if (Math.Abs(resizeFactor - 1) < .002)
            resizeFactor = 1;
        currentMap = PenMap.Pivot(pivot, resizeFactor, 0);
    }

    void TurnGroup(Point q)
    {
        var c = Middle(OnScreen(initialBox));
        if (Distance2(c, q) < 25 * app.Magnification * app.Magnification)
            return;
        double a = Math.Atan2(q.Y - c.Y, q.X - c.X) - Math.Atan2(pickStart.Y - c.Y, pickStart.X - c.X);
        turnDegrees = Math.Atan2(Math.Sin(a), Math.Cos(a)) * 180 / Math.PI;
        double near = 90 * Math.Round(turnDegrees / 90);
        if ((ModifierKeys & Keys.Shift) == Keys.Shift)
            turnDegrees = 15 * Math.Round(turnDegrees / 15);
        else if (Math.Abs(turnDegrees - near) < 1.8)
            turnDegrees = near;
        a = turnDegrees * Math.PI / 180;
        currentMap = PenMap.Pivot(pivot, 1, a);
        resizeFactor = 1;
        if (turnDegrees == 0)
            return;
        // Nudge only if the rotated group would cross the page. Fit oversized groups
        // uniformly rather than clipping away parts of their paint runs.
        RectangleF b = currentMap.Bounds(initialBox);
        resizeFactor = Math.Min(1, Math.Min(app.reel.W / b.Width, app.reel.H / b.Height));
        if (resizeFactor < 1)
        {
            currentMap = PenMap.Pivot(pivot, resizeFactor, a);
            b = currentMap.Bounds(initialBox);
        }

        if (b.Left < 0)
            currentMap.x -= b.Left;
        else if (b.Right > app.reel.W)
            currentMap.x += app.reel.W - b.Right;
        if (b.Top < 0)
            currentMap.y -= b.Top;
        else if (b.Bottom > app.reel.H)
            currentMap.y += app.reel.H - b.Bottom;
    }

    void CommitTransform()
    {
        if (sizeLimited)
            app.Say("已到画布边缘，试试拖另一角或先移动选区");
        if (turnDegrees == 0 && resizeFactor == 1)
            return;
        app.TransformSelected(currentMap);
        if (grip == Turn && resizeFactor < .999)
            app.Say("旋转后已等比缩至 " + Percentage() + "，保留完整选区");
    }

    string Percentage()
    {
        return (resizeFactor * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }

    PointF ScreenPoint(PointF doc)
    {
        return new PointF(doc.X * scale + ox, doc.Y * scale + oy);
    }

    PointF PreviewPoint(PointF p)
    {
        return ScreenPoint(currentMap.Apply((p.X - ox) / scale, (p.Y - oy) / scale));
    }

    void PaintLifted(Graphics g)
    {
        if (grip == 0)
        {
            g.DrawImageUnscaled(lifted, previewX + (int)Math.Round(offX * scale), previewY + (int)Math.Round(offY * scale));
            return;
        }

        var st = g.Save();
        // The bitmap is only a transient drag preview. Commit uses the original marks.
        var p = currentMap.Apply(previewX / previewScale, previewY / previewScale);
        var origin = ScreenPoint(p);
        float a = (float)currentMap.a * scale / previewScale, b = (float)currentMap.b * scale / previewScale;
        using (Matrix m = new Matrix(a, b, -b, a, origin.X, origin.Y))
        {
            g.Transform = m;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(lifted, new Rectangle(0, 0, lifted.Width, lifted.Height), 0, 0, lifted.Width, lifted.Height, GraphicsUnit.Pixel);
        }

        g.Restore(st);
    }
}

partial class Pad
{
    void DrawGripOverlay(Graphics g, RectangleF box, Color blue)
    {
        float k = app.Magnification;
        bool turning = transforming && grip == Turn;
        if (transforming && !turning)
            box = Frame(currentMap.Bounds(initialBox));
        PointF[] corners = new PointF[4];
        for (int n = 1; n <= 4; n++)
            corners[n - 1] = turning ? PreviewPoint(Corner(pressFrame, n)) : Corner(box, n);
        PointF root, knob;
        if (turning)
        {
            root = PreviewPoint(knobRoot);
            knob = PreviewPoint(knobStart);
        }
        else
            knob = TurnKnob(box, out root);
        using (Pen ring = new Pen(blue, 1.8f * k))
        using (Pen under = new Pen(Color.White, 3.8f * k))
        using (Pen dash = new Pen(Color.White, 1.2f * k))
        using (Brush active = new SolidBrush(blue))
        using (Brush tint = new SolidBrush(Color.FromArgb(12, 10, 149, 252)))
        {
            dash.DashPattern = new float[]
            {
                3.4f,
                3.4f
            };
            g.FillPolygon(tint, corners);
            g.DrawPolygon(ring, corners);
            g.DrawPolygon(dash, corners);
            bool showKnob = !transforming || turning;
            if (showKnob)
            {
                g.DrawLine(under, root, knob);
                g.DrawLine(ring, root, knob);
            }

            for (int i = 0; i < 4; i++)
            {
                PointF q = corners[i];
                float r = (grip == i + 1 ? 6.3f : 5) * k;
                g.FillEllipse(grip == i + 1 ? active : Brushes.White, q.X - r, q.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(ring, q.X - r, q.Y - r, 2 * r, 2 * r);
            }

            if (showKnob)
            {
                var st = g.Save();
                g.TranslateTransform(knob.X, knob.Y);
                g.ScaleTransform(k, k);
                if (turning)
                    g.RotateTransform((float)turnDegrees);
                g.FillEllipse(Brushes.White, -12, -12, 24, 24);
                g.FillEllipse(active, -10.4f, -10.4f, 20.8f, 20.8f);
                using (Pen arrow = new Pen(Color.White, 1.65f))
                {
                    arrow.StartCap = arrow.EndCap = LineCap.Round;
                    arrow.LineJoin = LineJoin.Round;
                    g.DrawArc(arrow, -5, -5, 10, 10, 18, 301);
                    g.DrawLines(arrow, new PointF[] { new PointF(.3f, -2.8f), new PointF(4.4f, -2.7f), new PointF(4.4f, -6.5f) });
                }

                g.Restore(st);
            }

            if (transforming)
            {
                PointF q = turning ? ScreenPoint(currentMap.Apply(pivot)) : Corner(box, 1 + (grip + 1) % 4);
                g.FillEllipse(Brushes.White, q.X - 3.6f * k, q.Y - 3.6f * k, 7.2f * k, 7.2f * k);
                g.FillEllipse(active, q.X - 2.1f * k, q.Y - 2.1f * k, 4.2f * k, 4.2f * k);
                DrawTransformReadout(g, k);
            }
        }
    }

    void DrawTransformReadout(Graphics g, float k)
    {
        string value = grip == Turn ? turnDegrees.ToString("0.#", CultureInfo.InvariantCulture) + "°" + (resizeFactor < .999 ? "  " + Percentage() : "") : Percentage();
        using (Font f = new Font("Segoe UI", 14 * k, FontStyle.Bold, GraphicsUnit.Pixel))
        using (Brush bg = new SolidBrush(Color.FromArgb(225, 24, 42, 64)))
        {
            var sz = g.MeasureString(value, f);
            float w = sz.Width + 21 * k, h = sz.Height + 6 * k;
            float x = (Width - w) / 2, y = 9 * k;
            if (Math.Abs(pickEnd.X - Width / 2) < w * .65 && pickEnd.Y < y + h + 25 * k)
                y = Height - 9 * k - h;
            using (var shape = new GraphicsPath())
            {
                shape.AddArc(x, y, h, h, 90, 180);
                shape.AddArc(x + w - h, y, h, h, 270, 180);
                shape.CloseFigure();
                g.FillPath(bg, shape);
            }

            g.DrawString(value, f, Brushes.White, x + (w - sz.Width) / 2, y + 3 * k);
        }
    }
}
