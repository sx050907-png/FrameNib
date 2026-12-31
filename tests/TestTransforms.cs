// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio
{
    Point Knob(int n)
    {
        return Point.Round(pad.HandleLocation(n));
    }

    Point ResizePoint(int n, double factor)
    {
        PointF a = pad.HandleLocation(n), b = pad.HandleLocation((n + 1) % 4 + 1);
        return new Point((int)Math.Round(a.X + (a.X - b.X) * (factor - 1)), (int)Math.Round(a.Y + (a.Y - b.Y) * (factor - 1)));
    }

    Point TurnPoint(double degrees)
    {
        var b = GroupBounds();
        float zoom = pad.Width / (float)reel.W;
        double cx = (b.Left + b.Width * .5) * zoom, cy = (b.Top + b.Height * .5) * zoom;
        double a = degrees * Math.PI / 180, x = Knob(5).X - cx, y = Knob(5).Y - cy;
        return new Point((int)Math.Round(cx + x * Math.Cos(a) - y * Math.Sin(a)), (int)Math.Round(cy + x * Math.Sin(a) + y * Math.Cos(a)));
    }

    void TestTransforms()
    {
        LoadReel(new Reel(), "", false);
        ResetPaint();
        ExitSelect();
        Use(Tool.Brush);
        grid = onion = false;
        ClientSize = new Size(1440, 875);
        Arrange();
        TraceTest(Tool.Line, 100, 930, 1720, 930, 6);
        TraceTest(Tool.Oval, 600, 325, 1090, 650, 10);
        TraceTest(Tool.Brush, 740, 465, 745, 495, 8);
        reel.Current.marks[2].points[1] = new Node(745, 495, 19);
        TraceTest(Tool.Brush, 945, 465, 945, 495, 11);
        TraceTest(Tool.Line, 815, 550, 885, 550, 8);
        int blue = palette[4].ToArgb();
        FillAt(815, 416, blue);
        SelectTool();
        Filter(0);
        SetMode(1);
        pad.BeginPick(AtRaw(550, 250), true);
        pad.EndPick(AtRaw(1150, 725));
        CopyToNext();
        Check(reel.selected == 1 && SelectionCount == 5, "Copied subject with transform controls");
        ShotPic("subject.png");
        int n = undo.Count;
        for (int i = 1; i <= 4; i++)
        {
            var pt = Knob(i);
            var end = ResizePoint(i, 1.32);
            var box = GroupBounds();
            pad.BeginPick(pt, true);
            pad.StepHold(2600);
            pad.EndPick(pt);
            Check(!pad.MenuVisible && SelectionCount == 5 && undo.Count == n, "Grip tap harmless " + i);
            pad.BeginPick(pt, true);
            pad.PickMove(end);
            if (i == 3)
                ShotPic("drag-corner.png");
            pad.EndPick(end);
            var next = GroupBounds();
            Check(Math.Abs(next.Width / box.Width - 1.32) < .012 && Math.Abs(next.Height / box.Height - 1.32) < .012 && SelectionCount == 5 && undo.Count == n + 1, "Pen resize corner " + i);
            Check(Math.Abs((i == 1 || i == 4 ? next.Right - box.Right : next.Left - box.Left)) < .05 && Math.Abs((i <= 2 ? next.Bottom - box.Bottom : next.Top - box.Top)) < .05, "Opposite corner anchored " + i);
            Undo(false);
            SelectAllMarks();
        }

        var rot = Knob(5);
        var to = TurnPoint(32);
        pad.BeginPick(rot, true);
        pad.PickMove(to);
        ShotPic("turning.png");
        pad.EndPick(to);
        Check(SelectionCount == 5 && reel.Current.marks[0].points.Count > 8 && Pixel(845, 410) == blue, "Rotated oval and blue fill");
        ShotPic("turned.png");
        Undo(false);
        SelectAllMarks();
        rot = Knob(5);
        to = TurnPoint(90);
        pad.BeginPick(rot, true);
        pad.PickMove(to);
        pad.EndPick(to);
        Check(Math.Abs(GroupBounds().Height - 500) < .01 && Math.Abs(GroupBounds().Width - 335) < .01, "Quarter turn without distortion");
        Undo(false);
        SelectAllMarks();
        int countBefore = undo.Count;
        var oldBox = GroupBounds();
        pad.BeginPick(Knob(3), true);
        pad.PickMove(ResizePoint(3, .6));
        PressToolKey(Keys.Escape);
        Check(undo.Count == countBefore && GroupBounds() == oldBox && !pad.Editing && SelectionCount == 5, "Escape cancels scaling without undo noise");
        pad.BeginPick(Knob(5), true);
        pad.PickMove(TurnPoint(45));
        pad.CancelPick();
        Check(undo.Count == countBefore && GroupBounds() == oldBox, "Pen cancellation preserves the original");
        pad.BeginPick(Knob(3), false);
        pad.EndPick(ResizePoint(3, .5));
        Check(Math.Abs(GroupBounds().Width / oldBox.Width - .5) < .012 && reel.Current.marks[1].points[1].w > 9 && reel.Current.marks[1].points[1].w < 10, "Mouse shrink scales pressure");
        var root = reel.Current.marks[4].original;
        MoveBy(130, 0);
        pad.BeginPick(Knob(3), true);
        pad.EndPick(ResizePoint(3, 2));
        Check(reel.Current.marks[4].original == root && Pixel(975, 410) == blue && Math.Abs(GroupBounds().Width - 500) < 7, "Enlargement resamples original paint after move");
        Check(reel.shots[0].marks[1].points[0].x == 600 && reel.shots[0].marks[2].points[1].w == 19 && reel.shots[0].marks.Count == 6, "Earlier shot unaffected after scale and move");
        pad.BeginPick(Knob(5), true);
        pad.EndPick(TurnPoint(-27));
        var rotated = GroupBounds();
        var path = Path.Combine(home, "after-turn.gstory");
        reel.Write(path);
        Undo(false);
        Undo(true);
        SelectAllMarks();
        Check(GroupBounds() == rotated && Pixel(975, 410) == blue, "Rotation undo redo");
        LoadReel(Reel.Read(path), path, false);
        SelectAllMarks();
        Check(GroupBounds() == rotated && Pixel(975, 410) == blue && reel.Current.marks.All(m => m.points.Count > 0), "Reopened rotated paint and editable geometry");
        var saved = reel.Current.marks[0];
        CopyToNext();
        Check(SelectionCount == 5 && GroupBounds() == rotated && reel.Current.marks[0] != saved, "Re-copy transformed marks into a third shot");
        pad.ZoomAt(1.5f, AtRaw(990, 490));
        var zoomed = GroupBounds();
        pad.BeginPick(Knob(1), true);
        pad.EndPick(ResizePoint(1, .8));
        Check(Math.Abs(GroupBounds().Width / zoomed.Width - .8) < .012 && Math.Abs(GroupBounds().Right - zoomed.Right) < 1.5, "Zoomed-in corner drag in document coordinates");
        pad.ResetView();
        pad.Rebuild();
        ShowFocus();
        pad.BeginPick(Knob(5), true);
        pad.EndPick(TurnPoint(57));
        Check(SelectionCount == 5 && GroupBounds().Height > 200, "Turn in focused canvas");
        ShowFocus();
        ToggleSheet();
        var six = GroupBounds();
        pad.BeginPick(Knob(2), true);
        pad.EndPick(ResizePoint(2, .75));
        Check(tiled && pad == cells[2] && Math.Abs(GroupBounds().Width / six.Width - .75) < .03, "Resize in six-up cell");
        ToggleSheet();
        ExitSelect();
        LoadReel(new Reel(), "", false);
        TraceTest(Tool.Box, 350, 240, 930, 650, 8);
        TraceTest(Tool.Rubber, 580, 285, 620, 285, 17);
        TraceTest(Tool.Arrow, 370, 550, 690, 370, 4);
        TraceTest(Tool.Line, 1400, 115, 1400, 780, 10);
        FillAt(400, 400, blue);
        SelectTool();
        SetMode(1);
        Filter(0);
        SelectAllMarks();
        selected.Remove(3);
        var prior = reel.Current.marks[3];
        pad.BeginPick(Knob(5), true);
        pad.EndPick(TurnPoint(23));
        Check(SelectionCount == 4 && reel.Current.marks[0].points.Count == 5 && reel.Current.marks[1].tool == Tool.Rubber && prior == reel.Current.marks[3], "Rotated box, eraser and arrow keep unrelated stroke");
        pad.BeginPick(Knob(3), true);
        pad.EndPick(ResizePoint(3, 8));
        Check(GroupBounds().Right < 1921 && GroupBounds().Bottom < 1081 && reel.Current.marks[2].points.Count >= 2, "Scale bounded by document");
        reel.Write(path);
        Reel.Read(path);
        ExitSelect();
        LoadReel(new Reel(), "", false);
        FillAt(962, 540, blue);
        SelectTool();
        SelectAllMarks();
        Check(pad.ClientRectangle.Contains(Knob(5)) && Enumerable.Range(1, 4).All(i => pad.ClientRectangle.Contains(Knob(i))), "Handles usable at full canvas edges");
        pad.BeginPick(Knob(5), true);
        pad.EndPick(TurnPoint(90));
        reel.Write(path);
        Reel.Read(path);
        Check(GroupBounds().Width <= reel.W && GroupBounds().Height <= reel.H && Pixel(960, 540) == blue && Pixel(40, 40) == Color.White.ToArgb(), "Oversize rotation fits without lost pixels at edges");
        ExitSelect();
        LoadReel(new Reel(), "", false);
        var sample = Path.Combine(home, "plane.gstory");
        if (File.Exists(sample))
        {
            LoadReel(Reel.Read(sample), "纸飞机.gstory", false);
            SelectTool();
            Filter(0);
            SetMode(1);
            pad.BeginPick(AtRaw(98, 235), true);
            pad.EndPick(AtRaw(800, 917));
            int parts = SelectionCount;
            Check(parts > 10 && selected.Any(i => reel.Current.marks[i].tool == Tool.Bucket), "Storyboard figure selected with colour " + parts);
            ShotPic("actor-source.png");
            CopyToNext();
            MoveBy(435, 0);
            var before = GroupBounds();
            pad.BeginPick(Knob(2), true);
            pad.PickMove(ResizePoint(2, 1.24));
            ShotPic("actor-scale.png");
            pad.EndPick(ResizePoint(2, 1.24));
            Check(GroupBounds().Width > before.Width * 1.18 && SelectionCount == parts, "Copied figure enlarged with one drag");
            var endpoint = TurnPoint(-12);
            pad.BeginPick(Knob(5), true);
            pad.PickMove(endpoint);
            ShotPic("actor-turn.png");
            pad.EndPick(endpoint);
            Check(SelectionCount == parts && reel.selected == 5, "Turn copied character without losing the selection");
            ShotPic("actor-finish.png");
            reel.Write(path);
            var demo = Reel.Read(path);
            Check(demo.shots[5].marks.Count == parts && demo.shots[4].marks.Count > parts && demo.selected == 5, "Character practice file restored on shot six");
            ExitSelect();
            LoadReel(new Reel(), "", false);
        }
    }
}
