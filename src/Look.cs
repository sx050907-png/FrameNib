// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Globalization;

partial class Studio
{
    static Color C(int h)
    {
        return Color.FromArgb(255, (h >> 16) & 255, (h >> 8) & 255, h & 255);
    }

    static Color back = C(0x10121b), chrome = C(0x1d202e), top = C(0x181b29), field = C(0x141724), raised = C(0x2c3043), divider = C(0x34384b), white = C(0xf2f3ff), muted = C(0xbdc2d8), dim = C(0x939bb7), accent = C(0xb9aaff), soft = C(0x393355), mint = C(0x72e4c2);
    Color[] palette =
    {
        C(0x20242b),
        C(0x79869c),
        C(0xff998c),
        C(0xe99c24),
        C(0x80b8f7),
        C(0x199978),
        C(0x9155cc)
    };
    float scaleUI = 1;
    int w, h, trackY, bottomY, ins, canvasTop;
    Rectangle paperRect, nt, au, ti;
    Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    class Hit
    {
        public Rectangle bounds;
        public string name, tip;
        public Action fire;
        public bool enabled;
    }

    List<Hit> hits = new List<Hit>();
    ToolTip tips = new ToolTip()
    {
        InitialDelay = 740,
        ReshowDelay = 500,
        AutoPopDelay = 5000,
        ShowAlways = true
    };
    string hover = "";
    string[] names =
    {
        "画笔",
        "粗笔",
        "橡皮",
        "直线",
        "箭头",
        "方框",
        "椭圆",
        "油漆桶",
        "彩笔涂色"
    };
    string[] letters =
    {
        "B",
        "P",
        "E",
        "L",
        "A",
        "R",
        "O",
        "K",
        "C"
    };
    Font Face(float px, bool bold, bool mono)
    {
        string key = px.ToString() + "-" + bold + "-" + mono;
        Font f;
        if (!fonts.TryGetValue(key, out f))
        {
            f = new Font(mono ? "Consolas" : "Microsoft YaHei UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            fonts.Add(key, f);
        }

        return f;
    }

    static SolidBrush BrushOf(Color c)
    {
        return new SolidBrush(c);
    }

    void T(Graphics g, string text, int x, int y, int ww, int hh, int size, Color c, bool bold = false, int align = 0, bool mono = false)
    {
        if (ww <= 1)
            return;
        using (StringFormat fmt = new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.Alignment = (StringAlignment)align;
            fmt.LineAlignment = StringAlignment.Center;
            fmt.FormatFlags = StringFormatFlags.NoWrap;
            fmt.Trimming = StringTrimming.EllipsisCharacter;
            using (Brush b = BrushOf(c))
                g.DrawString(text, Face(size, bold, mono), b, new RectangleF(x, y, ww, hh), fmt);
        }
    }

    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(2 * r, Math.Min(w, h));
        if (d <= 0)
        {
            p.AddRectangle(new RectangleF(x, y, w, h));
            return p;
        }

        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void Box(Graphics g, Color c, float x, float y, float w, float h, float r = 0)
    {
        if (w <= 0 || h <= 0)
            return;
        using (Brush b = BrushOf(c))
        {
            if (r == 0)
                g.FillRectangle(b, x, y, w, h);
            else
                using (GraphicsPath p = Round(x, y, w, h, r))
                    g.FillPath(b, p);
        }
    }

    static void Edge(Graphics g, Color c, float x, float y, float w, float h, float r, float pen = 1)
    {
        using (GraphicsPath p = Round(x, y, w, h, r))
        using (Pen a = new Pen(c, pen))
            g.DrawPath(a, p);
    }

    static void L(Graphics g, Color c, float x, float y, float xx, float yy, float weight = 1)
    {
        using (Pen p = new Pen(c, weight))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            g.DrawLine(p, x, y, xx, yy);
        }
    }

    static void Dot(Graphics g, Color c, float x, float y, float diameter)
    {
        using (Brush b = BrushOf(c))
            g.FillEllipse(b, x - diameter / 2, y - diameter / 2, diameter, diameter);
    }

