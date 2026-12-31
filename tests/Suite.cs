// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

partial class Studio
{
    void ShotPic(string file)
    {
        using (Bitmap pic = new Bitmap(ClientSize.Width, ClientSize.Height))
        using (Graphics g = Graphics.FromImage(pic))
        {
            DrawUI(g);
            g.ResetTransform();
            foreach (Pad pc in cells)
                if (pc == pad || tiled)
                    using (Bitmap page = new Bitmap(pc.Width, pc.Height))
                    {
                        pc.DrawToBitmap(page, new Rectangle(0, 0, pc.Width, pc.Height));
                        g.DrawImageUnscaled(page, pc.Location);
                    }

            foreach (var b in new TextBox[]
            {
                title,
                notes,
                audio
            }

            )
                if (!focusView)
                {
                    using (Bitmap tb = new Bitmap(b.Width, b.Height))
                    {
                        b.DrawToBitmap(tb, new Rectangle(0, 0, b.Width, b.Height));
                        g.DrawImageUnscaled(tb, b.Location);
                    }
                }

            pic.Save(Path.Combine(home, file), ImageFormat.Png);
        }
    }

    void Check(bool ok, string what)
    {
        if (!ok)
            throw new Exception(what);
        File.AppendAllText(Path.Combine(home, "pass.log"), what + " OK\r\n");
    }

