// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Globalization;

partial class Studio : Form
{
    public Reel reel = new Reel();
    public bool playing, onion, grid, pressure = true;
    public Tool tool = Tool.Brush;
    public Color color = Color.FromArgb(32, 36, 43);
    float[] sizes =
    {
        3,
        24,
        52,
        4,
        5,
        4,
        4,
        1,
        76
    };
    public float SizeOf(Tool t)
    {
        return sizes[(int)t];
    }

    Pad pad;
    TextBox title, notes, audio;
    List<Reel> undo = new List<Reel>(), redo = new List<Reel>();
    string home = AppDomain.CurrentDomain.BaseDirectory, project = "", draft = "", notice = "";
    bool modified, loading, editStarted, loop = true, focusView, connected, testing;
    long revision, safeRevision;
    public bool hand;
    DateTime lastEdit, lastDraft = DateTime.MinValue, noticeEnd;
    Stopwatch watch = new Stopwatch();
    int firstFrame;
    Timer timer = new Timer();
    int ticks;
    public Studio(bool test)
    {
        testing = test;
        if (!test)
        {
            LoadPrefs();
            LoadWidths();
        }

        Input.Detect();
        connected = Input.tablet != IntPtr.Zero;
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Microsoft YaHei UI", 10f);
        BackColor = back;
        DoubleBuffered = true;
        KeyPreview = true;
        MinimumSize = new Size(1080, 700);
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Text = "FrameNib " + Brand.Version + "   ·   声画分镜台";
        ConfigureSound();
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1360, 832);
        if (!test)
            WindowState = FormWindowState.Maximized;
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
        }

        SetupPads();
        title = Field(false);
        notes = Field(true);
        audio = Field(true);
        title.MaxLength = 100;
        notes.MaxLength = 10000;
        audio.MaxLength = 10000;
        Resize += delegate
        {
            Arrange();
        };
        Deactivate += delegate
        {
            pad.CancelInput();
            if (pad.Busy)
                pad.Commit();
        };
        FormClosing += delegate (object sender, FormClosingEventArgs e)
        {
            FinishTrim(false);
            if (importing)
            {
                e.Cancel = true;
                Say("正在处理音频，请稍候");
                return;
            }

            if (!testing && !DiscardOK())
                e.Cancel = true;
        };
        FormClosed += delegate
        {
            timer.Stop();
            speakers.Dispose();
            ClearThumbs();
        };
        Shown += delegate
        {
            Arrange();
            Focus();
        };
        timer.Interval = 15;
        timer.Tick += Pulse;
        if (!test)
            timer.Start();
        DraftPath();
        Sync();
        Arrange();
    }

    TextBox Field(bool multi)
    {
        TextBox e = new TextBox();
        e.BackColor = field;
        e.ForeColor = white;
        e.BorderStyle = BorderStyle.None;
        e.Multiline = multi;
        e.AcceptsReturn = multi;
        e.ShortcutsEnabled = true;
        e.WordWrap = true;
        e.TabStop = true;
        e.Enter += delegate
        {
            Stop(true);
            editStarted = false;
            Invalidate();
        };
        e.Leave += delegate
        {
            editStarted = false;
            Invalidate();
        };
        e.TextChanged += delegate
        {
            if (loading || !e.Focused)
                return;
            if (!editStarted)
            {
                History();
                editStarted = true;
            }

            if (e == title)
                reel.Current.title = e.Text;
            else if (e == notes)
                reel.Current.notes = e.Text;
            else
                reel.Current.audio = e.Text;
            Dirty();
            Invalidate();
        };
        Controls.Add(e);
        return e;
    }

    void Sync()
    {
        loading = true;
        Shot s = reel.Current;
        title.Text = s.title;
        notes.Text = s.notes;
        audio.Text = s.audio;
        loading = false;
        editStarted = false;
    }

    public void EndEdit()
    {
        if (title.Focused || notes.Focused || audio.Focused)
            ActiveControl = null;
        editStarted = false;
    }

    public void History()
    {
        undo.Add(reel.Copy());
        if (undo.Count > 120)
            undo.RemoveAt(0);
        redo.Clear();
    }

    void Undo(bool forward)
    {
        Stop(false);
        if (pad.Busy)
            pad.Commit();
        EndEdit();
        var from = forward ? redo : undo;
        var to = forward ? undo : redo;
        if (from.Count == 0)
            return;
        to.Add(reel.Copy());
        reel = from[from.Count - 1];
        from.RemoveAt(from.Count - 1);
        Dirty();
        ClearThumbs();
        UpdateAll();
    }

    public void Dirty()
    {
        modified = true;
        revision++;
        lastEdit = DateTime.Now;
    }

    public void RefreshShot()
    {
        DropThumb(reel.Current);
        Invalidate();
    }

    void UpdateAll()
    {
        pad.ClosePalette();
        Sync();
        EnsureVisible();
        RefreshPads();
        Invalidate();
    }

    void DraftPath()
    {
        draft = Path.Combine(home, "草稿", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 5) + ".gstory");
    }

    public void Say(string s)
    {
        notice = s;
        noticeEnd = DateTime.Now.AddSeconds(3);
        Invalidate();
    }

    void Pulse(object sender, EventArgs e)
    {
        ticks++;
        if (playing)
        {
            int f = PlaybackFrame();
            if (f >= reel.Total)
            {
                if (loop)
                {
                    f %= reel.Total;
                    firstFrame = f;
                    BeginClock();
                }
                else
                {
                    Stop(true);
                    f = reel.Total - 1;
                }
            }

            if (f != reel.frame)
                Seek(f, true);
        }

        if (!playing && speakers.Running && speakers.Complete)
            speakers.Stop();
        if (pad.Busy || drag != "" || playing)
            return;
        if (notice != "" && DateTime.Now >= noticeEnd)
        {
            notice = "";
            Invalidate();
        }

        if (ticks % 195 == 0)
        {
            bool old = connected;
            connected = Input.Detect();
            if (old != connected)
                Invalidate();
        }

        if (modified && !savingDraft && safeRevision != revision && (DateTime.Now - lastEdit).TotalSeconds > .85 && (DateTime.Now - lastDraft).TotalSeconds > 4)
            AutoDraft();
    }

    bool savingDraft;
    async void AutoDraft()
    {
        savingDraft = true;
        long v = revision;
        string name = draft;
        Reel snap = reel.Copy();
        lastDraft = DateTime.Now;
        try
        {
            await Task.Run(delegate
            {
                Directory.CreateDirectory(Path.GetDirectoryName(name));
                snap.Write(name, true);
            });
            if (name == draft)
            {
                safeRevision = v;
                if (!IsDisposed)
                    Invalidate();
            }
        }
        catch (Exception)
        {
            if (!IsDisposed)
                Say("草稿写入失败，请另存工程");
        }
        finally
        {
            savingDraft = false;
        }
    }

    void Hand()
    {
        ExitSelect();
        pad.ClearTip();
        hand = !hand;
        pad.Cursor = hand ? Cursors.Hand : Cursors.Cross;
        Invalidate();
    }

    void Play()
    {
        pad.ClosePalette();
        EndEdit();
        if (pad.Busy)
            pad.Commit();
        if (picking)
            Deselect();
        if (playing)
        {
            Stop(true);
            return;
        }

        if (reel.frame >= reel.Total - 1)
            Seek(0, true);
        pad.ResetView();
        playing = true;
        firstFrame = reel.frame;
        BeginClock();
        pad.Rebuild();
        Invalidate();
    }

    public void Stop(bool repaint)
    {
        speakers.Stop();
        if (!playing)
            return;
        playing = false;
        watch.Stop();
        if (repaint || onion || grid)
            pad.Rebuild();
        Invalidate();
    }

    void Seek(int frame, bool follow)
    {
        int f = Math.Max(0, Math.Min(frame, reel.Total - 1)), idx = reel.At(f);
        reel.frame = f;
        if (idx != reel.selected)
        {
            reel.selected = idx;
            Sync();
            RefreshPads();
        }

        if (follow)
            EnsureVisible();
        Invalidate();
    }

    void Jump(int i)
    {
        Stop(true);
        Seek(reel.Start(Math.Min(reel.shots.Count - 1, Math.Max(0, i))), true);
    }

    void Change(Action routine)
    {
        Stop(false);
        EndEdit();
        History();
        routine();
        Dirty();
        ClearThumbs();
        UpdateAll();
    }

    void Add(bool copy)
    {
        Change(delegate
        {
            Shot s = copy ? reel.Current.Copy() : new Shot
            {
                frames = 2 * reel.Fps
            };
            reel.shots.Insert(++reel.selected, s);
            reel.frame = reel.Start(reel.selected);
        });
    }

    void Split()
    {
        int n = reel.frame - reel.Start(reel.selected);
        if (n >= reel.Current.frames && reel.frame < reel.Total && reel.selected == reel.shots.Count - 1)
        {
            Change(delegate
            {
                int tail = reel.Total - reel.frame;
                reel.Current.frames = n;
                Shot c = reel.Current.Copy();
                c.frames = tail;
                reel.shots.Add(c);
                reel.selected++;
            });
            return;
        }

        if (n <= 0 || n >= reel.Current.frames)
        {
            Say("先把播放头移到镜头中间");
            return;
        }

        Change(delegate
        {
            Shot s = reel.Current.Copy();
            s.frames -= n;
            reel.Current.frames = n;
            reel.shots.Insert(++reel.selected, s);
        });
    }

    void RemoveShot()
    {
        if (reel.shots.Count == 1)
        {
            Say("至少保留一个镜头");
            return;
        }

        Change(delegate
        {
            reel.shots.RemoveAt(reel.selected);
            reel.selected = Math.Min(reel.selected, reel.shots.Count - 1);
            reel.frame = reel.Start(reel.selected);
        });
        Say("已移除镜头，可按 Ctrl+Z 撤销");
    }

    void Reorder(int to)
    {
        int from = reel.selected;
        if (from == to || to < 0 || to >= reel.shots.Count)
            return;
        Change(delegate
        {
            Shot s = reel.Current;
            reel.shots.RemoveAt(from);
            reel.shots.Insert(to, s);
            reel.selected = to;
            reel.frame = reel.Start(to);
        });
    }

    void LengthTo(int n)
    {
        n = Math.Max(1, Math.Min(reel.Fps * 3600, n));
        if (n == reel.Current.frames)
            return;
        Change(delegate
        {
            reel.Current.frames = n;
            reel.frame = Math.Min(reel.frame, reel.Start(reel.selected) + n - 1);
        });
    }

    void ShowFocus()
    {
        Stop(false);
        EndEdit();
        pad.ClosePalette();
        showSettings = false;
        focusView = !focusView;
        Arrange();
        pad.Rebuild();
    }

    void Use(Tool t)
    {
        ExitSelect();
        pad.ClearTip();
        pad.ClosePalette();
        hand = false;
        pad.Cursor = Cursors.Cross;
        ChooseTool(t);
        Invalidate();
    }

    void ClearInk()
    {
        if (reel.Current.marks.Count > 0)
            Change(delegate
            {
                reel.Current.marks.Clear();
                reel.Current.version++;
            });
    }

    void ToggleOnion()
    {
        onion = !onion;
        pad.Rebuild();
        Invalidate();
    }

    void ToggleGrid()
    {
        grid = !grid;
        pad.Rebuild();
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (drag == "edge")
        {
            if (k == Keys.Escape)
            {
                FinishTrim(false);
                Capture = false;
            }
            return true;
        }
        if (k == Keys.Escape && pad.Editing)
        {
            pad.CancelPick();
            return true;
        }

        if (k == Keys.Escape && pad.ClosePalette())
            return true;
        if (k == Keys.Escape && showSettings)
        {
            ToggleSettings();
            return true;
        }

        if (pad.Busy)
        {
            if (k == Keys.Escape)
                pad.Commit();
            return true;
        }

        if (k == (Keys.Control | Keys.S))
        {
            Save(false);
            return true;
        }

        if (k == (Keys.Control | Keys.Shift | Keys.S))
        {
            Save(true);
            return true;
        }

        if (k == (Keys.Control | Keys.O))
        {
            OpenPicker();
            return true;
        }

        if (k == (Keys.Control | Keys.N))
        {
            NewMenu();
            return true;
        }

        if (k == Keys.Escape)
        {
            EndEdit();
            if (playing)
                Stop(true);
            else if (picking && SelectionCount > 0)
                Deselect();
            else if (picking)
                ExitSelect();
            else if (focusView)
                ShowFocus();
            return true;
        }

        if (title.Focused || notes.Focused || audio.Focused)
        {
            if (k == Keys.Enter && title.Focused)
            {
                EndEdit();
                return true;
            }

            return base.ProcessCmdKey(ref m, k);
        }

        if (MoveKeys(k))
            return true;
        // Requiring a fresh key press avoids stacks of overlapping pastes or unwanted new shots.
        if ((k == (Keys.Control | Keys.V) || k == (Keys.Control | Keys.Shift | Keys.D)) && (m.LParam.ToInt64() & 0x40000000L) != 0)
            return true;
        switch (k)
        {
            case Keys.M:
                if (picking)
                    ExitSelect();
                else
                    SelectTool();
                break;
            case Keys.Control | Keys.Z:
                Undo(false);
                break;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z:
                Undo(true);
                break;
            case Keys.Control | Keys.C:
                CopyPens();
                break;
            case Keys.Control | Keys.V:
                PasteHere();
                break;
            case Keys.Control | Keys.Shift | Keys.D:
                CopyToNext();
                break;
            case Keys.Control | Keys.D:
                Add(true);
                break;
            case Keys.Control | Keys.Left:
                Reorder(reel.selected - 1);
                break;
            case Keys.Control | Keys.Right:
                Reorder(reel.selected + 1);
                break;
            case Keys.Control | Keys.I:
                ImportDialog();
                break;
            case Keys.Space:
                Play();
                break;
            case Keys.V:
                ToggleSheet();
                break;
            case Keys.H:
                Hand();
                break;
            case Keys.Oemplus:
            case Keys.Add:
                pad.ZoomAt(1.25f, new Point(pad.Width / 2, pad.Height / 2));
                break;
            case Keys.OemMinus:
            case Keys.Subtract:
                pad.ZoomAt(.8f, new Point(pad.Width / 2, pad.Height / 2));
                break;
            case Keys.D0:
            case Keys.NumPad0:
                pad.ZoomAt(0, Point.Empty);
                break;
            case Keys.N:
                Add(false);
                break;
            case Keys.S:
                Split();
                break;
            case Keys.Delete:
                if (!playing && !picking)
                    RemoveShot();
                break;
            case Keys.B:
                Use(Tool.Brush);
                break;
            case Keys.P:
                Use(Tool.Wide);
                break;
            case Keys.E:
                Use(Tool.Rubber);
                break;
            case Keys.K:
                Use(Tool.Bucket);
                break;
            case Keys.C:
                Use(Tool.Tint);
                break;
            case Keys.L:
                Use(Tool.Line);
                break;
            case Keys.A:
                Use(Tool.Arrow);
                break;
            case Keys.R:
                Use(Tool.Box);
                break;
            case Keys.O:
                Use(Tool.Oval);
                break;
            case Keys.OemOpenBrackets:
                Nudge(-1);
                break;
            case Keys.OemCloseBrackets:
                Nudge(1);
                break;
            case Keys.G:
                ToggleGrid();
                break;
            case Keys.I:
                ToggleOnion();
                break;
            case Keys.Tab:
            case Keys.F:
                ShowFocus();
                break;
            case Keys.Home:
                Jump(0);
                break;
            case Keys.End:
                Stop(true);
                Seek(reel.Total - 1, true);
                break;
            case Keys.Left:
                Stop(true);
                Seek(reel.frame - 1, true);
                break;
            case Keys.Right:
                Stop(true);
                Seek(reel.frame + 1, true);
                break;
            case Keys.PageUp:
            case Keys.Up:
                Jump(reel.selected - 1);
                break;
            case Keys.PageDown:
            case Keys.Down:
                Jump(reel.selected + 1);
                break;
            default:
                return base.ProcessCmdKey(ref m, k);
        }

        return true;
    }
}
