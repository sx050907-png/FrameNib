// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Linq;

partial class Studio
{
    Dictionary<Shot, Bitmap> thumbs = new Dictionary<Shot, Bitmap>();
    void DropThumb(Shot s)
    {
        if (thumbs.ContainsKey(s))
        {
            thumbs[s].Dispose();
            thumbs.Remove(s);
        }
    }

    void ClearThumbs()
    {
        foreach (var b in thumbs.Values)
            b.Dispose();
        thumbs.Clear();
    }

    Bitmap Thumb(Shot s)
    {
        Bitmap b;
        if (thumbs.TryGetValue(s, out b))
            return b;
        if (thumbs.Count > 140)
            ClearThumbs();
        float factor = 200f / Math.Max(reel.W, reel.H);
        b = s.Render((int)Math.Round(reel.W * factor), (int)Math.Round(reel.H * factor), reel.W);
        thumbs[s] = b;
        return b;
    }

    float pps = 112, scroll;
    const int trackStart = 95;
    string drag = "";
    int downX, downY, initialLen, dragIndex, dropAt = -1;
    bool tookHistory;
    float scrollFrom;
    float unit
    {
        get
        {
            return pps / reel.Fps;
        }
    }

    int FX(int frame)
    {
        return (int)Math.Round(trackStart + frame * unit - scroll);
    }

    int FrameAt(int x)
    {
        return (int)Math.Floor((x - trackStart + scroll) / unit);
    }

    float MaxScroll
    {
        get
        {
            return Math.Max(0, reel.Total * unit - (w - trackStart - 135));
        }
    }

    void ClipScroll()
    {
        scroll = Math.Min(MaxScroll, Math.Max(0, scroll));
    }

    void EnsureVisible()
    {
        int x = FX(reel.frame);
        if (x > w - 30)
            scroll += x - w + 115;
        else if (x < trackStart + 2)
            scroll += x - trackStart - 15;
        ClipScroll();
    }

    void Zoom(float ratio, int x)
    {
        float f = (x - trackStart + scroll) / unit;
        pps = Math.Max(.25f, Math.Min(800, pps * ratio));
        scroll = f * unit - x + trackStart;
        ClipScroll();
        Invalidate();
    }

    int rowY
    {
        get
        {
            return trackY + 85;
        }
    }

    int rowH
    {
        get
        {
            return audioY - rowY - 5;
        }
    }

    int barWidth
    {
        get
        {
            return Math.Max(28, (int)((w - trackStart - 22) * Math.Min(1, (w - trackStart - 22) / (reel.Total * unit + 110))));
        }
    }

