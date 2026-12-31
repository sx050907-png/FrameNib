// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Windows.Forms;

partial class Studio
{
    Point AtRaw(int x, int y)
    {
        float k = pad.Width / (float)reel.W;
        return new Point((int)Math.Round(x * k), (int)Math.Round(y * k));
    }

    void TestPaint()
    {
        LoadReel(new Reel(), "", false);
        ResetPaint();
        Use(Tool.Bucket);
        color = palette[4];
        pad.StartDrawing(true, false);
        pad.Put(AtRaw(500, 400), .75f, null);
        pad.Put(AtRaw(760, 400), .75f, null);
        pad.Commit();
        Check(Pixel(622, 400) == color.ToArgb() && Pixel(960, 400) == Color.White.ToArgb(), "Bucket drag paints locally");
        LoadReel(new Reel(), "", false);
        int red = palette[2].ToArgb(), blue = palette[4].ToArgb();
        int ink = palette[0].ToArgb(), white = Color.White.ToArgb();
        color = palette[0];
        ResetPaint();
        Use(Tool.Brush);
        TraceTest(Tool.Line, 960, 100, 960, 980, 5);
        pad.Rebuild();
        Use(Tool.Tint);
        color = palette[2];
        sizes[(int)Tool.Tint] = 140;
        pad.StartDrawing(true, false);
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 150; i++)
            pad.Put(AtRaw(230 + i * 10, 540), .96f, null);
        sw.Stop();
        pad.Commit();
        Check(Pixel(250, 538) == red && Pixel(930, 540) == red && Pixel(960, 540) == ink && Pixel(1033, 540) == white && Pixel(1520, 530) == white && Pixel(500, 440) == white, "Tint respects open ink wall; 150 calls " + sw.ElapsedMilliseconds + " ms");
        pad.StartDrawing(true, false);
        pad.Put(AtRaw(560, 540), 1, null);
        pad.Put(AtRaw(530, 850), 1, null);
        pad.Commit();
        Check(Pixel(530, 778) == red, "Colour brush crosses earlier paint");
        paintOpacity = 50;
        color = palette[4];
        pad.StartDrawing(false, false);
        pad.Put(AtRaw(1450, 350), 1, null);
        pad.Put(AtRaw(1450, 775), 1, null);
        pad.Put(AtRaw(1450, 350), 1, null);
        pad.Commit();
        int c1 = Pixel(1450, 551);
        Check(c1 != blue && c1 == Pixel(1450, 708) && Math.Abs(Color.FromArgb(c1).R - 191) <= 2, "Consistent 50 percent coverage in overlapping passes");
        pad.StartDrawing(false, false);
        pad.Put(AtRaw(1450, 450), 1, null);
        pad.Commit();
        Check(Pixel(1450, 455) != c1 && Pixel(1450, 680) == c1, "Separate strokes build opacity");
        Undo(false);
        Check(Pixel(1450, 455) == c1, "Undo whole paint stroke");
        string file = Path.Combine(home, "tint.gstory");
        reel.Write(file);
        LoadReel(Reel.Read(file), "", false);
        Check(Pixel(1450, 455) == c1 && Pixel(230, 540) == red, "Tint reload");
        ShotPic("tint.png");
        int old = reel.Current.marks.Count;
        pad.StartDrawing(true, false);
        var p = AtRaw(555, 555);
        pad.BeginHold(p);
        pad.Put(p, .5f, null);
        pad.StepHold(920);
        pad.ClosePalette();
        Check(old == reel.Current.marks.Count, "Tint long press no unwanted colour");
        LoadReel(new Reel(), "", false);
        Use(Tool.Bucket);
        ResetPaint();
        TraceTest(Tool.Box, 660, 166, 1180, 895, 5);
        FillAt(920, 518, Color.FromArgb(250, 250, 250).ToArgb());
        FillAt(150, 310, white);
        tolerance = 6;
        connectedFill = true;
        FillAt(150, 310, red);
        Check(Pixel(920, 518) != red && Pixel(45, 45) == red, "Contiguous bucket");
        Undo(false);
        tolerance = 2;
        connectedFill = false;
        FillAt(150, 310, blue);
        Check(Pixel(920, 518) != blue && Pixel(45, 45) == blue, "Low tolerance global match");
        Undo(false);
        tolerance = 6;
        FillAt(150, 310, blue);
        Check(Pixel(920, 518) == blue && Pixel(45, 45) == blue && Pixel(660, 450) == ink, "Global higher tolerance preserves ink");
        Undo(false);
        paintOpacity = 50;
        FillAt(150, 310, blue);
        Check(Pixel(45, 45) == c1, "Bucket opacity");
        ShotPic("tolerance.png");
        Gesture(alphaLeft, 80, alphaLeft + alphaWidth, 80);
        Check(paintOpacity == 100, "Opacity slider");
        Gesture(tintSizeLeft, 90, tintSizeLeft + tintSizeW, 90);
        Check(tolerance == 255, "Tolerance slider");
        ResetPaint();
        color = palette[0];
        Use(Tool.Brush);
        LoadReel(new Reel(), "", false);
        ToggleSheet();
        Check(tiled && cells[2].Left == cells[0].Left && cells[3].Top == cells[0].Top, "Sheet column order");
        SelectCell(cells[4]);
        Check(reel.selected == 4 && reel.shots.Count == 5 && reel.frame == 192, "Blank tile activation");
        Use(Tool.Tint);
        color = palette[4];
        pad.StartDrawing(false, false);
        pad.Put(AtRaw(960, 540), 1, null);
        pad.Commit();
        Check(Pixel(960, 540) == blue, "Fifth panel painted");
        SelectCell(cells[1]);
        Check(Pixel(960, 540) == white, "Independent pages");
        Seek(193, true);
        Check(pad == cells[4] && Pixel(960, 540) == blue, "Follow timeline to exact panel");
        ShowFocus();
        Check(pad == cells[0] && reel.selected == 4 && !tiled, "Focus fifth shot");
        ShowFocus();
        Check(tiled && pad == cells[4] && reel.selected == 4, "Restore sheet after focus");
        PageJump(1);
        Check(reel.shots.Count == 7 && reel.selected == 6, "Page 2");
        PageJump(-1);
        Check(reel.selected == 0, "Back to page 1");
        string page = Path.Combine(home, "page.png");
        Publish(reel, 4, page);
        using (Bitmap b = new Bitmap(page))
        {
            Check(b.GetPixel(46 + 1280 + 132 + 640, 46 + 720 + 10 + 360).ToArgb() == blue, "Clean sheet export");
        }

        ClientSize = new Size(1080, 672);
        Arrange();
        ShotPic("tiny-tint.png");
        ClientSize = new Size(1920, 1030);
        Arrange();
        sheets = false;
        ResetPaint();
        Use(Tool.Brush);
        LoadReel(new Reel(), "", false);
    }
}