    static void Poly(Graphics g, Color c, params int[] points)
    {
        Point[] pp = new Point[points.Length / 2];
        for (int i = 0; i < pp.Length; i++)
            pp[i] = new Point(points[i * 2], points[i * 2 + 1]);
        using (Brush b = BrushOf(c))
            g.FillPolygon(b, pp);
    }

    static void IconAt(Graphics g, string id, int x, int y, Color c, float size = 1f)
    {
        GraphicsState old = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size, size);
        using (Pen p = new Pen(c, 1.7f))
        {
            p.LineJoin = LineJoin.Round;
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            switch (id)
            {
                case "check":
                    g.DrawLines(p, new Point[] { new Point(-8, 0), new Point(-2, 6), new Point(9, -6) });
                    break;
                case "pick":
                    g.DrawPolygon(p, new Point[] { new Point(-8, -10), new Point(9, 1), new Point(2, 2), new Point(6, 9), new Point(2, 11), new Point(-2, 4), new Point(-7, 9) });
                    break;
                case "marquee":
                    p.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(p, -9, -7, 18, 14);
                    break;
                case "lasso":
                    g.DrawEllipse(p, -10, -9, 20, 14);
                    g.DrawEllipse(p, -6, 1, 5, 5);
                    g.DrawBezier(p, -4, 6, -2, 10, 7, 10, 6, 6);
                    break;
                case "unpick":
                    p.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(p, -9, -8, 18, 16);
                    p.DashStyle = DashStyle.Solid;
                    g.DrawLine(p, -3, -3, 3, 3);
                    g.DrawLine(p, 3, -3, -3, 3);
                    break;
                case "allmarks":
                    p.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(p, -10, -9, 20, 18);
                    p.DashStyle = DashStyle.Solid;
                    g.DrawLine(p, -5, 0, -1, 4);
                    g.DrawLine(p, -1, 4, 5, -4);
                    break;
                case "gear":
                    using (Pen spoke = new Pen(c, 3.3f))
                    {
                        spoke.StartCap = LineCap.Round;
                        spoke.EndCap = LineCap.Round;
                        for (int n = 0; n < 8; n++)
                        {
                            g.DrawLine(spoke, 0, -7, 0, -9);
                            g.RotateTransform(45);
                        }
                    }

                    g.DrawEllipse(p, -7.4f, -7.4f, 14.8f, 14.8f);
                    g.DrawEllipse(p, -2.8f, -2.8f, 5.6f, 5.6f);
                    break;
                case "folder":
                    g.DrawLines(p, new Point[] { new Point(-9, 7), new Point(-9, -7), new Point(-2, -7), new Point(1, -4), new Point(8, -4), new Point(8, -2) });
                    g.DrawPolygon(p, new Point[] { new Point(-9, 7), new Point(-6, -1), new Point(10, -1), new Point(7, 7) });
                    break;
                case "save":
                    g.DrawPolygon(p, new Point[] { new Point(-8, -9), new Point(4, -9), new Point(9, -4), new Point(9, 9), new Point(-8, 9) });
                    g.DrawRectangle(p, -4, -9, 7, 6);
                    g.DrawRectangle(p, -4, 2, 9, 7);
                    break;
                case "export":
                    g.DrawLines(p, new Point[] { new Point(-9, 1), new Point(-9, 8), new Point(9, 8), new Point(9, 1) });
                    g.DrawLine(p, 0, -9, 0, 2);
                    g.DrawLines(p, new Point[] { new Point(-5, -4), new Point(0, -9), new Point(5, -4) });
                    break;
                case "addframe":
                    g.DrawRectangle(p, -10, -7, 20, 14);
                    g.DrawLine(p, -4, 0, 4, 0);
                    g.DrawLine(p, 0, -4, 0, 4);
                    break;
                case "fit":
                    g.DrawRectangle(p, -6, -4, 12, 8);
                    for (int i = 0; i < 4; i++)
                    {
                        g.DrawLine(p, -10, -9, -5, -9);
                        g.DrawLine(p, -10, -9, -10, -4);
                        g.RotateTransform(90);
                    }

                    break;
                case "help":
                    g.DrawEllipse(p, -9, -9, 18, 18);
                    g.DrawArc(p, -3, -5, 6, 6, 185, 244);
                    g.DrawLine(p, 1, 1, 0, 2);
                    Dot(g, c, 0, 5, 2);
                    break;
                case "wave":
                    int[] sizes = new int[]
                    {
                        2,
                        5,
                        9,
                        4,
                        7,
                        3,
                        1
                    };
                    for (int i = 0; i < 7; i++)
                        g.DrawLine(p, -9 + i * 3, -sizes[i], -9 + i * 3, sizes[i]);
                    break;
                case "wheel":
                    g.DrawEllipse(p, -9, -9, 18, 18);
                    g.DrawEllipse(p, -3, -3, 6, 6);
                    for (int i = 0; i < 6; i++)
                    {
                        g.DrawLine(p, 0, -9, 0, -4);
                        g.RotateTransform(60);
                    }

                    break;
                case "pressure":
                    g.DrawBezier(p, -9, 6, -1, 6, 0, -7, 9, -7);
                    g.DrawLine(p, -8, -7, -8, 7);
                    g.DrawLine(p, -8, 7, 9, 7);
                    Dot(g, c, 7, -7, 4);
                    break;
                case "zoom":
                    g.DrawEllipse(p, -9, -9, 14, 14);
                    g.DrawLine(p, 3, 3, 10, 10);
                    g.DrawLine(p, -5, -2, 1, -2);
                    g.DrawLine(p, -2, -5, -2, 1);
                    break;
                case "grab":
                    using (GraphicsPath handPath = new GraphicsPath())
                    {
                        handPath.AddLine(-8, 2, -9, -1);
                        handPath.AddBezier(-9, -1, -10, -4, -8, -5, -5, -1);
                        handPath.AddLine(-5, -1, -5, -7);
                        handPath.AddBezier(-5, -7, -5, -10, -2, -10, -2, -7);
                        handPath.AddLine(-2, -7, -2, -1);
                        handPath.AddLine(-2, -1, -2, -9);
                        handPath.AddBezier(-2, -9, -2, -12, 1.5f, -12, 1.5f, -9);
                        handPath.AddLine(1.5f, -9, 1.5f, -1);
                        handPath.AddLine(1.5f, -1, 1.5f, -7);
                        handPath.AddBezier(1.5f, -7, 1.5f, -10, 5, -10, 5, -7);
                        handPath.AddLine(5, -7, 5, -1);
                        handPath.AddLine(5, -1, 5, -5);
                        handPath.AddBezier(5, -5, 5, -8, 8, -8, 8, -5);
                        handPath.AddBezier(8, -5, 8, 0, 9, 5, 5, 9);
                        handPath.AddLine(5, 9, -3, 9);
                        handPath.CloseFigure();
                        g.DrawPath(p, handPath);
                    }

                    break;
                case "speaker":
                case "silent":
                    g.DrawPolygon(p, new Point[] { new Point(-10, -3), new Point(-6, -3), new Point(-1, -8), new Point(-1, 8), new Point(-6, 3), new Point(-10, 3) });
                    if (id == "speaker")
                    {
                        g.DrawArc(p, -3, -5, 8, 10, -58, 116);
                        g.DrawArc(p, -6, -9, 15, 18, -55, 110);
                    }
                    else
                    {
                        g.DrawLine(p, 4, -3, 10, 3);
                        g.DrawLine(p, 10, -3, 4, 3);
                    }

                    break;
                case "film":
                    g.DrawRectangle(p, -10, -7, 20, 14);
                    g.DrawLine(p, -6, -7, -6, 7);
                    g.DrawLine(p, 6, -7, 6, 7);
                    for (int i = -2; i <= 2; i += 4)
                    {
                        g.DrawLine(p, -10, i, -6, i);
                        g.DrawLine(p, 6, i, 10, i);
                    }

                    break;
                case "frame":
                    for (int i = 0; i < 4; i++)
                    {
                        g.DrawLine(p, -10, -9, -5, -9);
                        g.DrawLine(p, -10, -9, -10, -4);
                        g.RotateTransform(90);
                    }

                    g.DrawEllipse(p, -3, -5, 6, 6);
                    g.DrawArc(p, -5, 3, 10, 9, 180, 180);
                    break;
                case "cam":
                    g.DrawRectangle(p, -10, -6, 13, 12);
                    g.DrawPolygon(p, new Point[] { new Point(3, -2), new Point(10, -6), new Point(10, 6), new Point(3, 2) });
                    break;
                case "palette":
                    g.DrawArc(p, -9, -9, 18, 18, 30, 315);
                    g.DrawBezier(p, 8, -2, 1, -3, 1, 4, 8, 5);
                    Dot(g, c, -5, 1, 3);
                    Dot(g, c, -3, -4, 3);
                    Dot(g, c, 2, -5, 3);
                    Dot(g, c, -1, 5, 3);
                    break;
                case "sheets":
                    for (int col = 0; col < 2; col++)
                        for (int row = 0; row < 3; row++)
                            Box(g, c, -10 + col * 11, -9 + row * 7, 9, 5, 1);
                    break;
                case "Tint":
                    g.DrawPolygon(p, new Point[] { new Point(-6, 1), new Point(5, -10), new Point(10, -5), new Point(-1, 6) });
                    g.DrawLine(p, 1, -6, 6, -1);
                    g.DrawLine(p, -6, 1, -8, 7);
                    g.DrawLine(p, -8, 7, -1, 6);
                    L(g, c, -9, 10, 8, 10, 2.8f);
                    break;
                case "reset":
                    g.DrawArc(p, -8, -8, 16, 16, 225, 280);
                    g.DrawLine(p, -6, -6, -6, -10);
                    g.DrawLine(p, -6, -6, -1, -6);
                    break;
                case "Bucket":
                    g.DrawPolygon(p, new Point[] { new Point(-10, 1), new Point(-1, -8), new Point(8, 1), new Point(-1, 10) });
                    g.DrawLine(p, -7, -10, -1, -3);
                    Poly(g, c, -9, 1, 7, 1, -1, 9);
                    g.DrawLine(p, 6, 1, 10, 1);
                    Poly(g, c, 9, 4, 7, 8, 11, 8);
                    Dot(g, c, 9, 8, 4);
                    break;
                case "Brush":
                    g.DrawPolygon(p, new Point[] { new Point(-9, 9), new Point(-7, 2), new Point(4, -9), new Point(9, -4), new Point(-2, 7) });
                    g.DrawLine(p, -7, 2, -2, 7);
                    g.DrawLine(p, 1, -6, 6, -1);
                    break;
                case "Wide":
                    g.DrawPolygon(p, new Point[] { new Point(-8, 1), new Point(2, -9), new Point(9, -2), new Point(-1, 8) });
                    g.DrawLine(p, -10, 8, -6, 4);
                    g.DrawLine(p, -8, 10, -4, 6);
                    g.DrawLine(p, -4, -2, 2, 4);
                    break;
                case "Rubber":
                    g.DrawPolygon(p, new Point[] { new Point(-10, 3), new Point(2, -9), new Point(10, -1), new Point(1, 8), new Point(-5, 8) });
                    g.DrawLine(p, -5, -2, 3, 6);
                    g.DrawLine(p, -4, 8, 10, 8);
                    break;
                case "Line":
                    g.DrawLine(p, -7, 7, 7, -7);
                    Dot(g, c, -7, 7, 4);
                    Dot(g, c, 7, -7, 4);
                    break;
                case "Arrow":
                    g.DrawLine(p, -8, 8, 8, -8);
                    g.DrawLine(p, -2, -8, 8, -8);
                    g.DrawLine(p, 8, -8, 8, 2);
                    break;
                case "Box":
                    g.DrawRectangle(p, -9, -7, 18, 14);
                    break;
                case "Oval":
                    g.DrawEllipse(p, -9, -8, 18, 16);
                    break;
                case "play":
                    Poly(g, c, -6, -9, 9, 0, -6, 9);
                    break;
                case "pause":
                    Box(g, c, -6, -8, 4, 16, 1);
                    Box(g, c, 2, -8, 4, 16, 1);
                    break;
                case "prev":
                case "next":
                    if (id == "next")
                        g.ScaleTransform(-1, 1);
                    g.DrawLine(p, -8, -7, -8, 7);
                    Poly(g, c, 6, -7, -5, 0, 6, 7);
                    break;
                case "plus":
                    g.DrawLine(p, 0, -7, 0, 7);
                    g.DrawLine(p, -7, 0, 7, 0);
                    break;
                case "minus":
                    g.DrawLine(p, -7, 0, 7, 0);
                    break;
                case "undo":
                case "redo":
                    if (id == "redo")
                        g.ScaleTransform(-1, 1);
                    g.DrawBezier(p, -9, -2, 7, -10, 13, -1, 5, 7);
                    g.DrawLine(p, -9, -2, -6, -9);
                    g.DrawLine(p, -9, -2, -2, 0);
                    break;
                case "loop":
                    g.DrawArc(p, -9, -6, 18, 12, 100, 157);
                    g.DrawArc(p, -9, -6, 18, 12, 280, 157);
                    g.DrawLine(p, 3, -9, 7, -6);
                    g.DrawLine(p, 7, -6, 3, -3);
                    g.DrawLine(p, -3, 9, -7, 6);
                    g.DrawLine(p, -7, 6, -3, 3);
                    break;
                case "onion":
                    g.DrawEllipse(p, -10, -7, 14, 14);
                    g.DrawEllipse(p, -4, -7, 14, 14);
                    break;
                case "grid":
                    g.DrawRectangle(p, -9, -8, 18, 16);
                    for (int k = -3; k <= 3; k += 6)
                    {
                        g.DrawLine(p, -9, k, 9, k);
                        g.DrawLine(p, k, -8, k, 8);
                    }

                    break;
                case "full":
                    for (int i = 0; i < 4; i++)
                    {
                        g.DrawLine(p, -9, -8, -3, -8);
                        g.DrawLine(p, -9, -8, -9, -2);
                        g.RotateTransform(90);
                    }

                    break;
                case "copy":
                    g.DrawRectangle(p, -8, -8, 12, 13);
                    Box(g, chrome, -4, -4, 13, 13);
                    g.DrawRectangle(p, -4, -4, 12, 13);
                    break;
                case "paste":
                    g.DrawLines(p, new Point[] { new Point(-4, -7), new Point(-8, -7), new Point(-8, 10), new Point(8, 10), new Point(8, -7), new Point(4, -7) });
                    g.DrawRectangle(p, -4, -10, 8, 5);
                    g.DrawLine(p, 0, -1, 0, 6);
                    g.DrawLine(p, -3.5f, 2.5f, 3.5f, 2.5f);
                    break;
                case "sendPens":
                    g.DrawLines(p, new Point[] { new Point(-4, -4), new Point(-4, -8), new Point(10, -8), new Point(10, 8), new Point(-4, 8), new Point(-4, 4) });
                    g.DrawLine(p, -11, 0, 5, 0);
                    g.DrawLine(p, 1, -4, 5, 0);
                    g.DrawLine(p, 1, 4, 5, 0);
                    break;
                case "cut":
                    g.DrawEllipse(p, -9, -9, 7, 7);
                    g.DrawEllipse(p, -9, 2, 7, 7);
                    g.DrawLine(p, -3, -3, 9, 7);
                    g.DrawLine(p, -3, 3, 9, -7);
                    break;
                case "trash":
                    g.DrawLine(p, -9, -5, 9, -5);
                    g.DrawLine(p, -3, -8, 3, -8);
                    g.DrawLine(p, -6, -3, -5, 8);
                    g.DrawLine(p, -5, 8, 5, 8);
                    g.DrawLine(p, 5, 8, 6, -3);
                    break;
                case "left":
                case "right":
                    if (id == "right")
                        g.ScaleTransform(-1, 1);
                    g.DrawLine(p, 3, -6, -3, 0);
                    g.DrawLine(p, -3, 0, 3, 6);
                    break;
                case "down":
                    g.DrawLine(p, -4, -2, 0, 2);
                    g.DrawLine(p, 0, 2, 4, -2);
                    break;
            }
        }

