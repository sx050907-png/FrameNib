// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Windows.Forms;

partial class Studio
{
    void TraceTest(Tool t, float ax, float ay, float bx, float by, float size)
    {
        Mark m = new Mark
        {
            tool = t,
            ink = palette[0].ToArgb(),
            width = size
        };
        m.points.Add(new Node(ax, ay, size));
        m.points.Add(new Node(bx, by, size));
        reel.Current.marks.Add(m);
    }

    int Pixel(int x, int y)
    {
        using (Bitmap b = reel.Current.Render(reel.W, reel.H, reel.W))
            return b.GetPixel(x, y).ToArgb();
    }

    void TestBucket()
    {
        LoadReel(new Reel(), "", false);
        grid = false;
        onion = false;
        Use(Tool.Brush);
        ShowPalette();
        var pt = WPoint(36, 318);
        pad.MenuEvent(pt, Input.WM_POINTERUPDATE);
        Check(pad.Highlight == 27, "Bucket hover");
        pad.MenuEvent(pt, Input.WM_POINTERDOWN);
        pad.MenuEvent(pt, Input.WM_POINTERUP);
        Check(tool == Tool.Bucket && !pad.MenuVisible, "Bucket selected");
        int red = palette[2].ToArgb(), blue = palette[4].ToArgb(), gold = palette[3].ToArgb(), white = Color.White.ToArgb(), ink = palette[0].ToArgb();
        TraceTest(Tool.Box, 240, 160, 1680, 920, 8);
        TraceTest(Tool.Line, 960, 160, 960, 920, 5);
        TraceTest(Tool.Oval, 1130, 300, 1540, 710, 7);
        pad.Rebuild();
        Stopwatch timer = Stopwatch.StartNew();
        FillAt(580, 420, blue);
        timer.Stop();
        Check(Pixel(580, 420) == blue && Pixel(1003, 200) == white && Pixel(233, 655) == white && Pixel(240, 370) == ink, "Isolated fill " + timer.ElapsedMilliseconds + " ms");
        FillAt(1340, 555, gold);
        FillAt(1050, 222, red);
        Check(Pixel(1340, 557) == gold && Pixel(1050, 222) == red && Pixel(960, 288) == ink, "Nested region with linework intact");
        ShotPic("bucket.png");
        ShowPalette();
        ShotPic("bucket-wheel.png");
        pad.ClosePalette();
        int cnt = reel.Current.marks.Count;
        FillAt(240, 360, red);
        FillAt(540, 380, blue);
        Check(cnt == reel.Current.marks.Count, "Ink and redundant taps ignored");
        FillAt(540, 380, red);
        Check(Pixel(550, 350) == red, "Recolour");
        Undo(false);
        Check(Pixel(550, 350) == blue, "Undo fill");
        Undo(true);
        Check(Pixel(550, 350) == red, "Redo fill");
        Add(true);
        FillAt(400, 280, blue);
        Check(Pixel(500, 279) == blue, "New shot repaint");
        Jump(0);
        Check(Pixel(500, 279) == red, "Original fill retained");
        string file = Path.Combine(home, "colored.gstory");
        reel.Write(file);
        LoadReel(Reel.Read(file), "", false);
        Check(Pixel(550, 350) == red && Pixel(1300, 455) == gold, "Fill save and load");
        if (File.Exists(Path.Combine(home, "pulses.wav")))
        {
            var movie = reel.Copy();
            movie.Sound = SoundClip.Import(Path.Combine(home, "pulses.wav"));
            movie.offset = 6;
            movie.Write(Path.Combine(home, "colored-sound.gstory"));
            movie = Reel.Read(Path.Combine(home, "colored-sound.gstory"));
            Check(movie.Sound != null && movie.Total == 126 && movie.shots[0].marks.Count == cnt + 1 && movie.shots[1].marks.Count == cnt + 2, "Combined audio and filled shots");
            Publish(movie, 0, Path.Combine(home, "colored.mp4"));
            Publish(movie, 3, Path.Combine(home, "colored.html"));
        }

        Publish(reel, 1, Path.Combine(home, "painted.png"));
        using (Bitmap b = new Bitmap(Path.Combine(home, "painted.png")))
            Check(b.GetPixel(400, 400).ToArgb() == red, "Fill PNG export");
        TraceTest(Tool.Rubber, 1170, 532, 1520, 532, 36);
        Check(Pixel(1400, 532) == white, "Erase fill");
        FillAt(1400, 532, blue);
        Check(Pixel(1400, 532) == blue && Pixel(1400, 600) == gold, "Repaint erasure");
        LoadReel(new Reel(), "", false);
        TraceTest(Tool.Line, 867, 0, 867, 539, 2);
        TraceTest(Tool.Line, 867, 543, 867, 1080, 2);
        FillAt(100, 400, red);
        Check(Pixel(1300, 550) == red, "Open outline joins both sides");
        Undo(false);
        SetGap(2);
        FillAt(100, 400, blue);
        Check(Pixel(1200, 550) == white && Pixel(250, 600) == blue, "Gap protection");
        TraceTest(Tool.Rubber, 840, 400, 920, 400, 30);
        FillAt(980, 400, gold);
        Check(Pixel(867, 400) == gold && Pixel(867, 350) == ink, "Eraser removes only intended contour");
        LoadReel(new Reel(), "", false);
        SetGap(0);
        TraceTest(Tool.Oval, 310, 172, 1600, 909, 1);
        FillAt(700, 400, red);
        Check(Pixel(30, 30) == white && Pixel(700, 480) == red, "Thin ellipse barrier");
        var mid = new Point(pad.Width / 2, pad.Height / 2);
        pad.ZoomAt(3, mid);
        color = palette[4];
        pad.StartDrawing(true, false);
        pad.Put(mid, 1, null);
        pad.Commit();
        Check(Pixel(780, 480) == blue && Pixel(30, 30) == white, "Zoomed pen fill");
        int original = reel.Current.marks.Count;
        pad.StartDrawing(true, false);
        pad.BeginHold(mid);
        pad.Put(mid, 1, null);
        pad.StepHold(970);
        Check(reel.Current.marks.Count == original && pad.MenuVisible, "No fill on wheel opening");
        pad.ClosePalette();
        LoadReel(new Reel(), "", false);
        Use(Tool.Brush);
    }
}
