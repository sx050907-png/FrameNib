// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Studio
{
    void PressToolKey(Keys key)
    {
        Message m = new Message();
        ProcessCmdKey(ref m, key);
    }

    void ClickHit(string id)
    {
        Hit btn = hits.Last(z => z.name == id);
        int x = btn.bounds.X + btn.bounds.Width / 2, y = btn.bounds.Y + btn.bounds.Height / 2;
        Gesture(x, y, x, y);
    }

    void TestWidthsAndDelete()
    {
        sheets = false;
        LoadReel(new Reel(), "", false);
        ExitSelect();
        Use(Tool.Rubber);
        ClientSize = new Size(1440, 880);
        Arrange();
        SetPixels(96, true);
        ShotPic("erase-bar.png");
        int l = sizeStart, r = sizeEnd;
        Gesture(l, 90, r, 90);
        Check(SizeOf(tool) == 480, "Eraser slider maximum");
        Gesture(r, 90, l, 90);
        Check(SizeOf(tool) == 1, "Eraser slider minimum");
        SetPixels(120, true);
        TraceTest(Tool.Line, 120, 510, 1560, 510, 8);
        pad.Rebuild();
        pad.StartDrawing(true, false);
        pad.Put(AtRaw(710, 510), .2f, null);
        pad.Commit();
        Check(Pixel(711, 510) == Color.White.ToArgb() && Pixel(615, 510) == palette[0].ToArgb(), "Actual erasure footprint");
        ShotPic("erase-bar.png");
        ShowPalette();
        ShotPic("wheel-width.png");
        Point plus = WPoint(287, 251);
        pad.MenuEvent(plus, Input.WM_POINTERDOWN);
        pad.MenuEvent(plus, Input.WM_POINTERUP);
        Check(pad.MenuVisible && SizeOf(tool) > 120, "Wheel up without dismissal");
        Point minus = WPoint(33, 251);
        pad.MenuEvent(minus, Input.WM_POINTERDOWN);
        pad.MenuEvent(minus, Input.WM_POINTERUP);
        Check(pad.MenuVisible && SizeOf(tool) < 134, "Wheel down without dismissal");
        pad.ClosePalette();
        SetPixels(86, true);
        Use(Tool.Brush);
        SetPixels(12, true);
        PressToolKey(Keys.OemCloseBrackets);
        Check(SizeOf(tool) > 12, "Keyboard increase");
        PressToolKey(Keys.OemOpenBrackets);
        Check(SizeOf(tool) == 12, "Keyboard decrease");
        Use(Tool.Tint);
        SetPixels(89, true);
        ShotPic("tint-bar.png");
        ClickHit("widthUp");
        Check(SizeOf(tool) > 89, "Tint tap adjust");
        SetPixels(74, true);
        Use(Tool.Line);
        SetPixels(6, true);
        Use(Tool.Wide);
        SetPixels(47, true);
        float[] expect = (float[])sizes.Clone();
        for (int i = 0; i < sizes.Length; i++)
            sizes[i] = 1;
        LoadWidths();
        Check(sizes.SequenceEqual(expect), "Independent tool sizes saved and restored");
        Use(Tool.Rubber);
        Check(SizeOf(tool) == 86, "Eraser persisted across tools");
        ShowFocus();
        ShotPic("focus-width.png");
        ClickHit("focusDown");
        Check(SizeOf(tool) < 86, "Focus size button");
        ShowFocus();
        ClientSize = new Size(1080, 670);
        Arrange();
        Use(Tool.Tint);
        ShotPic("small-tint.png");
        Use(Tool.Brush);
        ShotPic("small-width.png");
        LoadReel(new Reel(), "", false);
        TraceTest(Tool.Box, 150, 130, 780, 820, 10);
        TraceTest(Tool.Line, 1100, 150, 1400, 680, 12);
        FillAt(350, 350, palette[4].ToArgb());
        Add(true);
        SelectTool();
        SetMode(0);
        Filter(1);
        var a = AtRaw(1100, 150);
        pad.BeginPick(a, true);
        pad.EndPick(a);
        Check(SelectionCount == 1, "Select stroke for deletion");
        ShotPic("small-delete.png");
        PressToolKey(Keys.Delete);
        Check(reel.Current.marks.Count == 2 && reel.shots.Count == 2 && reel.shots[0].marks.Count == 3 && SelectionCount == 0, "Delete isolated to selected stroke");
        int before = undo.Count;
        PressToolKey(Keys.Delete);
        PressToolKey(Keys.Back);
        Check(reel.shots.Count == 2 && reel.Current.marks.Count == 2 && undo.Count == before, "No selection no action");
        PressToolKey(Keys.Control | Keys.Z);
        Check(reel.Current.marks.Count == 3, "Recover deleted stroke");
        PressToolKey(Keys.Control | Keys.Y);
        Check(reel.Current.marks.Count == 2, "Redo delete");
        Undo(false);
        ClientSize = new Size(1450, 895);
        Arrange();
        Filter(0);
        SetMode(1);
        pad.BeginPick(AtRaw(100, 80), true);
        pad.EndPick(AtRaw(880, 940));
        Check(SelectionCount == 2, "Box selection line and fill");
        notice = "";
        ShotPic("delete-bar.png");
        ClickHit("deleteSelected");
        Check(reel.Current.marks.Count == 1 && reel.Current.marks[0].tool == Tool.Line, "Pen button deletes selection together");
        string saved = Path.Combine(home, "deleted.gstory");
        reel.Write(saved);
        var loaded = Reel.Read(saved);
        Check(loaded.Current.marks.Count == 1 && loaded.shots[0].marks.Count == 3, "Deletion round trip");
        Undo(false);
        Filter(2);
        SelectAllMarks();
        ShowFocus();
        ShotPic("focus-delete.png");
        ClickHit("focusDelete");
        Check(reel.Current.marks.Count == 2 && !reel.Current.marks.Any(z => z.tool == Tool.Bucket), "Focus deletes fill only");
        Undo(false);
        ShowFocus();
        SetMode(2);
        Filter(1);
        pad.BeginPick(AtRaw(70, 60), true);
        pad.PickMove(AtRaw(855, 60));
        pad.PickMove(AtRaw(855, 920));
        pad.PickMove(AtRaw(70, 920));
        pad.EndPick(AtRaw(70, 60));
        Check(SelectionCount == 1, "Lasso selection line");
        PressToolKey(Keys.Back);
        Check(reel.Current.marks.Count == 2 && reel.Current.marks.Any(z => z.tool == Tool.Bucket), "Backspace preserves unselected fill");
        Undo(false);
        SetMode(0);
        Filter(0);
        extend = true;
        foreach (Point pt in new[]
        {
            AtRaw(500, 130),
            AtRaw(1100, 150)
        }

        )
        {
            pad.BeginPick(pt, true);
            pad.EndPick(pt);
        }

        Check(SelectionCount == 2, "Multi-select for delete");
        ShotPic("multi-delete.png");
        ClickHit("trackDeleteSelection");
        Check(reel.shots.Count == 2 && reel.Current.marks.Count == 1 && reel.Current.marks[0].tool == Tool.Bucket, "Timeline trash in selection mode protects shot");
        Undo(false);
        SelectAllMarks();
        PressToolKey(Keys.Delete);
        Check(reel.shots.Count == 2 && reel.Current.marks.Count == 0, "All selected cleared but shot kept");
        Undo(false);
        Play();
        PressToolKey(Keys.Delete);
        Stop(true);
        Check(reel.shots.Count == 2 && reel.Current.marks.Count == 3, "Playback protects shot");
        ExitSelect();
        LoadReel(new Reel(), "", false);
    }
}
