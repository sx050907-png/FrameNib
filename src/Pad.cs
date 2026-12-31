// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using Pen = System.Drawing.Pen;

static class Input
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct Device
    {
        public uint orient;
        public IntPtr device;
        public uint type;
        public IntPtr monitor;
        public uint cursor;
        public ushort contacts;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 520)]
        public string product;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Prop
    {
        public int lo, hi, pmin, pmax;
        public uint unit, exponent;
        public ushort page, usage;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Ptr
    {
        public uint type, id, frame, flags;
        public IntPtr source, window;
        public Point pixel, himetric, rawpixel, rawhimetric;
        public uint time, history;
        public int key, extra;
        public ulong counter;
        public uint change;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PenInfo
    {
        public Ptr pt;
        public uint flags, mask, pressure, rotation;
        public int tx, ty;
    }

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32.dll")]
    public static extern bool GetPointerDevices(ref uint count, [Out] Device[] list);
    [DllImport("user32.dll")]
    public static extern bool GetPointerDeviceProperties(IntPtr h, ref uint n, [Out] Prop[] list);
    [DllImport("user32.dll")]
    public static extern bool GetPointerDeviceRects(IntPtr h, out Rectangle a, out Rectangle b);
    [DllImport("user32.dll")]
    public static extern bool GetPointerPenInfo(uint id, out PenInfo pen);
    [DllImport("user32.dll")]
    public static extern bool GetPointerPenInfoHistory(uint id, ref uint n, [Out] PenInfo[] list);
    [DllImport("user32.dll")]
    public static extern bool GetRawPointerDeviceData(uint id, uint count, uint properties, [In] Prop[] list, [Out] int[] data);
    public const int WM_POINTERUPDATE = 0x245, WM_POINTERDOWN = 0x246, WM_POINTERUP = 0x247, WM_POINTERENTER = 0x249, WM_POINTERLEAVE = 0x24A;
    public static IntPtr tablet;
    public static Prop[] raw;
    public static int range = 8191;
    public static bool Detect()
    {
        tablet = IntPtr.Zero;
        raw = null;
        uint n = 0;
        if (!GetPointerDevices(ref n, null) || n == 0)
            return false;
        Device[] devices = new Device[n];
        if (!GetPointerDevices(ref n, devices))
            return false;
        foreach (var d in devices)
        {
            if (d.product == null || !d.product.ToUpperInvariant().Contains("Q8W"))
                continue;
            tablet = d.device;
            uint count = 0;
            if (GetPointerDeviceProperties(tablet, ref count, null) && count > 0)
            {
                Prop[] props = new Prop[count];
                if (GetPointerDeviceProperties(tablet, ref count, props))
                {
                    foreach (Prop a in props)
                        if (a.page == 13 && a.usage == 48 && a.hi > 0)
                        {
                            raw = new Prop[]
                            {
                                a
                            };
                            range = a.hi;
                            break;
                        }
                }
            }

            return true;
        }

        return false;
    }
}

partial class Pad : Control
{
    public Studio app;
    Bitmap sheet, ghost;
    Graphics painter;
    Mark drawing;
    bool fromPen;
    uint pointer;
    float scale = 1;
    public bool Busy
    {
        get
        {
            return drawing != null || editing;
        }
    }

    public float zoom = 1;
    float ox, oy;
    bool moving;
    Point startPan;
    float sx, sy;
    public void ResetView()
    {
        zoom = 1;
        ox = oy = 0;
    }

    void Limit()
    {
        ox = Math.Max(Width * (1 - zoom), Math.Min(0, ox));
        oy = Math.Max(Height * (1 - zoom), Math.Min(0, oy));
    }

    public void ZoomAt(float ratio, Point anchor)
    {
        if (Busy || moving)
            return;
        app.Stop(false);
        float old = zoom;
        zoom = Math.Min(5, Math.Max(1, ratio * zoom));
        if (zoom < 1.001f)
            zoom = 1;
        ox = anchor.X - (anchor.X - ox) * zoom / old;
        oy = anchor.Y - (anchor.Y - oy) * zoom / old;
        Limit();
        Rebuild();
        app.Invalidate();
    }

    void BeginPan(Point pt)
    {
        app.EndEdit();
        app.Stop(false);
        moving = true;
        startPan = pt;
        sx = ox;
        sy = oy;
        Cursor = Cursors.Hand;
    }

    void Pan(Point pt)
    {
        ox = sx + pt.X - startPan.X;
        oy = sy + pt.Y - startPan.Y;
        Limit();
        Rebuild();
    }

    void ReleasePan()
    {
        moving = false;
        Cursor = app.hand ? Cursors.Hand : Cursors.Cross;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (app.CurrentPad(this))
            ZoomAt(e.Delta > 0 ? 1.25f : .8f, e.Location);
    }

    public Pad(Studio s)
    {
        app = s;
        InitHold();
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        BackColor = Color.White;
        Cursor = Cursors.Cross;
        TabStop = false;
    }

    public void Rebuild()
    {
        ClearTip();
        if (Width < 1 || Height < 1)
            return;
        shownVersion = -1;
        shown = null;
        if (Busy)
            Commit();
        if (painter != null)
            painter.Dispose();
        if (sheet != null)
            sheet.Dispose();
        if (ghost != null)
            ghost.Dispose();
        ghost = null;
        Reel r = app.reel;
        Limit();
        scale = Width * zoom / r.W;
        sheet = r.Current.Render(Width, Height, r.W, zoom, ox, oy);
        painter = Graphics.FromImage(sheet);
        painter.SmoothingMode = SmoothingMode.AntiAlias;
        painter.TranslateTransform(ox, oy);
        painter.ScaleTransform(scale, scale);
        if (app.onion && !app.playing && r.selected > 0)
        {
            using (Bitmap old = r.shots[r.selected - 1].Render(Width, Height, r.W, zoom, ox, oy))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ghost = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
                ia.SetColorKey(Color.FromArgb(247, 247, 247), Color.White);
                ColorMatrix mat = new ColorMatrix();
                mat.Matrix33 = .19f;
                mat.Matrix41 = .19f;
                mat.Matrix42 = .48f;
                ia.SetColorMatrix(mat);
                using (Graphics g = Graphics.FromImage(ghost))
                    g.DrawImage(old, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, ia);
            }
        }

        Invalidate();
    }

    protected override void Dispose(bool v)
    {
        if (v)
        {
            ReleasePreview();
            ForgetTint();
            holdTimer.Dispose();
            if (painter != null)
                painter.Dispose();
            if (sheet != null)
                sheet.Dispose();
            if (ghost != null)
                ghost.Dispose();
        }

        base.Dispose(v);
    }

    void PaintPage(Graphics g)
    {
        if (sheet == null)
        {
            g.Clear(Color.White);
            return;
        }

        if (stationary != null && lifted != null && editing && dragging)
        {
            g.DrawImageUnscaled(stationary, 0, 0);
            PaintLifted(g);
        }
        else
            g.DrawImageUnscaled(sheet, 0, 0);
        if (ghost != null)
            g.DrawImageUnscaled(ghost, 0, 0);
        if (app.grid && !app.playing && app.CurrentPad(this))
        {
            var gridState = g.Save();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(zoom, zoom);
            using (Pen p = new Pen(Color.FromArgb(75, 63, 97, 137), 1))
            {
                p.DashStyle = DashStyle.Dash;
                for (int i = 1; i <= 2; i++)
                {
                    g.DrawLine(p, i * Width / 3, 0, i * Width / 3, Height);
                    g.DrawLine(p, 0, i * Height / 3, Width, i * Height / 3);
                }

                g.DrawRectangle(p, Width / 20, Height / 20, Width - Width / 10 - 1, Height - Height / 10 - 1);
            }

            g.Restore(gridState);
        }

        if (drawing != null && drawing.Shape)
        {
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);
            drawing.Paint(g);
            g.Restore(st);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintPage(e.Graphics);
        DrawTip(e.Graphics);
        DrawSelection(e.Graphics);
        if (popup)
            app.DrawMenu(e.Graphics, menuBox, hot);
        else if (armed != 0)
            app.DragHint(e.Graphics, armed);
        else if (fraction > 0)
            DrawHold(e.Graphics);
    }

    public void StartDrawing(bool pen, bool rub)
    {
        ClearTip();
        if (Busy)
            Commit();
        app.EndEdit();
        app.Focus();
        app.Stop(false);
        fromPen = pen;
        drawing = new Mark();
        drawing.tool = rub ? Tool.Rubber : app.tool;
        drawing.width = app.SizeOf(drawing.tool);
        Color selected = app.color;
        drawing.ink = selected.ToArgb();
        if (drawing.tool == Tool.Tint)
        {
            PrepareTint();
            tint.Begin(app.PaintInk(drawing.ink));
        }

        if (!pen)
            Capture = true;
    }

    public void Put(Point point, float pressure, Graphics live)
    {
        if (!Busy)
            return;
        float w = drawing.width;
        if (app.pressure && fromPen && (drawing.tool == Tool.Brush || drawing.tool == Tool.Wide || drawing.tool == Tool.Tint))
            w *= .14f + 1.08f * (float)Math.Sqrt(Math.Min(1, Math.Max(0, pressure)));
        Node p = new Node((point.X - ox) / scale, (point.Y - oy) / scale, Math.Max(.35f, w));
        var list = drawing.points;
        if (drawing.tool == Tool.Tint)
        {
            tint.Sweep(p, live, painter);
            return;
        }

        if (drawing.tool == Tool.Bucket)
        {
            if (list.Count == 0)
            {
                list.Add(p);
                return;
            }

            Node origin = list[0];
            if (Math.Abs(p.x - origin.x) * scale <= 10 * app.Magnification && Math.Abs(p.y - origin.y) * scale <= 10 * app.Magnification)
                return;
            drawing.tool = Tool.Tint;
            drawing.width = app.SizeOf(Tool.Tint);
            float brush = drawing.width;
            if (app.pressure && fromPen)
                brush *= .14f + 1.08f * (float)Math.Sqrt(Math.Min(1, Math.Max(0, pressure)));
            PrepareTint();
            tint.Begin(app.PaintInk(drawing.ink));
            origin.w = p.w = brush;
            tint.Sweep(origin, live, painter);
            tint.Sweep(p, live, painter);
            return;
        }

        if (drawing.Shape)
        {
            if (list.Count == 2)
                list[1] = p;
            else
                list.Add(p);
            Invalidate();
            return;
        }

        Node a = list.Count == 0 ? p : list[list.Count - 1];
        if (list.Count > 0 && a.x == p.x && a.y == p.y && Math.Abs(a.w - p.w) < .2)
            return;
        if (live != null)
            drawing.Trace(live, a, p);
        drawing.Trace(painter, a, p);
        list.Add(p);
    }

    Graphics Front()
    {
        Graphics g = CreateGraphics();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(scale, scale);
        return g;
    }

    public void Commit()
    {
        StopHold();
        if (editing)
        {
            CancelPick();
            return;
        }

        if (!Busy)
            return;
        Mark m = drawing;
        drawing = null;
        if (!fromPen && Capture)
            Capture = false;
        if (m.tool == Tool.Tint)
        {
            CommitTint();
            return;
        }

        if (m.tool == Tool.Bucket)
        {
            if (m.points.Count > 0)
            {
                Node seed = m.points[0];
                app.FillAt((int)Math.Floor(seed.x), (int)Math.Floor(seed.y), m.ink);
            }

            return;
        }

        if (m.points.Count > 0)
        {
            app.History();
            if (m.Shape)
                m.Paint(painter);
            app.reel.Current.marks.Add(m);
            app.reel.Current.version++;
            app.Dirty();
            app.RefreshShot();
        }

        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (!app.SelectCell(this))
            return;
        if (MenuEvent(e.Location, Input.WM_POINTERDOWN))
            return;
        if (Busy && fromPen)
            return;
        if (app.hand || e.Button == MouseButtons.Middle)
        {
            BeginPan(e.Location);
            Capture = true;
            return;
        }

        if (app.picking)
        {
            if (e.Button == MouseButtons.Left)
                BeginPick(e.Location, false);
            else
                app.Deselect();
            return;
        }

        if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right)
            return;
        StartDrawing(false, e.Button == MouseButtons.Right);
        if (e.Button == MouseButtons.Left)
            BeginHold(e.Location);
        using (Graphics g = Front())
            Put(e.Location, 1, g);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!Busy)
            TipAt(e.Location);
        if (MenuEvent(e.Location, Input.WM_POINTERUPDATE))
            return;
        if (moving)
        {
            Pan(e.Location);
            return;
        }

        if (editing)
        {
            if (!fromPen)
                PickMove(e.Location);
            return;
        }

        if (Busy && !fromPen)
        {
            CheckDrift(e.Location);
            using (Graphics g = Front())
                Put(e.Location, 1, g);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (MenuEvent(e.Location, Input.WM_POINTERUP))
            return;
        if (moving)
        {
            ReleasePan();
            Capture = false;
            return;
        }

        if (editing)
        {
            if (!fromPen)
                EndPick(e.Location);
            return;
        }

        if (Busy && !fromPen)
        {
            using (Graphics g = Front())
                Put(e.Location, 1, g);
            Commit();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        ClearTip();
        if (popup)
            WheelInput(Point.Empty, Input.WM_POINTERLEAVE);
        base.OnMouseLeave(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (Busy && !fromPen && !Capture)
            Commit();
        base.OnMouseCaptureChanged(e);
    }

    void PenMove(Input.PenInfo p, uint id)
    {
        uint n = Math.Min(512u, Math.Max(1u, p.pt.history));
        Input.PenInfo[] items = new Input.PenInfo[n];
        if (n == 1 || !Input.GetPointerPenInfoHistory(id, ref n, items) || n == 0)
        {
            n = 1;
            items[0] = p;
        }

        int[] raw = new int[n];
        bool exact = p.pt.source == Input.tablet && Input.raw != null && Input.GetRawPointerDeviceData(id, n, 1, Input.raw, raw);
        Point origin = PointToScreen(Point.Empty);
        using (Graphics g = Front())
        {
            for (int i = (int)n - 1; i >= 0; i--)
            {
                Input.PenInfo item = items[i];
                if ((item.pt.flags & 4) == 0)
                    continue;
                Point q = item.pt.pixel;
                q.Offset(-origin.X, -origin.Y);
                CheckDrift(q);
                float f = exact ? raw[i] / (float)Input.range : ((item.mask & 1) != 0 ? item.pressure / 1024f : .7f);
                Put(q, f, g);
            }
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Input.WM_POINTERLEAVE)
            ClearTip();
        if (m.Msg == 0x2cb)
        {
            m.Result = new IntPtr(0x10119);
            return;
        }

        if (m.Msg == 0x24c)
        {
            if (moving)
                ReleasePan();
            if (Busy && fromPen)
                Commit();
            if (popup && (openedHeld || selecting))
                CancelInput();
        }

        if (m.Msg >= 0x245 && m.Msg <= 0x24a)
        {
            uint id = (uint)(m.WParam.ToInt64() & 65535);
            Input.PenInfo p;
            if (Input.GetPointerPenInfo(id, out p))
            {
                if (!Busy && m.Msg == Input.WM_POINTERUPDATE && (p.pt.flags & 4) == 0)
                    TipAt(PointToClient(p.pt.pixel));
                if (m.Msg == Input.WM_POINTERDOWN && !app.SelectCell(this))
                {
                    m.Result = IntPtr.Zero;
                    return;
                }

                if (MenuEvent(PointToClient(p.pt.pixel), m.Msg))
                {
                    m.Result = IntPtr.Zero;
                    return;
                }

                if (app.hand || moving)
                {
                    if (m.Msg == Input.WM_POINTERDOWN)
                        BeginPan(PointToClient(p.pt.pixel));
                    else if (moving && m.Msg == Input.WM_POINTERUPDATE)
                        Pan(PointToClient(p.pt.pixel));
                    if (moving && (m.Msg == Input.WM_POINTERUP || (p.pt.flags & 4) == 0))
                        ReleasePan();
                    m.Result = IntPtr.Zero;
                    return;
                }

                if (app.picking || editing)
                {
                    Point pt = PointToClient(p.pt.pixel);
                    if (m.Msg == Input.WM_POINTERDOWN)
                    {
                        pointer = id;
                        BeginPick(pt, true);
                    }
                    else if (editing && id == pointer)
                    {
                        if ((p.pt.flags & 0x8000) != 0)
                            CancelPick();
                        else if (m.Msg == Input.WM_POINTERUP)
                            EndPick(pt);
                        else if (m.Msg == Input.WM_POINTERUPDATE && (p.pt.flags & 4) != 0)
                            PickMove(pt);
                    }

                    m.Result = IntPtr.Zero;
                    return;
                }

                if (m.Msg == Input.WM_POINTERDOWN)
                {
                    pointer = id;
                    StartDrawing(true, (p.flags & 6) != 0);
                    Point pt = PointToClient(p.pt.pixel);
                    BeginHold(pt);
                    if (drawing.tool == Tool.Bucket)
                        Put(pt, 1, null);
                }

                if (Busy && fromPen && id == pointer)
                {
                    if (m.Msg == Input.WM_POINTERDOWN || m.Msg == Input.WM_POINTERUPDATE || m.Msg == Input.WM_POINTERUP)
                        PenMove(p, id);
                    if (m.Msg == Input.WM_POINTERUP || (p.pt.flags & 4) == 0)
                        Commit();
                }

                m.Result = IntPtr.Zero;
                return;
            }
            else if (m.Msg == Input.WM_POINTERUP && Busy && fromPen && id == pointer)
                Commit();
            else if (popup && (m.Msg == Input.WM_POINTERUP || m.Msg == Input.WM_POINTERLEAVE))
                CancelInput();
        }

        base.WndProc(ref m);
    }
}