    void Timeline(Graphics g)
    {
        int y = trackY;
        ClipScroll();
        Box(g, top, 0, y, w, h - y);
        Box(g, divider, 0, y, w, 1);
        Box(g, chrome, 0, y + 1, w, 51);
        Btn(g, "newshot", "", 15, y + 8, 49, 36, delegate
        {
            Add(false);
        }, "添加空镜头   N", 2, false, true, "addframe");
        Btn(g, "copy", "", 73, y + 8, 42, 36, delegate
        {
            Add(true);
        }, "复制镜头   Ctrl+D", 0, false, true, "copy");
        Btn(g, "cut", "", 119, y + 8, 42, 36, Split, "在播放头拆分   S", 0, false, true, "cut");
        if (picking)
            TrashSelection(g, 165, y + 8, 42, "trackDeleteSelection");
        else
            Btn(g, "remove", "", 165, y + 8, 42, 36, RemoveShot, "移除镜头   Delete", 0, false, reel.shots.Count > 1, "trash");
        L(g, divider, 218, y + 14, 218, y + 38);
        Btn(g, "audio", "", 230, y + 8, 42, 36, AudioMenu, "导入音频或设置音轨", 0, reel.Sound != null, true, "wave");
        Btn(g, "fitall", "", 278, y + 8, 42, 36, FitAudio, "显示完整时间轴", 0, false, true, "fit");
        int mid = w / 2 - 90;
        Btn(g, "prev", "", mid - 58, y + 9, 35, 34, delegate
        {
            Jump(reel.selected - 1);
        }, "上一镜   PgUp", 0, false, true, "prev");
        Btn(g, "play", "", mid - 16, y + 7, 42, 38, Play, "播放或暂停   空格", 2, false, true, playing ? "pause" : "play");
        Btn(g, "next", "", mid + 31, y + 9, 35, 34, delegate
        {
            Jump(reel.selected + 1);
        }, "下一镜   PgDn", 0, false, true, "next");
        Btn(g, "loop", "", mid + 71, y + 9, 35, 34, delegate
        {
            loop = !loop;
            Invalidate();
        }, "循环播放", 0, loop, true, "loop");
        T(g, reel.Time(reel.frame), mid + 125, y, 125, 52, 16, accent, true, 0, true);
        T(g, "/ " + reel.Time(reel.Total), mid + 236, y, 134, 52, 15, muted, false, 0, true);
        Btn(g, "zoom-", "", w - 164, y + 10, 30, 32, delegate
        {
            Zoom(.8f, FX(reel.frame));
        }, "缩小时间轴", 0, false, true, "minus");
        Btn(g, "rate", reel.Fps + " fps", w - 130, y + 10, 78, 32, RateMenu, "设置帧率", 1);
        Btn(g, "zoom+", "", w - 47, y + 10, 32, 32, delegate
        {
            Zoom(1.25f, FX(reel.frame));
        }, "放大时间轴", 0, false, true, "plus");
        Box(g, field, 0, rowY, w, rowH);
        T(g, "时间轴", 11, y + 52, 74, 32, 12, dim, true, 1);
        IconAt(g, "film", 47, rowY + rowH / 2, muted);
        Box(g, divider, trackStart - 1, y + 52, 1, h - y - 52);
        Wave(g);
        var old = g.Save();
        g.SetClip(new Rectangle(trackStart, y + 52, w - trackStart - 12, h - y - 62));
        int step = pps > 560 ? Math.Max(1, reel.Fps / 6) : pps > 275 ? Math.Max(1, reel.Fps / 3) : pps > 73 ? reel.Fps : pps > 37 ? 2 * reel.Fps : 5 * reel.Fps;
        while (step * unit < 66)
            step *= 2;
        int begin = Math.Max(0, FrameAt(trackStart) / step * step);
        for (int f = begin; FX(f) < w; f += step)
        {
            int x = FX(f);
            L(g, dim, x, y + 72, x, y + 82);
            T(g, reel.Time(f).Substring(3), x + 6, y + 52, 90, 29, 12, muted, false, 0, true);
            for (int j = 1; j < 5; j++)
            {
                float xx = x + step * unit * j / 5;
                L(g, C(0x40465f), xx, y + 77, xx, y + 82);
            }
        }

        int start = 0;
        for (int i = 0; i < reel.shots.Count; i++)
        {
            Shot s = reel.shots[i];
            int x = FX(start);
            start += s.frames;
            int end = FX(start);
            if (end < trackStart)
                continue;
            if (x > w)
                break;
            int cw = Math.Max(2, end - x - 3);
            bool on = i == reel.selected;
            Color frame = on ? accent : C(0x42475e);
            var cur = g.Save();
            g.SetClip(new Rectangle(x, rowY, cw, rowH), CombineMode.Intersect);
            Box(g, on ? soft : raised, x, rowY, cw, rowH, 6);
            int mh = rowH - 12, mw = Math.Min((int)(mh * reel.W / (float)reel.H), Math.Max(1, cw - (cw > 178 ? 110 : cw >= 45 ? 28 : 12)));
            if (cw > 20)
            {
                Bitmap b = Thumb(s);
                int dh = Math.Min(mh, mw * b.Height / b.Width), dw = dh * b.Width / b.Height;
                var thumbRect = new Rectangle(x + 6, rowY + (rowH - dh) / 2, dw, dh);
                var clip = g.Save();
                using (var mask = Round(thumbRect.X, thumbRect.Y, dw, dh, 5))
                    g.SetClip(mask, CombineMode.Intersect);
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(b, thumbRect);
                g.Restore(clip);
                if (cw - dw > 61)
                {
                    int a = x + dw + 15;
                    T(g, s.title == "" ? "镜头 " + (i + 1).ToString("D2") : s.title, a, rowY + rowH / 2 - (rowH < 48 ? 19 : 25), cw - dw - 36, rowH < 48 ? 18 : 24, 13, on ? accent : white, true);
                    T(g, (s.frames / (float)reel.Fps).ToString("0.##") + "s", a, rowY + rowH / 2 + 1, cw - dw - 36, rowH < 48 ? 17 : 23, 13, muted, false, 0, true);
                }

                if (cw > 42)
                {
                    Box(g, on ? accent : top, x + 9, rowY + 9, 29, 17, 4);
                    T(g, (i + 1).ToString("D2"), x + 9, rowY + 9, 29, 17, 12, on ? field : white, true, 1, true);
                }
            }

            Edge(g, frame, x + 1, rowY + 1, Math.Max(1, cw - 2), rowH - 2, 5, on ? 2 : 1);
            DrawTrimGrip(g, x + cw, cw, on);
            g.Restore(cur);
        }

        int plus = FX(reel.PictureFrames) + 8;
        if (reel.Total > reel.PictureFrames)
        {
            int hold = FX(reel.PictureFrames), right = FX(reel.Total);
            Box(g, C(0x26283b), hold, rowY, right - hold, rowH, 4);
            int left = Math.Max(trackStart, hold) + 70;
            if (right - left > 115)
                T(g, "末镜停留", left, rowY, Math.Min(395, right - left), rowH, 13, muted);
        }

        if (plus + 48 > trackStart && plus < w - 16)
        {
            Edge(g, divider, plus, rowY + 1, 48, rowH - 2, 6);
            IconAt(g, "plus", plus + 24, rowY + rowH / 2, muted);
        }

        int cursor = FX(reel.frame);
        L(g, accent, cursor, y + 55, cursor, audioY + audioHeight, 2);
        Poly(g, accent, cursor - 6, y + 53, cursor + 6, y + 53, cursor + 6, y + 65, cursor, y + 71, cursor - 6, y + 65);
        if (dropAt >= 0)
        {
            int ax = FX(reel.Start(dropAt + (dropAt > dragIndex ? 1 : 0)));
            L(g, mint, ax, rowY, ax, rowY + rowH, 4);
        }

        TrimLabel(g);
        g.Restore(old);
        int tw = w - trackStart - 22;
        Box(g, raised, trackStart, h - 14, tw, 6, 3);
        Box(g, C(0x515874), trackStart + (MaxScroll > 0 ? scroll / MaxScroll * (tw - barWidth) : 0), h - 14, barWidth, 6, 3);
    }
}
