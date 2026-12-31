// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
partial class Studio
{
    void TestDurations()
    {
        ClientSize = new Size(1080, 670);
        LoadReel(new Reel(), "", false);
        Add(false);
        Add(false);
        Jump(1);
        var sound = new SoundClip("test", new byte[192000], Guid.NewGuid());
        reel.Sound = sound;
        reel.offset = 15;
        TraceTest(Tool.Line, 40, 100, 750, 820, 12);
        ShotPic("duration-small.png");
        int n = undo.Count;
        int[] lengths = {12, 24, 48, 72, 120};
        for (int i = 0; i < lengths.Length; i++)
        {
            ClickHit("duration" + i);
            Check(reel.Current.frames == lengths[i] && reel.Start(2) == 48 + lengths[i], "Preset " + i + " retimes following cut");
        }
        Check(undo.Count == n + 5 && reel.shots[0].frames == 48 && reel.shots[2].frames == 48, "Presets isolate current shot");
        ClickHit("p1");
        Check(reel.Current.frames == 121, "Add a frame");
        ClickHit("m1");
        Check(reel.Current.frames == 120, "Remove a frame");
        ClickHit("duration2");
        int edge = FX(reel.Start(2)) - 16, y = rowY + 20;
        n = undo.Count;
        Gesture(edge, y, edge + 1, y);
        Check(undo.Count == n && reel.Current.frames == 48, "Pen jitter ignored on edge");
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, edge, y, 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 1, edge + 112, y, 0));
        Check(reel.Current.frames == 72 && undo.Count == n, "Duration drag preview");
        ShotPic("duration-drag.png");
        PressToolKey(Keys.Escape);
        Check(reel.Current.frames == 48 && drag == "" && undo.Count == n, "Cancel duration drag");
        Gesture(edge, y, edge - 56, y);
        Check(reel.Current.frames == 36 && undo.Count == n + 1 && reel.Start(2) == 84, "Trim shot once with wide handle");
        Check(reel.Current.marks.Count == 1 && reel.Sound == sound && reel.offset == 15, "Trimming retains art and soundtrack");
        Undo(false);
        Check(reel.Current.frames == 48 && reel.selected == 1, "Trim undo");
        Undo(true);
        Check(reel.Current.frames == 36 && reel.selected == 1, "Trim redo");
        string path = Path.Combine(home, "duration.gstory");
        reel.Write(path);
        var loaded = Reel.Read(path);
        Check(loaded.Current.frames == 36 && loaded.offset == 15 && loaded.PictureFrames == 132, "Durations restored on reopen");
        reel.Fps = 25;
        ShotPic("duration-25.png");
        ClickHit("duration0");
        Check(reel.Current.frames == 13, "Half-second at 25fps rounds to nearest whole frame");
        LengthTo(0);
        Check(reel.Current.frames == 1, "One frame minimum");
        LoadReel(new Reel(), "", false);
    }
}
