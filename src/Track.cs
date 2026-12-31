// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
using System.IO;
using System.Linq;

partial class Studio
{
    Speakers speakers = new Speakers();
    bool importing, hear = true, triedSound;
    double clockOrigin, soundStart;
    int dragOffset;
    long lastHear;
    bool Supported(string f)
    {
        string[] ext =
        {
            ".mp3",
            ".wav",
            ".aac",
            ".ogg",
            ".opus",
            ".m4a",
            ".wma",
            ".mp4",
            ".mov",
            ".mkv",
            ".flac",
            ".aif",
            ".aiff",
            ".webm"
        };
        return Array.IndexOf(ext, Path.GetExtension(f).ToLowerInvariant()) >= 0;
    }

    void ConfigureSound()
    {
        AllowDrop = true;
        DragEnter += delegate (object s, DragEventArgs a)
        {
            var files = a.Data.GetData(DataFormats.FileDrop) as string[];
            if (!importing && files != null && files.Length == 1 && Supported(files[0]))
                a.Effect = DragDropEffects.Copy;
        };
        DragDrop += delegate (object s, DragEventArgs a)
        {
            var files = a.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length == 1)
                ImportFile(files[0]);
        };
    }

    void ImportDialog()
    {
        if (importing)
            return;
        Stop(true);
        EndEdit();
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Title = "导入本地音频或视频中的声音";
            d.Filter = "音频与视频|*.wav;*.mp3;*.m4a;*.aac;*.flac;*.ogg;*.opus;*.wma;*.aif;*.aiff;*.mp4;*.mov;*.mkv;*.webm";
            if (d.ShowDialog(this) == DialogResult.OK)
                ImportFile(d.FileName);
        }
    }

    async void ImportFile(string name)
    {
        if (importing || !Supported(name))
            return;
        Stop(true);
        EndEdit();
        if (pad.Busy)
            pad.Commit();
        importing = true;
        Invalidate();
        try
        {
            SoundClip clip = await Task.Run(delegate
            {
                return SoundClip.Import(name);
            });
            SetAudio(clip);
            Say("已导入 " + clip.Seconds.ToString("0.0") + " 秒音频");
        }
        catch (Exception e)
        {
            Error(e);
        }
        finally
        {
            importing = false;
            Invalidate();
        }
    }

    void SetAudio(SoundClip clip)
    {
        Change(delegate
        {
            reel.Sound = clip;
            reel.mute = false;
            reel.offset = 0;
            reel.frame = Math.Min(reel.frame, reel.Total - 1);
            reel.selected = reel.At(reel.frame);
        });
        if (clip != null)
        {
            FitAudio();
            pps = Math.Max(pps, 32);
            EnsureVisible();
        }

        Invalidate();
    }

    void FitAudio()
    {
        pps = Math.Max(.25f, Math.Min(180, (w - trackStart - 52) * reel.Fps / (float)reel.Total));
        scroll = 0;
        Invalidate();
    }

    void OffsetTo(int f)
    {
        Change(delegate
        {
            reel.offset = Math.Max(0, Math.Min(f, 3600 * reel.Fps));
            reel.frame = Math.Min(reel.frame, reel.Total - 1);
            reel.selected = reel.At(reel.frame);
        });
    }

    void FitLast()
    {
        if (reel.Total <= reel.PictureFrames)
            return;
        Change(delegate
        {
            reel.shots[reel.shots.Count - 1].frames += reel.Total - reel.PictureFrames;
        });
    }

    void Mute()
    {
        Change(delegate
        {
            reel.mute = !reel.mute;
        });
    }

    void AudioMenu()
    {
        if (importing)
            return;
        if (reel.Sound == null)
        {
            ImportDialog();
            return;
        }

        var m = MenuOf();
        var header = m.Items.Add(reel.Sound.Name + "   ·   " + reel.Sound.Seconds.ToString("0.00") + " 秒");
        header.Enabled = false;
        Item(m, reel.mute ? "取消静音" : "静音（导出也静音）", Mute);
        Item(m, hear ? "关闭拖动试听" : "开启拖动试听", delegate
        {
            hear = !hear;
            Invalidate();
        });
        Item(m, "声音从播放头开始", delegate
        {
            OffsetTo(reel.frame);
        });
        Item(m, "声音从零开始", delegate
        {
            OffsetTo(0);
        });
        Item(m, "显示完整时间轴", FitAudio);
        if (reel.Total > reel.PictureFrames)
            Item(m, "将末镜延长到声音结束", FitLast);
        m.Items.Add(new ToolStripSeparator());
        Item(m, "更换音频…", ImportDialog);
        Item(m, "移出本工程（可撤销）", delegate
        {
            SetAudio(null);
        });
        Popup(m);
    }

    void BeginClock()
    {
        speakers.Stop();
        triedSound = false;
        clockOrigin = firstFrame / (double)reel.Fps;
        watch.Restart();
        PlaybackFrame();
    }

    int PlaybackFrame()
    {
        double t = clockOrigin + watch.Elapsed.TotalSeconds;
        SoundClip clip = reel.Sound;
        if (clip != null && !reel.mute)
        {
            double a = reel.offset / (double)reel.Fps;
            if (!triedSound && t >= a)
            {
                triedSound = true;
                int pos = (int)Math.Round(Math.Max(0, t - a) * 48000);
                if (pos < clip.Count)
                {
                    soundStart = a + pos / 48000.0;
                    if (!speakers.Start(clip, pos, int.MaxValue))
                        Say("无法使用扬声器，正在无声预览");
                }
            }

            if (speakers.Running)
            {
                if (speakers.Complete)
                {
                    clockOrigin = soundStart + speakers.Samples / 48000.0;
                    watch.Restart();
                    t = clockOrigin;
                    speakers.Stop();
                }
                else
                {
                    double played = speakers.Seconds;
                    if (played >= 0)
                        t = soundStart + played;
                }
            }
        }

        return (int)Math.Floor(t * reel.Fps + .00001);
    }

    void PreviewAt(bool force)
    {
        if (reel.Sound == null || !hear || reel.mute || playing)
            return;
        long now = Stopwatch.GetTimestamp();
        if (!force && (now - lastHear) * 1000.0 / Stopwatch.Frequency < 73)
            return;
        lastHear = now;
        int pos = (int)Math.Round((reel.frame - reel.offset) * 48000.0 / reel.Fps);
        if (pos >= 0 && pos < reel.Sound.Count)
            speakers.Start(reel.Sound, pos, 7680);
        else
            speakers.Stop();
    }

    int audioHeight
    {
        get
        {
            return h >= 760 ? 65 : 52;
        }
    }

    int audioY
    {
        get
        {
            return h - 24 - audioHeight;
        }
    }

    void Wave(Graphics g)
    {
        int y = audioY, hh = audioHeight;
        SoundClip clip = reel.Sound;
        Box(g, field, 0, y, w, hh);
        Box(g, divider, trackStart - 1, y, 1, hh);
        if (clip == null)
        {
            IconAt(g, "wave", 47, y + hh / 2, mint);
            Box(g, C(0x192d32), trackStart + 3, y + 2, w - trackStart - 18, hh - 4, 6);
            Edge(g, C(0x2a534e), trackStart + 3, y + 2, w - trackStart - 18, hh - 4, 6);
            IconAt(g, "plus", trackStart + 27, y + hh / 2, mint);
            T(g, importing ? "正在读取音频…" : "导入音频", trackStart + 46, y, 139, hh, 15, mint, true);
            HitBox("emptyAudio", 0, y, w, hh, ImportDialog, "导入一条本地音轨    Ctrl+I", !importing);
            return;
        }

        Btn(g, "audioMenu", "", 6, y + (hh - 36) / 2, 40, 36, AudioMenu, "偏移、试听、替换和移出音轨", 0, false, true, "wave");
        Btn(g, "mute", "", 48, y + (hh - 36) / 2, 40, 36, Mute, "切换声音和导出静音状态", 0, reel.mute, true, reel.mute ? "silent" : "speaker");
        int start = FX(reel.offset), end = FX(reel.SoundEnd), x = Math.Max(trackStart + 1, start), to = Math.Min(w - 12, end);
        if (to <= x)
            return;
        Box(g, reel.mute ? C(0x2b3036) : C(0x15343a), x, y, to - x, hh, 4);
        Box(g, reel.mute ? divider : C(0x21504c), x, y, to - x, 20, 4);
        T(g, importing ? "正在读取音频…" : "≡   " + clip.Name + "     " + clip.Seconds.ToString("0.00") + " s", x + 8, y, to - x - 14, 20, 12, reel.mute ? muted : C(0xb8f7e4), true);
        int cy = y + 20 + (hh - 20) / 2;
        Color signal = reel.mute ? dim : mint;
        int half = (hh - 24) / 2;
        double factor = 1000.0 / pps;
        SmoothingMode mode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using (Pen p = new Pen(signal, 1.15f))
        {
            for (int col = x; col < to; col++)
            {
                int lo = Math.Max(0, (int)Math.Floor((col - start) * factor));
                int hi = Math.Min(clip.peaks.Length, (int)Math.Ceiling((col + 1 - start) * factor));
                int peak = 0;
                for (int k = lo; k < hi; k++)
                    if (clip.peaks[k] > peak)
                        peak = clip.peaks[k];
                float a = Math.Max(.48f, half * peak / (float)clip.max);
                g.DrawLine(p, col, cy - a, col, cy + a);
            }
        }

        g.SmoothingMode = mode;
    }
}
