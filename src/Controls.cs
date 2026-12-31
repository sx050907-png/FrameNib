// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Globalization;

partial class Studio
{
    Hit FindHit(int x, int y)
    {
        return hits.LastOrDefault(z => z.bounds.Contains(x, y));
    }

    int ux(int pixels)
    {
        return (int)Math.Floor(pixels / scaleUI);
    }

    void SetWidth(int x)
    {
        WidthDrag(x);
    }

    int EdgeAt(int x)
    {
        int sum = 0;
        for (int i = 0; i < reel.shots.Count; i++)
        {
            sum += reel.shots[i].frames;
            int end = FX(sum);
            int width = end - FX(sum - reel.shots[i].frames);
            if (x >= end - EdgeWidth(width) && x < end)
                return i;
        }

        return -1;
    }

    void StartDrag(string d, int x, int y)
    {
        drag = d;
        Capture = true;
        downX = x;
        downY = y;
        scrollFrom = scroll;
        tookHistory = false;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (pad.Busy)
            return;
        EndEdit();
        Focus();
        int x = ux(e.X), y = ux(e.Y);
        Hit a = FindHit(x, y);
        if (a == null || (a.name != "openPad" && a.name != "quickwheel"))
            pad.ClosePalette();
        if (e.Button == MouseButtons.Left && a != null)
        {
            if (a.enabled)
            {
                if (a.name == "opacityDrag" || a.name == "paintDrag")
                {
                    StartDrag(a.name, x, y);
                    ChangePaint(x, a.name == "opacityDrag");
                }
                else if (a.name == "holdSlider")
                {
                    StartDrag("holdSlider", x, y);
                    SetByX(x);
                }
                else if (a.name == "size")
                {
                    StartDrag("size", x, y);
                    SetWidth(x);
                }
                else if (a.fire != null)
                    a.fire();
            }

            return;
        }

        if (focusView || y < trackY + 52 || x < trackStart)
            return;
        Stop(true);
        if (e.Button == MouseButtons.Middle || y >= h - 23)
        {
            StartDrag(e.Button == MouseButtons.Middle ? "pan" : "scroll", x, y);
            return;
        }

        if (y >= audioY && reel.Sound != null && y < audioY + 20 && x >= FX(reel.offset) && x <= FX(reel.SoundEnd))
        {
            StartDrag("audio", x, y);
            dragOffset = reel.offset;
            return;
        }

        if (y < rowY || y >= audioY)
        {
            StartDrag("scrub", x, y);
            Seek(FrameAt(x), false);
            PreviewAt(true);
            return;
        }

        int f = FrameAt(x);
        if (f >= reel.PictureFrames)
        {
            if (x >= FX(reel.PictureFrames) + 8 && x < FX(reel.PictureFrames) + 56)
            {
                Jump(reel.shots.Count - 1);
                Add(false);
            }
            else if (f < reel.Total)
                Seek(f, false);
            return;
        }

        int edge = EdgeAt(x);
        if (edge >= 0 && e.Button == MouseButtons.Left)
        {
            Seek(reel.Start(edge), false);
            StartDrag("edge", x, y);
            trimming = reel.Current;
            initialLen = trimming.frames;
            movedEdge = false;
            Cursor = Cursors.SizeWE;
            Invalidate();
            return;
        }

        Seek(f, false);
        if (e.Button == MouseButtons.Right)
        {
            ShotMenu();
            return;
        }

        dragIndex = reel.selected;
        StartDrag("shot", x, y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int x = ux(e.X), y = ux(e.Y);
        switch (drag)
        {
            case "paintDrag":
            case "opacityDrag":
                ChangePaint(x, drag == "opacityDrag");
                return;
            case "holdSlider":
                SetByX(x);
                return;
            case "size":
                SetWidth(x);
                return;
            case "scroll":
                scroll = scrollFrom + (x - downX) * MaxScroll / Math.Max(1, w - trackStart - 22 - barWidth);
                ClipScroll();
                Invalidate();
                return;
            case "pan":
                scroll = scrollFrom + downX - x;
                ClipScroll();
                Invalidate();
                return;
            case "scrub":
                if (x > w - 17)
                    scroll += 9;
                if (x < trackStart)
                    scroll -= 9;
                ClipScroll();
                Seek(FrameAt(x), false);
                PreviewAt(false);
                return;
            case "audio":
                int at = Math.Max(0, Math.Min(3600 * reel.Fps, dragOffset + (int)Math.Round((x - downX) / unit)));
                if (at != reel.offset)
                {
                    if (!tookHistory)
                    {
                        History();
                        tookHistory = true;
                    }

                    reel.offset = at;
                    reel.frame = Math.Min(reel.Total - 1, reel.frame);
                    Dirty();
                    Invalidate();
                }

                return;
            case "shot":
                if (Math.Abs(downX - x) > 6)
                {
                    if (x > w - 24)
                        scroll += 20;
                    if (x < trackStart)
                        scroll -= 20;
                    ClipScroll();
                    dropAt = reel.At(FrameAt(x));
                    Cursor = Cursors.SizeWE;
                    Invalidate();
                }

                return;
            case "edge":
                PreviewTrim(x);
                return;
        }

        Hit a = FindHit(x, y);
        string key = a == null ? "" : a.name;
        if (key != hover)
        {
            hover = key;
            tips.SetToolTip(this, a == null ? "" : a.tip);
        }

        if (!focusView && y >= audioY && y < audioY + 20 && reel.Sound != null && x >= FX(reel.offset) && x < FX(reel.SoundEnd))
            Cursor = Cursors.SizeWE;
        else if (!focusView && y >= rowY && y < rowY + rowH && x >= trackStart && EdgeAt(x) >= 0)
            Cursor = Cursors.SizeWE;
        else
            Cursor = a != null && a.enabled || !focusView && y >= trackY + 52 && x >= trackStart ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int at = dropAt;
        dropAt = -1;
        string d = drag;
        if (d == "edge")
        {
            PreviewTrim(ux(e.X));
            FinishTrim(true);
        }
        drag = "";
        Capture = false;
        if (d == "size")
        {
            WidthDrag(ux(e.X));
            SaveWidths();
            pad.Invalidate();
        }

        if (d == "paintDrag" || d == "opacityDrag")
            ChangePaint(ux(e.X), d == "opacityDrag");
        if (d == "holdSlider")
        {
            SetByX(ux(e.X));
            StorePrefs();
        }

        if (d == "audio" && !tookHistory)
        {
            Seek(FrameAt(ux(e.X)), false);
            PreviewAt(true);
        }

        if (d == "shot" && at >= 0 && at != dragIndex)
            Reorder(at);
        if (d != "")
            Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture)
        {
            if (drag == "edge") FinishTrim(false);
            if (drag == "size")
            {
                SaveWidths();
                pad.Invalidate();
            }

            if (drag == "holdSlider")
                StorePrefs();
            drag = "";
            dropAt = -1;
        }

        base.OnMouseCaptureChanged(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (drag == "edge") return;
        if (pad.Bounds.Contains(e.Location))
        {
            pad.ZoomAt(e.Delta > 0 ? 1.25f : .8f, new Point(e.X - pad.Left, e.Y - pad.Top));
            return;
        }

        if (focusView || ux(e.Y) < trackY)
            return;
        if ((ModifierKeys & Keys.Control) != 0)
            Zoom(e.Delta > 0 ? 1.25f : .8f, ux(e.X));
        else
        {
            scroll -= e.Delta * .8f;
            ClipScroll();
            Invalidate();
        }
    }

    ContextMenuStrip MenuOf()
    {
        Stop(true);
        var m = new ContextMenuStrip();
        m.Font = Font;
        m.ShowImageMargin = false;
        m.ForeColor = white;
        m.BackColor = chrome;
        m.Renderer = new FrameMenu();
        m.Padding = new Padding(5);
        m.Closed += delegate
        {
            BeginInvoke((MethodInvoker)delegate
            {
                m.Dispose();
            });
        };
        return m;
    }

    void Item(ContextMenuStrip menu, string label, Action cb)
    {
        var row = menu.Items.Add(label);
        row.Padding = new Padding(12, 5, 12, 5);
        row.Click += delegate
        {
            cb();
        };
    }

    void Popup(ContextMenuStrip m)
    {
        Point p = PointToClient(Cursor.Position);
        m.Show(this, new Point(Math.Max(4, Math.Min(p.X, ClientSize.Width - 180)), Math.Max(4, Math.Min(p.Y, ClientSize.Height - 10))));
    }

    void ShotMenu()
    {
        var m = MenuOf();
        Item(m, "在后面添加镜头     N", delegate
        {
            Add(false);
        });
        Item(m, "复制镜头     Ctrl+D", delegate
        {
            Add(true);
        });
        Item(m, "在播放头拆分     S", Split);
        Item(m, "设置时长", DurationMenu);
        Item(m, "向前移动", delegate
        {
            Reorder(reel.selected - 1);
        });
        Item(m, "向后移动", delegate
        {
            Reorder(reel.selected + 1);
        });
        Item(m, "移除镜头     Del", RemoveShot);
        Popup(m);
    }

    void ScaleMenu()
    {
        var m = MenuOf();
        foreach (string z in new[]
        {
            "未指定",
            "大远景",
            "远景",
            "全景",
            "中景",
            "近景",
            "特写",
            "大特写"
        }

        )
            Item(m, z, delegate
            {
                Change(delegate
                {
                    reel.Current.size = z;
                });
            });
        Popup(m);
    }

    void MotionMenu()
    {
        var m = MenuOf();
        foreach (string z in new[]
        {
            "固定",
            "推镜",
            "拉镜",
            "摇镜",
            "横移",
            "跟拍",
            "升降",
            "手持",
            "环绕"
        }

        )
            Item(m, z, delegate
            {
                Change(delegate
                {
                    reel.Current.move = z;
                });
            });
        Popup(m);
    }

    void RateMenu()
    {
        var m = MenuOf();
        foreach (int n in new[]
        {
            12,
            15,
            24,
            25,
            30,
            48,
            60
        }

        )
            Item(m, n + " fps", delegate
            {
                Change(delegate
                {
                    foreach (Shot s in reel.shots)
                        s.frames = Math.Max(1, (int)Math.Round(s.frames * (double)n / reel.Fps));
                    reel.offset = (int)Math.Round(reel.offset * (double)n / reel.Fps);
                    reel.Fps = n;
                    reel.frame = reel.Start(reel.selected);
                });
            });
        Popup(m);
    }

    void DurationMenu()
    {
        Stop(true);
        using (Form d = new Form())
        {
            d.Text = "镜头 " + (reel.selected + 1).ToString("D2") + "   ·   精确时长";
            d.StartPosition = FormStartPosition.CenterParent;
            d.ClientSize = new Size(330, 184);
            d.BackColor = chrome;
            d.Font = Font;
            d.ForeColor = white;
            d.FormBorderStyle = FormBorderStyle.FixedDialog;
            d.MaximizeBox = d.MinimizeBox = false;
            Label label = new Label
            {
                Text = "秒 + 帧     /     " + reel.Fps + " fps",
                Left = 21,
                Top = 21,
                Width = 280,
                Height = 26
            };
            d.Controls.Add(label);
            var cancel = new Button
            {
                Text = "取消",
                Bounds = new Rectangle(101, 120, 96, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = raised,
                ForeColor = white,
                DialogResult = DialogResult.Cancel
            };
            d.Controls.Add(cancel);
            d.CancelButton = cancel;
            NumericUpDown sec = new NumericUpDown
            {
                Left = 22,
                Top = 61,
                Width = 130,
                Maximum = 3600,
                Value = Math.Min(3600, reel.Current.frames / reel.Fps)
            };
            NumericUpDown fr = new NumericUpDown
            {
                Left = 174,
                Top = 61,
                Width = 130,
                Maximum = reel.Fps - 1,
                Value = reel.Current.frames % reel.Fps
            };
            sec.ForeColor = fr.ForeColor = white;
            sec.BackColor = fr.BackColor = field;
            d.Controls.Add(sec);
            d.Controls.Add(fr);
            var ok = new Button
            {
                Text = "确定",
                Bounds = new Rectangle(208, 120, 96, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = accent,
                ForeColor = back,
                DialogResult = DialogResult.OK
            };
            d.Controls.Add(ok);
            d.AcceptButton = ok;
            if (d.ShowDialog(this) == DialogResult.OK)
                LengthTo((int)sec.Value * reel.Fps + (int)fr.Value);
        }
    }

    void PickColor()
    {
        Stop(true);
        using (ColorDialog c = new ColorDialog())
        {
            c.FullOpen = true;
            c.Color = color;
            if (c.ShowDialog(this) == DialogResult.OK)
            {
                color = c.Color;
                palette[6] = color;
                if (tool == Tool.Rubber)
                    Use(Tool.Brush);
                Invalidate();
            }
        }
    }
}
