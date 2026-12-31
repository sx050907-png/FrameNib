// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static class Brand
{
    public const string Version = "3.0";
    public static void Draw(Graphics g, float x, float y, float size)
    {
        var st = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 100f, size / 100f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var tile = new GraphicsPath())
        {
            tile.AddArc(1, 1, 45, 45, 180, 90);
            tile.AddArc(54, 1, 45, 45, 270, 90);
            tile.AddArc(54, 54, 45, 45, 0, 90);
            tile.AddArc(1, 54, 45, 45, 90, 90);
            tile.CloseFigure();
            using (var brush = new LinearGradientBrush(new Point(20, 3), new Point(73, 95), Color.FromArgb(214, 203, 255), Color.FromArgb(134, 117, 244)))
                g.FillPath(brush, tile);
        }

        using (var ink = new SolidBrush(Color.FromArgb(31, 27, 61)))
        using (var cut = new SolidBrush(Color.FromArgb(193, 177, 255)))
        {
            g.FillPolygon(ink, new[] { new Point(16, 80), new Point(27, 39), new Point(50, 25), new Point(75, 50), new Point(61, 73), new Point(20, 84), new Point(44, 56), new Point(41, 53) });
            g.FillEllipse(cut, 36, 46, 17, 17);
            g.FillPolygon(ink, new[] { new Point(55, 20), new Point(65, 10), new Point(90, 35), new Point(80, 45) });
            using (var glint = new SolidBrush(Color.FromArgb(187, 255, 226)))
                g.FillPolygon(glint, new[] { new Point(21, 10), new Point(24, 18), new Point(33, 21), new Point(24, 24), new Point(21, 33), new Point(18, 24), new Point(9, 21), new Point(18, 18) });
        }

        g.Restore(st);
    }
}