    void Gesture(int x, int y, int endX, int endY)
    {
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, (int)(x * scaleUI), (int)(y * scaleUI), 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 1, (int)(endX * scaleUI), (int)(endY * scaleUI), 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, (int)(endX * scaleUI), (int)(endY * scaleUI), 0));
    }

    void Test()
    {
        File.WriteAllText(Path.Combine(home, "pass.log"), "");
        CreateControl();
        using (KeyMap guide = new KeyMap(this))
        using (Bitmap pic = new Bitmap(guide.Width, guide.Height))
        {
            guide.CreateControl();
            guide.DrawToBitmap(pic, new Rectangle(Point.Empty, guide.Size));
            pic.Save(Path.Combine(home, "guide.png"), ImageFormat.Png);
        }

        ClientSize = new Size(1440, 860);
        Arrange();
        ShotPic("ui.png");
        Check(!sheets && !tiled && pad == cells[0], "Single shot startup");
        if (connected)
            Check(true, "Q8W");
        for (int j = 0; j < 7; j++)
        {
            Use((Tool)j);
            pad.StartDrawing(true, false);
            for (int i = 0; i < 80; i++)
                pad.Put(new Point(30 + i * 3 + ((j % 2) * 230), 32 + j * 40 + (int)(18 * Math.Cos(i * .091))), i / 80f, null);
            pad.Commit();
        }

        Check(reel.Current.marks.Count == 7, "7 tools");
        reel.Current.title = "测试镜头";
        reel.Current.notes = "画面动作测试";
        reel.Current.audio = "环境声";
        Add(true);
        Check(reel.shots.Count == 2, "Duplicate");
        ClearInk();
        Check(reel.shots[0].marks.Count == 7 && reel.Current.marks.Count == 0, "Independent shots");
        Undo(false);
        Check(reel.Current.marks.Count == 7, "Undo");
        Undo(true);
        Check(reel.Current.marks.Count == 0, "Redo");
        Undo(false);
        LengthTo(36);
        Seek(60, false);
        Split();
        Check(reel.Total == 84 && reel.Current.frames == 24, "Frame split");
        Add(false);
        Reorder(1);
        RemoveShot();
        Check(reel.Total == 84, "Add move delete");
        Jump(0);
        ToggleOnion();
        ToggleGrid();
        Jump(1);
        ShotPic("ui2.png");
        ShowFocus();
        ShotPic("focus.png");
        ShowFocus();
        string path = Path.Combine(home, "test.gstory");
        reel.Write(path);
        reel.Write(path);
        var r = Reel.Read(path);
        Check(r.Total == 84 && r.shots[0].title == "测试镜头" && r.shots[0].marks[0].points.Count == 80, "Round trip");
        ClientSize = new Size(1080, 670);
        Arrange();
        ShotPic("small.png");
        ClientSize = new Size(1920, 1030);
        Arrange();
        ShotPic("large.png");
        reel = new Reel();
        ClearThumbs();
        UpdateAll();
        ShotPic("blank.png");
        Gesture(40, trackY + 25, 40, trackY + 25);
        Check(reel.shots.Count == 2, "New shot by mouse");
        int pre = FX(48) - 5;
        Gesture(pre, rowY + 36, pre + 112, rowY + 36);
        Check(reel.shots[0].frames == 72, "Drag right edge");
        Gesture(FX(25), rowY + 24, FX(94), rowY + 24);
        Check(reel.shots[0].frames == 48 && reel.shots[1].frames == 72, "Timeline reorder drag");
        Gesture(FX(16), trackY + 59, FX(78), trackY + 59);
        Check(Math.Abs(reel.frame - 78) <= 1 && reel.selected == 1, "Ruler scrub");
        Jump(0);
        Play();
        System.Threading.Thread.Sleep(155);
        Pulse(null, EventArgs.Empty);
        Stop(true);
        Check(reel.frame >= 3 && reel.frame <= 9, "Clock playback");
        pad.ZoomAt(2, new Point(260, 130));
        pad.StartDrawing(true, false);
        pad.Put(new Point(260, 130), .35f, null);
        pad.Commit();
        Check(Math.Abs(reel.Current.marks[0].points[0].x - 260 * 1920f / pad.Width) < 1, "Zoom anchor");
        pad.ResetView();
        LoadReel(new Reel { W = 1080, H = 1920 }, "", false);
        ShotPic("vert.png");
        Check(pad.Width < pad.Height, "Portrait");
        LoadReel(new Reel { W = 1080, H = 1080 }, "", false);
        Check(Math.Abs(pad.Width - pad.Height) <= 1, "Square");
        LoadReel(new Reel(), "", false);
        Point center = new Point(pad.Width / 2, pad.Height / 2);
        ShowPalette();
        int dx = (int)(94 * scaleUI), dy = 0;
        Point rubber = new Point(center.X + dx, center.Y + dy);
        pad.MenuEvent(rubber, Input.WM_POINTERUPDATE);
        Check(pad.Highlight == 2, "Eraser rollover");
        int paints = 0;
        pad.Invalidated += delegate
        {
            paints++;
        };
        for (int jj = 0; jj < 500; jj++)
            pad.MenuEvent(new Point(rubber.X + jj % 6, rubber.Y + jj % 4), Input.WM_POINTERUPDATE);
        Check(pad.MenuVisible && paints == 0, "No repaint within the same highlighted sector");
        pad.MenuEvent(center, Input.WM_POINTERUPDATE);
        Check(pad.Highlight == 11 && paints == 1, "Highlight changes once per sector");
        pad.MenuEvent(rubber, Input.WM_POINTERDOWN);
        pad.MenuEvent(center, Input.WM_POINTERUP);
        Check(pad.MenuVisible && tool != Tool.Rubber, "Reject accidental slide");
        pad.MenuEvent(rubber, Input.WM_POINTERDOWN);
        pad.MenuEvent(rubber, Input.WM_POINTERUP);
        Check(tool == Tool.Rubber && !pad.MenuVisible, "Palette eraser");
        MenuAction(0, center);
        MenuAction(10, center);
        pad.MenuEvent(center, Input.WM_POINTERDOWN);
        pad.MenuEvent(new Point(center.X, center.Y - 128), Input.WM_POINTERUPDATE);
        pad.MenuEvent(center, Input.WM_POINTERUP);
        Check(pad.zoom > 2 && !pad.GestureArmed && tool == Tool.Brush && reel.Current.marks.Count == 0, "One-shot stylus zoom");
        MenuAction(11, center);
        pad.MenuEvent(center, Input.WM_POINTERDOWN);
        pad.MenuEvent(new Point(center.X - 40, center.Y), Input.WM_POINTERUPDATE);
        pad.MenuEvent(center, Input.WM_POINTERUP);
        Check(!pad.GestureArmed && !hand && reel.Current.marks.Count == 0, "One-shot pan, no ink");
        MenuAction(12, center);
        Check(pad.zoom == 1, "Quick restore");
        TestHold();
        TestBucket();
        TestPaint();
        TestMove();
        TestWidthsAndDelete();
        TestClipboard();
        TestTransforms();
        TestDurations();
        TestHarbor();
        string pulses = Path.Combine(home, "pulses.wav");
        if (File.Exists(pulses))
        {
            LoadReel(r.Copy(), "", false);
            SetAudio(SoundClip.Import(pulses));
            hear = false;
            Check(reel.Total == 120 && reel.Sound.Count == 240000, "Decode sound");
            OffsetTo(12);
            Check(reel.Total == 132, "Tail hold");
            reel.Write(Path.Combine(home, "embed.gstory"));
            reel.Write(Path.Combine(home, "autosave.gstory"), true);
            var embedded = Reel.Read(Path.Combine(home, "embed.gstory"));
            var draftCopy = Reel.Read(Path.Combine(home, "autosave.gstory"));
            Check(embedded.Sound.pcm.SequenceEqual(draftCopy.Sound.pcm) && embedded.Sound.pcm.SequenceEqual(reel.Sound.pcm), "Sound persistence");
            ShotPic("sound.png");
            ShowPalette();
            ShotPic("quick.png");
            pad.ClosePalette();
            Gesture(FX(40), audioY + 32, FX(103), audioY + 32);
            Check(Math.Abs(reel.frame - 103) <= 1, "Wave seek");
            int o = reel.frame;
            Split();
            Check(reel.shots.Count == 4 && reel.Total == 132 && reel.Start(3) == o, "Split hold");
            Gesture(FX(23), audioY + 10, FX(35), audioY + 10);
            Check(reel.offset == 24, "Audio move");
            Undo(false);
            Check(reel.offset == 12, "Undo audio move");
            Mute();
            Check(reel.mute, "Mute");
            Undo(false);
            SoundClip silence = new SoundClip("silence", new byte[192000], Guid.NewGuid());
            SetAudio(silence);
            Seek(0, true);
            Play();
            System.Threading.Thread.Sleep(220);
            Pulse(null, EventArgs.Empty);
            Check(speakers.Running && speakers.Seconds > 0 && reel.frame > 0, "WaveOut silent device clock");
            Stop(true);
            Seek(6, true);
            Play();
            System.Threading.Thread.Sleep(160);
            Pulse(null, EventArgs.Empty);
            Check(reel.frame > 6 && reel.frame < 17, "WaveOut seek");
            Stop(true);
            speakers.Dispose();
            Publish(embedded, 0, Path.Combine(home, "with-sound.mp4"));
            Check(true, "Mux");
            embedded.mute = true;
            Publish(embedded, 0, Path.Combine(home, "mute.mp4"));
            Check(true, "Muted video");
            foreach (string suffix in new[]
            {
                "mp3",
                "m4a",
                "flac",
                "mp4"
            }

            )
            {
                string file = Path.Combine(home, "input." + suffix);
                if (File.Exists(file))
                    Check(Math.Abs(SoundClip.Import(file).Seconds - 5) < .06, "Import " + suffix);
            }

            string v1 = Path.Combine(home, "legacy.gstory");
            if (File.Exists(v1))
                Check(Reel.Read(v1).Total == 84, "Old format");
        }

        if (File.Exists(Path.Combine(home, "export.flag")))
        {
            Publish(r, 0, Path.Combine(home, "test.mp4"));
            Publish(r, 1, Path.Combine(home, "one.png"));
            Publish(r, 2, Path.Combine(home, "pngs"));
            Publish(r, 3, Path.Combine(home, "table.html"));
            Check(true, "Export");
        }
    }
}
