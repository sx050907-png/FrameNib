// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;

partial class Studio
{
    public int paintOpacity = 100;
    int tolerance;
    bool connectedFill = true;
    int tintSizeLeft, tintSizeW, alphaLeft, alphaWidth;
    Color drawingInk = Color.FromArgb(32, 36, 43), lastPaint = Color.FromArgb(255, 153, 140);
    public int PaintInk(int argb)
    {
        int a = (int)Math.Round(paintOpacity * 2.55 + 1e-7);
        return (argb & 0xffffff) | (a << 24);
    }

    static bool Colouring(Tool t)
    {
        return t == Tool.Tint || t == Tool.Bucket;
    }

    void ChooseTool(Tool t)
    {
        if (Colouring(t) && !Colouring(tool))
        {
            drawingInk = color;
            color = color.ToArgb() == palette[0].ToArgb() ? lastPaint : color;
        }
        else if (!Colouring(t) && Colouring(tool))
        {
            lastPaint = color;
            color = drawingInk;
        }

        tool = t;
        if (t == Tool.Tint && !playing)
            pad.PrepareTint();
    }

    void ChangePaint(int x, bool opacity)
    {
        if (opacity)
            paintOpacity = x <= alphaLeft + 1 ? 0 : x >= alphaLeft + alphaWidth - 1 ? 100 : (int)Math.Round(100 * Math.Max(0, Math.Min(1, (x - alphaLeft) / (double)alphaWidth)));
        else
        {
            double a = x <= tintSizeLeft + 1 ? 0 : x >= tintSizeLeft + tintSizeW - 1 ? 1 : Math.Max(0, Math.Min(1, (x - tintSizeLeft) / (double)tintSizeW));
            if (tool == Tool.Tint)
                sizes[(int)Tool.Tint] = Math.Max(2, (float)Math.Round(2 + 318 * a * a));
            else
                tolerance = (int)Math.Round(255 * a);
        }

        Invalidate();
    }

    void PaintSlider(Graphics g, int x, int total, string name, string value, float fraction, bool opacity)
    {
        int len = total - 20;
        T(g, name, x, 58, total - 40, 22, 12, muted, true);
        T(g, value, x + total - 56, 58, 52, 22, 13, opacity ? mint : accent, true, 2);
        x += 8;
        int y = 91;
        if (opacity)
        {
            alphaLeft = x;
            alphaWidth = len;
        }
        else
        {
            tintSizeLeft = x;
            tintSizeW = len;
        }

        Box(g, C(0x474e60), x, y - 2, len, 4, 2);
        Box(g, opacity ? mint : accent, x, y - 2, len * fraction, 4, 2);
        Dot(g, white, x + len * fraction, y, 12);
        HitBox(opacity ? "opacityDrag" : "paintDrag", x - 8, 59, total, 46, delegate
        {
        }, opacity ? "拖动调整单笔不透明度" : tool == Tool.Tint ? "拖动调整笔刷直径" : "越大越能容纳相近的底色");
    }

    void PaintOptions(Graphics g)
    {
        bool tint = tool == Tool.Tint;
        int x = 391, right = ins - 190;
        if (ins < 1110)
            right = ins - 8;
        int available = right - x;
        if (available >= 515)
        {
            Box(g, color, x, 67, 28, 28, 7);
            Edge(g, muted, x, 67, 28, 28, 7);
            HitBox("pickTint", x, 63, 30, 39, PickColor, "自定义颜色");
            Dot(g, Color.White, x + 49, 81, 20);
            if (color.ToArgb() == Color.White.ToArgb())
                Edge(g, accent, x + 36, 68, 26, 26, 13, 2);
            HitBox("whiteTint", x + 32, 63, 33, 39, delegate
            {
                color = Color.White;
                Invalidate();
            }, "白色");
            x += 79;
        }

        int tail = tint ? 104 : 214;
        int ww = Math.Min(174, (right - x - tail - 18) / 2);
        PaintSlider(g, x, ww, tint ? "彩笔宽度" : "容差", tint ? SizeOf(Tool.Tint).ToString("0") + " px" : tolerance.ToString(), tint ? (float)Math.Sqrt((SizeOf(Tool.Tint) - 2) / 318f) : tolerance / 255f, false);
        x += ww + 13;
        PaintSlider(g, x, ww, "不透明度", paintOpacity + "%", paintOpacity / 100f, true);
        x += ww + 12;
        if (tint)
        {
            Btn(g, "pressure", "", x, 64, 38, 36, delegate
            {
                pressure = !pressure;
                Invalidate();
            }, "彩笔压感", 0, pressure, true, "pressure");
            Btn(g, "inkReset", "", x + 46, 64, 39, 36, ResetPaint, "重置彩笔与油漆桶参数", 0, false, true, "reset");
            if (right - x > 271)
                T(g, "线稿挡色  ·  单笔叠色保护", x + 96, 60, right - x - 98, 44, 12, dim);
        }
        else
        {
            Btn(g, "contiguous", connectedFill ? "连续" : "全镜", x, 65, 56, 34, delegate
            {
                connectedFill = !connectedFill;
                Invalidate();
            }, "连续只填连通底色，全镜匹配所有近色区域", 1, connectedFill);
            T(g, "补缝", x + 61, 61, 41, 43, 13, muted, false, 1);
            for (int i = 0; i < 4; i++)
            {
                int j = i;
                Btn(g, "gap" + j, (i * 2).ToString(), x + 102 + i * 27, 66, 25, 32, delegate
                {
                    SetGap(j);
                }, connectedFill ? "补缝宽度（像素）" : "全镜换色无需补缝", 1, gapRadius == i, connectedFill);
            }

            if (right - x >= 255)
                Btn(g, "inkReset", "", x + 213, 65, 37, 34, ResetPaint, "重置彩笔与油漆桶参数", 0, false, true, "reset");
        }
    }

    void ResetPaint()
    {
        paintOpacity = 100;
        tolerance = 0;
        connectedFill = true;
        gapRadius = 0;
        sizes[(int)Tool.Tint] = 76;
        Invalidate();
    }
}
