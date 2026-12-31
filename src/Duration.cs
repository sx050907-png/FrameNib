// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Globalization;

partial class Studio
{
    static readonly double[] DurationSteps = { 0.5, 1, 2, 3, 5 };
    Shot trimming;
    bool movedEdge;

    string DurationText(int frames)
    {
        return (frames / (double)reel.Fps).ToString("0.##", CultureInfo.InvariantCulture) + "s  ·  " + frames + " 帧";
    }

    void DurationPanel(Graphics g, int x, int width)
    {
        int count = reel.Current.frames;
        T(g, "时长", x, 157, 36, 34, 14, muted, true);
        Btn(g, "m1", "", x + 38, 157, 31, 33, delegate { LengthTo(reel.Current.frames - 1); },
            "缩短一帧", 1, false, count > 1, "minus");
        int start = x + 73, available = width - 108;
        bool preview = drag == "edge";
        Box(g, preview ? soft : field, start, 157, available, 33, 8);
        Edge(g, preview ? accent : divider, start, 157, available, 33, 8);
        string text = DurationText(count);
        int font = text.Length > 14 ? 11 : 13;
        if (available < 122 && text.Length > 15) text = count + " 帧";
        T(g, text, start + 2, 157, available - 4, 33, font, accent, true, 1);
        HitBox("length", start, 157, available, 33, DurationMenu, "精确设置秒数和帧数");
        Btn(g, "p1", "", x + width - 31, 157, 31, 33, delegate { LengthTo(reel.Current.frames + 1); },
            "延长一帧", 1, false, count < reel.Fps * 3600, "plus");

        int step = (width + 4) / DurationSteps.Length;
        for (int i = 0; i < DurationSteps.Length; i++)
        {
            int frames = Math.Max(1, (int)Math.Round(DurationSteps[i] * reel.Fps, MidpointRounding.AwayFromZero));
            string label = DurationSteps[i].ToString("0.#", CultureInfo.InvariantCulture) + "s";
            int left = x + i * step, size = i == DurationSteps.Length - 1 ? x + width - left : step - 4;
            bool on = frames == count;
            Box(g, on ? soft : raised, left, 195, size, 27, 7);
            if (on) Edge(g, C(0x7966b3), left, 195, size, 27, 7);
            T(g, label, left, 195, size, 27, 13, on ? accent : muted, on, 1, true);
            HitBox("duration" + i, left, 195, size, 27, delegate { LengthTo(frames); },
                "当前镜头设为 " + DurationText(frames));
        }
    }

    static int EdgeWidth(int width)
    {
        return Math.Min(21, Math.Max(1, width / 3));
    }

    void DrawTrimGrip(Graphics g, int right, int width, bool selectedShot)
    {
        int mid = rowY + rowH / 2;
        bool active = selectedShot && drag == "edge";
        if (width < 45)
        {
            if (width >= 10) L(g, selectedShot ? accent : muted, right - 3, mid - 8, right - 3, mid + 8, 2);
            return;
        }
        int grip = right - 10;
        Box(g, active ? mint : selectedShot ? accent : C(0x454b65), grip - 6, mid - 15, 12, 30, 5);
        for (int i = -2; i <= 2; i += 4)
            L(g, selectedShot ? field : muted, grip + i, mid - 6, grip + i, mid + 6, 1.5f);
    }

    void TrimLabel(Graphics g)
    {
        if (drag != "edge" || trimming == null) return;
        int edge = FX(reel.Start(reel.selected) + trimming.frames);
        int x = Math.Max(trackStart + 1, Math.Min(w - 220, edge - 99));
        L(g, mint, edge, rowY - 3, edge, audioY + audioHeight, 1.5f);
        Box(g, mint, x, rowY - 33, 198, 30, 8);
        T(g, "#" + (reel.selected + 1).ToString("D2") + "    " + DurationText(trimming.frames),
            x + 2, rowY - 33, 194, 30, 14, field, true, 1);
    }

    void PreviewTrim(int x)
    {
        if (trimming == null || (!movedEdge && Math.Abs(x - downX) < 3)) return;
        movedEdge = true;
        int requested = initialLen + (int)Math.Round((x - downX) / unit);
        trimming.frames = Math.Max(1, Math.Min(reel.Fps * 3600, requested));
        Invalidate();
    }

    void FinishTrim(bool commit)
    {
        if (trimming == null) return;
        int finalLength = trimming.frames;
        bool same = reel.Current == trimming;
        trimming.frames = initialLen;
        trimming = null;
        drag = "";
        Cursor = System.Windows.Forms.Cursors.Default;
        if (commit && same && finalLength != initialLen)
            LengthTo(finalLength);
        else
            Invalidate();
    }
}
