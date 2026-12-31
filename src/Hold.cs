// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Windows.Forms;

partial class Pad
{
    readonly Stopwatch holdClock = new Stopwatch();
    Rectangle progressBox;
    float fraction;
    int pressKey = -1;
    Point pressLocation;
    bool canceledClick;
    internal float Progress
    {
        get
        {
            return fraction;
        }
    }

    internal int Highlight
    {
        get
        {
            return hot;
        }
    }

    internal Rectangle WheelRect
    {
        get
        {
            return menuBox;
        }
    }

    void InitHold()
    {
        holdTimer.Tick += delegate
        {
            StepHold(holdClock.Elapsed.TotalMilliseconds);
        };
    }

    internal void BeginHold(Point pt)
    {
        StopHold();
        if (!app.longPress || !Busy || popup || armed != 0 || moving)
            return;
        downAt = pt;
        int half = (int)Math.Ceiling(33 * app.Magnification);
        int side = half * 2;
        int x = Math.Max(0, Math.Min(Width - side, pt.X - half)), y = Math.Max(0, Math.Min(Height - side, pt.Y - half));
        progressBox = new Rectangle(x, y, side, side);
        holdClock.Restart();
        holdTimer.Start();
    }

    internal void CheckDrift(Point pt)
    {
        if (!holdTimer.Enabled)
            return;
        double tolerance = 8 * app.Magnification;
        double dx = pt.X - downAt.X, dy = pt.Y - downAt.Y;
        if (dx * dx + dy * dy > tolerance * tolerance)
            StopHold();
    }

    internal void StopHold()
    {
        holdTimer.Stop();
        holdClock.Reset();
        if (fraction > 0)
        {
            fraction = 0;
            Invalidate(progressBox);
        }
    }

    internal void StepHold(double elapsed)
    {
        if (!holdTimer.Enabled)
            return;
        if (!Busy || !app.longPress || popup || !Enabled || IsDisposed)
        {
            StopHold();
            return;
        }

        int wait = app.RingDelay;
        if (elapsed < wait)
            return;
        fraction = (float)Math.Min(1.0, (elapsed - wait) / (app.holdMs - wait));
        Invalidate(progressBox);
        if (elapsed < app.holdMs)
            return;
        // Flush the completed circle once. The pointer that opened it never selects a tool.
        Update();
        StopHold();
        if (editing)
            CancelPick();
        if (drawing != null && drawing.tool == Tool.Tint)
            ForgetTint();
        drawing = null;
        if (!fromPen && Capture)
            Capture = false;
        Rebuild();
        OpenPalette(downAt, true);
        app.Invalidate();
    }

    internal void DrawHold(Graphics g)
    {
        if (fraction <= 0 || !holdTimer.Enabled || !Busy)
            return;
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float r = progressBox.Width * .375f;
        float cx = progressBox.Left + progressBox.Width * .5f, cy = progressBox.Top + progressBox.Height * .5f;
        float weight = r * .16f;
        RectangleF bounds = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        using (Pen outline = new Pen(Color.FromArgb(220, 19, 27, 35), weight + 4))
            g.DrawEllipse(outline, bounds);
        using (Pen track = new Pen(Color.FromArgb(255, 85, 99, 109), weight))
            g.DrawEllipse(track, bounds);
        using (Pen arc = new Pen(Color.FromArgb(185, 170, 255), weight))
        {
            arc.StartCap = LineCap.Round;
            arc.EndCap = LineCap.Round;
            if (fraction >= .9999f)
                g.DrawEllipse(arc, bounds);
            else
                g.DrawArc(arc, bounds, -90f, 360 * fraction);
        }

        double theta = (fraction - .25) * Math.PI * 2;
        float d = weight + 1.7f;
        using (Brush tip = new SolidBrush(Color.FromArgb(234, 228, 255)))
        {
            g.FillEllipse(tip, cx + r * (float)Math.Cos(theta) - d / 2, cy + r * (float)Math.Sin(theta) - d / 2, d, d);
        }

        g.Restore(saved);
    }

    void PreviewKey(int key)
    {
        if (hot == key)
            return;
        hot = key;
        Invalidate(menuBox);
    }

    void ForgetPress()
    {
        selecting = false;
        openedHeld = false;
        pressKey = -1;
        canceledClick = false;
    }

    internal void CancelInput()
    {
        StopHold();
        ForgetPress();
        if (popup)
            PreviewKey(-1);
        if (moving)
            ReleasePan();
        if (armed != 0)
            ClosePalette();
    }

    bool WheelInput(Point q, int msg)
    {
        if (msg == Input.WM_POINTERLEAVE)
        {
            if (selecting)
                canceledClick = true;
            PreviewKey(-1);
            return true;
        }

        int key = Locate(q);
        if (msg == Input.WM_POINTERUPDATE || msg == Input.WM_POINTERENTER)
        {
            if (selecting)
            {
                double d = 14 * app.Magnification, dx = pressLocation.X - q.X, dy = pressLocation.Y - q.Y;
                if (key != pressKey || dx * dx + dy * dy > d * d)
                    canceledClick = true;
            }

            PreviewKey(key);
            return true;
        }

        if (msg == Input.WM_POINTERDOWN)
        {
            // A new down is required after the opening contact has lifted.
            if (openedHeld)
                return true;
            selecting = true;
            pressKey = key;
            pressLocation = q;
            canceledClick = false;
            PreviewKey(key);
            return true;
        }

        if (msg == Input.WM_POINTERUP)
        {
            if (openedHeld)
            {
                ForgetPress();
                PreviewKey(key);
                return true;
            }

            if (!selecting)
                return true;
            double limit = 14 * app.Magnification, dx = pressLocation.X - q.X, dy = pressLocation.Y - q.Y;
            bool click = !canceledClick && key == pressKey && dx * dx + dy * dy <= limit * limit;
            ForgetPress();
            if (!click)
            {
                PreviewKey(key);
                return true;
            }

            if (key == 4 || key == 5)
            {
                app.MenuAction(key, anchor);
                Invalidate(menuBox);
                return true;
            }

            ClosePalette();
            if (key >= 0)
                app.MenuAction(key, anchor);
        }

        return true;
    }
}
