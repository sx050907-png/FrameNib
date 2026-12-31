// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;

partial class Studio
{
    void CheckClipBar()
    {
        using (Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height))
        using (Graphics g = Graphics.FromImage(b))
            DrawUI(g);
        foreach (string name in new[]
        {
            "copyPens",
            "pastePens",
            "nextPens",
            focusView ? "focusDelete" : "deleteSelected",
            focusView ? "fExit" : "full"
        }

        )
        {
            var hit = hits.Single(hh => hh.name == name);
            if (hit.bounds.Right > (focusView ? w - 166 : ins) || hit.bounds.Left < (focusView ? 266 : 95) || hits.Any(t => t != hit && t.bounds.IntersectsWith(hit.bounds)))
                throw new Exception("Selection bar overlap " + name + " at " + w);
        }
    }

    void TestClipboard()
    {
        ResetPaint();
        Use(Tool.Brush);
        LoadReel(new Reel(), "", false);
        PressToolKey(Keys.Control | Keys.V);
        PressToolKey(Keys.Control | Keys.Shift | Keys.D);
        Check(undo.Count == 0 && reel.shots.Count == 1 && !picking && !ClipFits, "Empty clipboard and no selection do nothing");
        int blue = palette[4].ToArgb(), black = palette[0].ToArgb();
        TraceTest(Tool.Line, 40, 875, 1850, 875, 6);
        TraceTest(Tool.Oval, 300, 240, 800, 740, 12);
        TraceTest(Tool.Brush, 455, 465, 465, 490, 8);
        reel.Current.marks[2].points[1] = new Node(465, 490, 17);
        TraceTest(Tool.Brush, 635, 465, 645, 490, 10);
        TraceTest(Tool.Line, 518, 595, 596, 598, 7);
        FillAt(550, 365, blue);
        reel.Current.notes = "源镜头";
        Add(false);
        TraceTest(Tool.Line, 1200, 120, 1200, 950, 12);
        reel.Current.title = "目标";
        reel.Current.notes = "原有背景";
        reel.Current.frames = 36;
        reel.Current.audio = "脚步";
        Jump(0);
        PressToolKey(Keys.M);
        Filter(0);
        SetMode(1);
        pad.BeginPick(AtRaw(200, 130), true);
        pad.EndPick(AtRaw(900, 800));
        Check(SelectionCount == 5 && !selected.Contains(0), "Select head and fill without background");
        int edits = undo.Count;
        long rev = revision;
        PressToolKey(Keys.Control | Keys.C);
        Check(ClipFits && penClip.Count == 5 && penClip[4].tool == Tool.Bucket && penClip[0].tool == Tool.Oval && penClip[1].points[1].w == 17 && undo.Count == edits && revision == rev, "Snapshot preserves stroke order, colour and pressure without edit");
        Check(penClip[0].points != reel.Current.marks[1].points, "Clipboard is independent from source");
        foreach (int width in new[]
        {
            1064,
            1080,
            1139,
            1140,
            1172,
            1269,
            1270,
            1320,
            1450,
            1920
        }

        )
        {
            ClientSize = new Size(width, width >= 1450 ? 900 : 670);
            Arrange();
            CheckClipBar();
            ShowFocus();
            CheckClipBar();
            ShowFocus();
        }

        Check(true, "Pen actions fit 10 window sizes in normal and focus views");
        PressToolKey(Keys.PageDown);
        Check(reel.selected == 1 && SelectionCount == 0, "PageDown switches shots even with a selected group");
        PressToolKey(Keys.PageUp);
        Check(reel.selected == 0 && reel.Current.marks[1].points[0].x == 300, "PageUp returns without nudging");
        ShotPic("copy-source.png");
        ClickHit("next");
        Check(reel.selected == 1 && SelectionCount == 0 && ClipFits, "Timeline navigation keeps snapshot only");
        ShotPic("copy-target.png");
        ClickHit("pastePens");
        Check(reel.shots.Count == 2 && reel.Current.frames == 36 && reel.Current.notes == "原有背景" && reel.Current.audio == "脚步" && reel.Current.title == "目标" && Pixel(1200, 650) == black, "Paste keeps destination metadata and background");
        Check(picking && SelectionCount == 5 && !selected.Contains(0) && Pixel(550, 365) == blue && Pixel(550, 875) == Color.White.ToArgb() && reel.Current.marks[2].points[1].w == 17, "Paste in place selects only new editable marks");
        var repeat = Message.Create(IntPtr.Zero, 0x100, (IntPtr)0x56, (IntPtr)0x40000001);
        ProcessCmdKey(ref repeat, Keys.Control | Keys.V);
        ProcessCmdKey(ref repeat, Keys.Control | Keys.Shift | Keys.D);
        Check(reel.selected == 1 && reel.shots.Count == 2 && reel.Current.marks.Count == 6, "Held shortcuts do not paste twice");
        ShotPic("copy-result.png");
        var from = AtRaw(550, 365);
        var to = AtRaw(880, 365);
        pad.BeginPick(from, true);
        pad.PickMove(to);
        pad.EndPick(to);
        Check(Pixel(880, 365) == blue && reel.shots[0].marks[1].points[0].x == 300 && penClip[0].points[0].x == 300, "Drag new group independently");
        Undo(false);
        Undo(false);
        Check(reel.Current.marks.Count == 1 && reel.shots.Count == 2 && undo.Count == edits, "Undo move and paste separately");
        Undo(true);
        Check(reel.Current.marks.Count == 6 && Pixel(550, 365) == blue, "Redo pasted artwork");
        string path = Path.Combine(home, "pasted.gstory");
        reel.Write(path);
        var loaded = Reel.Read(path);
        Check(loaded.Current.marks.Count == 6 && loaded.Current.marks[5].points.Count == penClip[4].points.Count && loaded.shots[0].marks.Count == 6, "Pasted marks and fills survive save and reopen");
        Undo(false);
        Jump(0);
        Filter(0);
        SetMode(1);
        pad.BeginPick(AtRaw(200, 130), true);
        pad.EndPick(AtRaw(900, 800));
        ShotPic("copy-next.png");
        ClickHit("nextPens");
        Check(reel.selected == 1 && SelectionCount == 5 && reel.frame == 48 && reel.Current.frames == 36 && reel.Current.marks.Count == 6 && reel.shots.Count == 2, "One tap appends to existing next shot");
        PressToolKey(Keys.Control | Keys.Shift | Keys.D);
        Check(reel.selected == 2 && SelectionCount == 5 && reel.frame == 84 && reel.Current.frames == 48 && reel.Current.marks.Count == 5, "One shortcut creates missing next shot with selection");
        Undo(false);
        Check(reel.selected == 1 && reel.shots.Count == 2 && reel.Current.marks.Count == 6, "Undo new destination and paste in a single step");
        Undo(false);
        Check(reel.selected == 0 && reel.shots.Count == 2 && reel.shots[1].marks.Count == 1, "Undo existing destination preserves prior content");
        Filter(2);
        SelectAllMarks();
        ShowFocus();
        ShotPic("copy-focus.png");
        ClickHit("copyPens");
        PressToolKey(Keys.Delete);
        PressToolKey(Keys.N);
        Check(penClip.Count == 1 && penClip[0].tool == Tool.Bucket && reel.Current.marks.Count == 0, "Filtered copy survives deleting source and adding blank shot");
        ShotPic("paste-focus.png");
        ClickHit("pastePens");
        Check(SelectionCount == 1 && Pixel(550, 365) == blue && reel.Current.marks.Count == 1, "Paste just the colour in focus mode");
        PressToolKey(Keys.Delete);
        ExitSelect();
        PressToolKey(Keys.Control | Keys.V);
        Check(picking && SelectionCount == 1 && reel.Current.marks.Count == 1 && Pixel(550, 365) == blue, "Ctrl+V reuses clip from drawing mode");
        ShowFocus();
        ClientSize = new Size(1080, 670);
        Arrange();
        ShotPic("copy-small.png");
        PressToolKey(Keys.V);
        Check(tiled, "V still opens six-up view");
        Jump(2);
        PressToolKey(Keys.Control | Keys.V);
        Check(SelectionCount == 1 && pad == cells[2] && reel.Current.marks.Count == 2, "Six-up paste into active tile");
        Play();
        PressToolKey(Keys.Control | Keys.V);
        Stop(true);
        Check(reel.Current.marks.Count == 2, "Playback blocks accidental paste");
        SelectAllMarks();
        PressToolKey(Keys.Control | Keys.Shift | Keys.D);
        Check(tiled && pad == cells[3] && SelectionCount == 2 && reel.Current.marks.Count == 2, "One tap advances to the correct tile");
        Undo(false);
        ExitSelect();
        LoadReel(loaded, path, false);
        Check(!sheets && !tiled && pad == cells[0], "Opening a reel starts in single view");
        ToggleSheet();
        LoadReel(new Reel { W = 1080, H = 1920 }, "", false);
        PressToolKey(Keys.Control | Keys.V);
        Check(!sheets && !ClipFits && reel.Current.marks.Count == 0 && undo.Count == 0, "New reel defaults to single view and guards mismatched canvas sizes");
        LoadReel(new Reel(), "", false);
        ClientSize = new Size(1440, 860);
        Arrange();
    }
}
