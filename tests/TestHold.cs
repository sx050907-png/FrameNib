// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Windows.Forms;

partial class Studio
{
    Point WPoint(int x, int y)
    {
        var a = pad.WheelRect;
        return new Point(a.Left + x * a.Width / 320, a.Top + y * a.Height / 360);
    }

    void DrawSection(string filename, Point pt, int w0, int h0)
    {
        using (Bitmap b = new Bitmap(pad.Width, pad.Height))
        {
            pad.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
            using (Bitmap part = b.Clone(new Rectangle(pt.X - w0 / 2, pt.Y - h0 / 2, w0, h0), PixelFormat.Format32bppArgb))
                part.Save(Path.Combine(home, filename), ImageFormat.Png);
        }
    }

    void TestHold()
    {
        LoadReel(new Reel(), "", false);
        Use(Tool.Brush);
        TestSettings();
        Point a = new Point(pad.Width / 2, pad.Height / 2);
        pad.StartDrawing(true, false);
        pad.BeginHold(a);
        pad.Put(a, .24f, null);
        pad.StepHold(70);
        Check(pad.Progress == 0 && !pad.MenuVisible, "Fast strokes have no ring");
        pad.StepHold(295);
        Check(pad.Progress == 0, "Ring hidden before 300ms");
        pad.StepHold(315);
        Check(pad.Progress > 0, "Ring visible after 300ms");
        pad.StepHold(600);
        Check(pad.Progress > .48 && pad.Progress < .52 && !pad.MenuVisible, "Halfway ring");
        DrawSection("ringhalf.png", a, 160, 160);
        pad.StepHold(899);
        Check(!pad.MenuVisible && pad.Progress > .99 && pad.Progress < 1, "No early open");
        pad.StepHold(900);
        Check(pad.MenuVisible && !pad.Busy && reel.Current.marks.Count == 0 && undo.Count == 0, "Long hold opens without ink or undo");
        Point eraser = WPoint(254, 143), brush = WPoint(160, 48), blue = WPoint(221, 318);
        pad.MenuEvent(eraser, Input.WM_POINTERUPDATE);
        Check(pad.Highlight == 2 && tool == Tool.Brush, "Hover while still down only previews");
        pad.MenuEvent(eraser, Input.WM_POINTERUP);
        Check(pad.MenuVisible && pad.Highlight == 2 && tool == Tool.Brush, "First lift does not select");
        ShotPic("hover-eraser.png");
        pad.MenuEvent(blue, Input.WM_POINTERUPDATE);
        Check(pad.Highlight == 24 && color != palette[4], "Swatch hover only");
        pad.MenuEvent(eraser, Input.WM_POINTERDOWN);
        pad.MenuEvent(brush, Input.WM_POINTERUPDATE);
        pad.MenuEvent(eraser, Input.WM_POINTERUP);
        Check(tool == Tool.Brush && pad.MenuVisible, "Slide back rejected");
        pad.MenuEvent(eraser, Input.WM_POINTERDOWN);
        pad.MenuEvent(eraser, Input.WM_POINTERUP);
        Check(tool == Tool.Rubber && !pad.MenuVisible, "Second deliberate tap selects");
        Use(Tool.Brush);
        pad.StartDrawing(true, false);
        pad.BeginHold(a);
        pad.Put(a, .4f, null);
        pad.StepHold(460);
        var b = new Point(a.X + 22, a.Y);
        pad.CheckDrift(b);
        pad.Put(b, .6f, null);
        pad.StepHold(1800);
        pad.Commit();
        Check(!pad.MenuVisible && pad.Progress == 0 && reel.Current.marks.Count == 1, "Drift cancels hold and preserves drawing");
        pad.StartDrawing(true, false);
        pad.BeginHold(a);
        pad.Put(a, .4f, null);
        pad.StepHold(350);
        pad.Commit();
        pad.StepHold(1520);
        Check(!pad.MenuVisible && pad.Progress == 0 && reel.Current.marks.Count == 2, "Short tap retained");
        holdMs = 1500;
        pad.StartDrawing(true, false);
        pad.BeginHold(a);
        pad.Put(a, .2f, null);
        pad.StepHold(1260);
        Check(!pad.MenuVisible && pad.Busy, "Longer setting");
        pad.CancelInput();
        pad.Commit();
        holdMs = 900;
        pad.StartDrawing(true, false);
        pad.BeginHold(a);
        pad.Put(a, .2f, null);
        Stopwatch sw = Stopwatch.StartNew();
        while (!pad.MenuVisible && sw.ElapsedMilliseconds < 2400)
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(3);
        }

        Check(pad.MenuVisible && sw.ElapsedMilliseconds >= 895 && sw.ElapsedMilliseconds < 2300, "Windows timer " + sw.ElapsedMilliseconds + "ms");
        pad.MenuEvent(a, Input.WM_POINTERUP);
        pad.ClosePalette();
    }
}
