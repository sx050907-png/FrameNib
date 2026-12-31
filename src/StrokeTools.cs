// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Studio
{
    public bool CursorPreview
    {
        get
        {
            return !picking && !hand && !playing && (tool == Tool.Rubber || tool == Tool.Tint || tool == Tool.Wide || tool == Tool.Brush);
        }
    }

    void DeletePens()
    {
        if (!picking || playing || pad.Busy)
            return;
        int n = SelectionCount;
        if (n < 1)
        {
            Say("先选中需要删除的笔画");
            return;
        }

        pad.ClosePalette();
        History();
        var list = reel.Current.marks;
        int next = 0;
        for (int i = 0; i < list.Count; i++)
            if (!selected.Contains(i))
                list[next++] = list[i];
        list.RemoveRange(next, list.Count - next);
        reel.Current.version++;
        Deselect();
        pad.ForgetTint();
        Dirty();
        pad.Rebuild();
        RefreshShot();
        Say("已删除 " + n + " 笔  ·  Ctrl+Z 撤销");
    }

    void TrashSelection(Graphics g, int x, int y, int width, string id)
    {
        bool ready = !playing && SelectionCount > 0;
        Box(g, ready ? C(0x592e36) : raised, x, y, width, 36, 7);
        IconAt(g, "trash", x + width / 2, y + 18, ready ? C(0xffa699) : dim, .9f);
        HitBox(id, x, y, width, 36, DeletePens, "删除所选笔画   Delete", ready);
    }
}

partial class Pad
{
    Point hoverPoint;
    Rectangle hoverArea;
    bool hovering;
    internal void ClearTip()
    {
        if (!hovering)
            return;
        hovering = false;
        Invalidate(hoverArea);
    }

    void TipAt(Point point)
    {
        if (!app.CursorPreview || !app.CurrentPad(this) || Busy || moving || popup || armed != 0 || !ClientRectangle.Contains(point))
        {
            ClearTip();
            return;
        }

        float d = app.SizeOf(app.tool) * scale;
        if (d < 5)
        {
            ClearTip();
            return;
        }

        int r = (int)(d * .5f) + 5;
        Rectangle region = new Rectangle(point.X - r, point.Y - r, r * 2 + 2, r * 2 + 2);
        if (hovering && region == hoverArea)
            return;
        if (hovering)
            Invalidate(hoverArea);
        hoverArea = region;
        hoverPoint = point;
        hovering = true;
        Invalidate(hoverArea);
    }

    void DrawTip(Graphics g)
    {
        if (!app.CurrentPad(this) || Busy || moving || armed != 0 || popup || !app.CursorPreview)
            return;
        if (!hovering && !app.Sizing)
            return;
        Point center = app.Sizing ? new Point(Width / 2, Height / 2) : hoverPoint;
        float d = Math.Max(1, app.SizeOf(app.tool) * scale);
        RectangleF r = new RectangleF(center.X - d * .5f, center.Y - d * .5f, d, d);
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (app.Sizing)
        {
            using (Brush b = new SolidBrush(Color.FromArgb(90, app.tool == Tool.Rubber ? Color.FromArgb(154, 197, 215) : app.color)))
                g.FillEllipse(b, r);
        }

        using (Pen a = new Pen(Color.FromArgb(220, 255, 255, 255), 3))
            g.DrawEllipse(a, r);
        using (Pen b = new Pen(Color.FromArgb(224, 29, 50, 64), 1.3f))
            g.DrawEllipse(b, r);
        g.Restore(st);
    }
}
