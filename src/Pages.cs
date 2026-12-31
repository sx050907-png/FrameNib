// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;

partial class Studio
{
    Pad[] cells = new Pad[6];
    Rectangle[] bounds = new Rectangle[6];
    bool sheets;
    bool tiled
    {
        get
        {
            return sheets && !focusView && reel.W >= reel.H;
        }
    }

    int ActivePage
    {
        get
        {
            return reel.selected / 6;
        }
    }

    int baseShot
    {
        get
        {
            return ActivePage * 6;
        }
    }

    void SetupPads()
    {
        sheets = false;
        for (int i = 0; i < 6; i++)
        {
            cells[i] = new Pad(this);
            cells[i].slot = i;
            cells[i].Visible = i == 0;
            Controls.Add(cells[i]);
        }

        pad = cells[0];
    }

    public bool CurrentPad(Pad control)
    {
        return control == pad;
    }

    public bool SelectCell(Pad control)
    {
        if (control == pad)
            return true;
        if (!tiled || pad.Busy || Array.IndexOf(cells, control) < 0)
            return false;
        int index = baseShot + control.slot;
        EndEdit();
        Stop(false);
        pad.ClosePalette();
        if (index >= reel.shots.Count && picking)
        {
            Deselect();
            Say("空格还没有笔画");
            return false;
        }

        if (index >= reel.shots.Count)
        {
            History();
            while (reel.shots.Count <= index)
                reel.shots.Add(new Shot { frames = 2 * reel.Fps });
            Dirty();
        }

        reel.selected = index;
        reel.frame = reel.Start(index);
        EnsureVisible();
        Sync();
        RefreshPads();
        Invalidate();
        return true;
    }

    void ToggleSheet()
    {
        if (reel.W < reel.H)
        {
            Say("六格视图适合横屏或方形工程");
            return;
        }

        EndEdit();
        Stop(false);
        pad.ClosePalette();
        pad.ResetView();
        focusView = false;
        sheets = !sheets;
        Arrange();
        Invalidate();
    }

    void PageJump(int delta)
    {
        int i = baseShot + delta * 6;
        if (i < 0)
            return;
        if (i < reel.shots.Count)
        {
            Jump(i);
            return;
        }

        Change(delegate
        {
            while (reel.shots.Count <= i)
                reel.shots.Add(new Shot { frames = reel.Fps * 2 });
            reel.selected = i;
            reel.frame = reel.Start(i);
        });
    }

    void ArrangePads(int left, int right, int availW, int availH)
    {
        if (tiled)
        {
            int gap = 29, sep = 5;
            float ratio = reel.W / (float)reel.H;
            int cellH = Math.Min((availH - 2 * sep) / 3, (int)((availW - gap) / 2 / ratio));
            int cellW = (int)Math.Round(cellH * ratio);
            int full = cellW * 2 + gap;
            int start = left + (right - left - full) / 2, yy = canvasTop + 14;
            paperRect = new Rectangle(start, yy, full, 3 * cellH + 2 * sep);
            for (int i = 0; i < 6; i++)
                bounds[i] = new Rectangle(start + i / 3 * (cellW + gap), yy + i % 3 * (cellH + sep), cellW, cellH);
        }
        else
            bounds[0] = paperRect;
        RefreshPads();
    }

    void RefreshPads()
    {
        int selected = tiled ? reel.selected % 6 : 0;
        Pad next = cells[selected];
        if (next != pad)
        {
            pad.ClosePalette();
            pad.ForgetTint();
            pad.ResetView();
            pad = next;
            pad.ResetView();
        }

        for (int i = 0; i < 6; i++)
        {
            Pad c = cells[i];
            bool used = tiled || i == 0;
            if (!used)
            {
                c.Visible = false;
                c.ForgetTint();
                continue;
            }

            c.Bounds = Real(bounds[i]);
            c.Visible = true;
            c.Cursor = hand ? Cursors.Hand : picking ? Cursors.Default : Cursors.Cross;
            if (c == pad)
            {
                c.Rebuild();
                continue;
            }

            int index = baseShot + i;
            c.ShowStatic(index < reel.shots.Count ? reel.shots[index] : null);
        }

        Invalidate();
    }

    void DrawCells(Graphics g)
    {
        if (!tiled)
            return;
        Box(g, chrome, paperRect.X - 12, paperRect.Y - 9, paperRect.Width + 24, paperRect.Height + 18, 1);
        for (int i = 0; i < 6; i++)
        {
            Rectangle b = bounds[i];
            Box(g, C(0x141416), b.Left - 2, b.Top - 2, b.Width + 4, b.Height + 4);
        }

        Rectangle active = bounds[reel.selected % 6];
        Box(g, accent, active.Left - 5, active.Top - 5, active.Width + 10, active.Height + 10);
    // Child surfaces occupy the interiors, so only the frame is visible.
    }

    void PageButtons(Graphics g)
    {
        Btn(g, "pages", "", 371, 10, 42, 38, ToggleSheet, "六格 / 单镜   V", 1, tiled, reel.W >= reel.H, "sheets");
        if (tiled)
        {
            Btn(g, "pageBack", "", 418, 10, 29, 38, delegate
            {
                PageJump(-1);
            }, "上一页", 0, false, ActivePage > 0, "left");
            T(g, (ActivePage + 1) + " / " + ((reel.shots.Count + 5) / 6), 449, 10, 63, 38, 14, muted, true, 1, true);
            Btn(g, "pageNext", "", 514, 10, 34, 38, delegate
            {
                PageJump(1);
            }, baseShot + 6 < reel.shots.Count ? "下一页" : "新一页，自动补上中间空镜", 0, false, true, baseShot + 6 < reel.shots.Count ? "right" : "plus");
        }
    }

    public static Bitmap SheetBitmap(Reel data, int page)
    {
        int cw = 1280, ch = (int)Math.Round(cw * data.H / (double)data.W), margin = 46, gutter = 132, edge = 10;
        Bitmap result = new Bitmap(cw * 2 + gutter + 2 * margin, ch * 3 + edge * 2 + 2 * margin, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(result))
        {
            g.Clear(C(0x828282));
            for (int i = 0; i < 6; i++)
            {
                int shot = page * 6 + i, x = margin + (i / 3) * (cw + gutter), y = margin + (i % 3) * (ch + edge);
                Box(g, C(0x111111), x - edge, y - edge, cw + 2 * edge, ch + 2 * edge);
                Box(g, Color.White, x, y, cw, ch);
                if (shot < data.shots.Count)
                    using (Bitmap tile = data.shots[shot].Render(cw, ch, data.W))
                        g.DrawImageUnscaled(tile, x, y);
            }
        }

        return result;
    }
}

partial class Pad
{
    public int slot;
    Shot shown;
    int shownVersion = -1;
    public void ShowStatic(Shot s)
    {
        if (sheet != null && shown == s && sheet.Width == Width && sheet.Height == Height && shownVersion == (s == null ? 0 : s.version))
            return;
        ClosePalette();
        ForgetTint();
        ResetView();
        if (painter != null)
        {
            painter.Dispose();
            painter = null;
        }

        if (sheet != null)
            sheet.Dispose();
        if (ghost != null)
        {
            ghost.Dispose();
            ghost = null;
        }

        sheet = (s ?? new Shot()).Render(Width, Height, app.reel.W);
        shown = s;
        shownVersion = s == null ? 0 : s.version;
        Invalidate();
    }
}