        g.Restore(old);
    }

    void HitBox(string key, int x, int y, int width, int height, Action action, string tip = "", bool enable = true)
    {
        hits.Add(new Hit { bounds = new Rectangle(x, y, width, height), name = key, fire = action, tip = tip, enabled = enable });
    }

    void Btn(Graphics g, string id, string label, int x, int y, int width, int height, Action act, string hint = "", int style = 0, bool active = false, bool enabled = true, string icon = null)
    {
        Color bg = style == 2 ? accent : active ? soft : style == 1 ? raised : Color.Transparent;
        Color fg = !enabled ? C(0x737b97) : style == 2 ? C(0x20193a) : active ? C(0xd2c6ff) : style == 1 ? white : C(0xc8cde4);
        if (style == 2)
        {
            using (GraphicsPath path = Round(x, y, width, height, 10))
            using (var fill = new LinearGradientBrush(new Point(x, y), new Point(x + width, y + height), C(0xcec2ff), C(0xa491ff)))
                g.FillPath(fill, path);
            Edge(g, Color.FromArgb(85, 255, 255, 255), x + .5f, y + .5f, width - 1, height - 1, 10);
        }
        else if (bg != Color.Transparent)
        {
            Box(g, bg, x, y, width, height, 8);
            Edge(g, active ? C(0x65598e) : C(0x393e54), x + .5f, y + .5f, width - 1, height - 1, 8);
        }

        if (icon != null)
            IconAt(g, icon, label == "" ? x + width / 2 : x + 18, y + height / 2, fg, height >= 40 ? 1 : .86f);
        if (label != "")
            T(g, label, x + (icon != null ? 27 : 1), y, width - (icon != null ? 33 : 2), height, 14, fg, style == 2, 1);
        HitBox(id, x, y, width, height, act, hint, enabled);
    }

    Rectangle Real(Rectangle r)
    {
        return new Rectangle((int)Math.Round(scaleUI * r.X), (int)Math.Round(scaleUI * r.Y), (int)Math.Round(scaleUI * r.Width), (int)Math.Round(scaleUI * r.Height));
    }

    void Place(TextBox b, Rectangle r)
    {
        b.Visible = !focusView;
        if (focusView)
            return;
        b.Font = Face((float)Math.Round(14 * scaleUI), false, false);
        b.Bounds = Real(new Rectangle(r.X + 9, r.Y + 8, r.Width - 18, r.Height - 16));
    }

    void Arrange()
    {
        if (pad == null || title == null || ClientSize.Width < 500 || ClientSize.Height < 400)
            return;
        scaleUI = Math.Max(1f, Math.Min(1.32f, Math.Min(ClientSize.Width / 1410f, ClientSize.Height / 875f)));
        w = (int)Math.Ceiling(ClientSize.Width / scaleUI);
        h = (int)Math.Ceiling(ClientSize.Height / scaleUI);
        trackY = h - (h < 755 ? 206 : 250);
        bottomY = trackY - 1;
        ins = w - (w < 1270 ? 250 : 280);
        canvasTop = focusView ? 45 : 107;
        int left = focusView ? 0 : 66, right = focusView ? w : ins;
        int availW = right - left - (focusView ? 0 : 36), availH = (focusView ? h : bottomY) - canvasTop - (focusView ? 0 : 47);
        float ratio = (float)reel.W / reel.H;
        int pw = Math.Min(availW, (int)(availH * ratio)), ph = (int)Math.Round(pw / ratio);
        paperRect = new Rectangle(left + (right - left - pw) / 2, canvasTop + (availH - ph) / 2 + (focusView ? 0 : 14), pw, ph);
        ArrangePads(left, right, availW, availH);
        int a = ins + 17, d = w - ins - 34, space = bottomY - 326;
        ti = new Rectangle(a, 116, d, 36);
        int noteH = Math.Max(47, (space - 54) / 2);
        nt = new Rectangle(a, 319, d, noteH);
        au = new Rectangle(a, nt.Bottom + 32, d, Math.Max(42, bottomY - nt.Bottom - 45));
        Place(title, ti);
        Place(notes, nt);
        Place(audio, au);
        Invalidate();
    }
}
