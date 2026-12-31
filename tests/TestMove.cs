// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;

partial class Studio
{
    void TestMove()
    {
        sheets = false;
        LoadReel(new Reel(), "", false);
        Use(Tool.Brush);
        TraceTest(Tool.Line, 190, 200, 450, 200, 9);
        TraceTest(Tool.Oval, 690, 150, 1100, 520, 10);
        TraceTest(Tool.Line, 20, 710, 1690, 710, 5);
        TraceTest(Tool.Brush, 764, 390, 917, 400, 5);
        reel.Current.marks[3].points[1] = new Node(917, 400, 16);
        FillAt(830, 280, palette[4].ToArgb());
        var original = reel.Current;
        Add(true);
        SelectTool();
        SetMode(0);
        int ink = palette[0].ToArgb(), blue = palette[4].ToArgb(), paper = Color.White.ToArgb();
        Point a = AtRaw(300, 200), b = AtRaw(365, 351);
        pad.BeginPick(a, true);
        pad.PickMove(b);
        Check(pad.Editing && SelectionCount == 1 && selected.Contains(0), "Pick thin line");
        pad.EndPick(b);
        Check(Pixel(300, 200) == paper && Pixel(350, 351) == ink && original.marks[0].points[0].x == 190, "Moved line isolated from original shot");
        Undo(false);
        Check(Pixel(300, 200) == ink, "Move undo");
        Undo(true);
        Check(Pixel(350, 351) == ink, "Move redo");
        SetMode(1);
        a = AtRaw(605, 110);
        b = AtRaw(1170, 760);
        pad.BeginPick(a, true);
        pad.PickMove(b);
        pad.EndPick(b);
        Check(SelectionCount == 3 && selected.Contains(1) && selected.Contains(3) && selected.Contains(4) && !selected.Contains(2), "Select group including paint but not crossing stroke");
        ShotPic("selected.png");
        a = AtRaw(845, 245);
        b = AtRaw(1300, 325);
        pad.BeginPick(a, true);
        pad.PickMove(b);
        ShotPic("move-preview.png");
        pad.EndPick(b);
        Check(Pixel(790, 300) == paper && Pixel(1290, 360) == blue && reel.Current.marks[3].points[1].w == 16, "Move painted group preserves thickness");
        Check(Pixel(810, 710) == ink && original.marks[1].points[0].x == 690, "Unselected marks unchanged");
        int keep = undo.Count;
        pad.BeginPick(b, true);
        pad.PickMove(a);
        pad.CancelPick();
        Check(undo.Count == keep && Pixel(1290, 360) == blue, "Drag cancel");
        string file = Path.Combine(home, "move.gstory");
        reel.Write(file);
        Reel loaded = Reel.Read(file);
        LoadReel(loaded, "", false);
        Check(Pixel(1290, 360) == blue && Pixel(790, 300) == paper, "Translated geometry round trip");
        SetMode(2);
        a = AtRaw(1110, 170);
        pad.BeginPick(a, true);
        foreach (Point p in new Point[]
        {
            AtRaw(1680, 165),
            AtRaw(1710, 403),
            AtRaw(1600, 640),
            AtRaw(1150, 650),
            AtRaw(1075, 380),
            a
        }

        )
            pad.PickMove(p);
        pad.EndPick(a);
        Check(SelectionCount == 3, "Freehand lasso");
        Filter(2);
        SetMode(0);
        a = AtRaw(1330, 310);
        pad.BeginPick(a, true);
        pad.EndPick(a);
        Check(SelectionCount == 1 && selected.Contains(4), "Paint-only filter");
        MoveBy(5000, 6000);
        RectangleF lim = GroupBounds();
        Check(lim.Right <= 1920 && lim.Bottom <= 1080, "Clip at sheet edge");
        MoveBy(-10000, -10000);
        Check(GroupBounds().Left >= 0 && GroupBounds().Top >= 0, "Clip negative");
        reel.Write(file);
        Reel.Read(file);
        Undo(false);
        Undo(false);
        Filter(1);
        SelectAllMarks();
        Check(SelectionCount == 4 && !selected.Contains(4), "Ink-only filter");
        Deselect();
        a = AtRaw(300, 350);
        pad.BeginPick(a, false);
        pad.EndPick(a);
        extend = true;
        b = AtRaw(440, 710);
        pad.BeginPick(b, false);
        pad.EndPick(b);
        Check(SelectionCount == 2, "Multiple selection");
        pad.BeginPick(b, false);
        pad.EndPick(b);
        extend = false;
        Check(SelectionCount == 1, "Remove from selection");
        float x0 = reel.Current.marks[0].points[0].x;
        MoveKeys(Keys.Shift | Keys.Right);
        MoveKeys(Keys.Left);
        Check(reel.Current.marks[0].points[0].x == x0 + 9, "Pixel nudging");
        Deselect();
        Filter(0);
        SetMode(0);
        ToggleSheet();
        Jump(0);
        a = AtRaw(240, 200);
        b = AtRaw(220, 302);
        pad.BeginPick(a, true);
        pad.EndPick(b);
        Check(SelectionCount == 1, "Move in six-up view");
        ShowFocus();
        Check(SelectionCount == 1, "Selection retained when focusing");
        ShowFocus();
        Jump(1);
        Check(SelectionCount == 0, "Selection resets across shots");
        ExitSelect();
        ToggleSheet();
        LoadReel(new Reel(), "", false);
        string sample = Path.Combine(home, "plane.gstory");
        if (File.Exists(sample))
        {
            LoadReel(Reel.Read(sample), "纸飞机.gstory", false);
            grid = false;
            onion = false;
            SelectTool();
            SetMode(1);
            a = AtRaw(21, 9);
            b = AtRaw(526, 274);
            pad.BeginPick(a, true);
            pad.PickMove(b);
            pad.EndPick(b);
            int planeParts = SelectionCount;
            Check(planeParts == 6, "Paper plane group");
            ShotPic("plane-before.png");
            a = AtRaw(302, 142);
            b = AtRaw(865, 175);
            pad.BeginPick(a, true);
            pad.PickMove(b);
            pad.EndPick(b);
            Check(SelectionCount == planeParts && GroupBounds().Left > 600, "Paper plane translated with its colour");
            ShotPic("plane-after.png");
            Publish(reel, 1, Path.Combine(home, "demo-new.png"));
            Undo(false);
            Publish(reel, 1, Path.Combine(home, "demo-old.png"));
            ExitSelect();
            LoadReel(new Reel(), "", false);
        }
    }
}
