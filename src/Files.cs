// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net;
using System.IO.Pipes;
using System.Security.Principal;
using System.Security.AccessControl;

partial class Studio
{
    bool exporting;
    void FileMenu()
    {
        var m = MenuOf();
        HoldSettings(m);
        Item(m, "导入音频…        Ctrl+I", ImportDialog);
        m.Items.Add(new ToolStripSeparator());
        Item(m, "新建分镜…        Ctrl+N", NewMenu);
        Item(m, "打开工程…        Ctrl+O", OpenPicker);
        Item(m, "打开自动草稿…", DraftOpen);
        m.Items.Add(new ToolStripSeparator());
        Item(m, "保存工程           Ctrl+S", delegate
        {
            Save(false);
        });
        Item(m, "另存为…", delegate
        {
            Save(true);
        });
        Popup(m);
    }

    void NewMenu()
    {
        var m = MenuOf();
        Item(m, "横屏    1920 × 1080", delegate
        {
            New(1920, 1080);
        });
        Item(m, "竖屏    1080 × 1920", delegate
        {
            New(1080, 1920);
        });
        Item(m, "方形    1080 × 1080", delegate
        {
            New(1080, 1080);
        });
        Popup(m);
    }

    void New(int width, int height)
    {
        if (!DiscardOK())
            return;
        LoadReel(new Reel { W = width, H = height }, "", false);
    }

    void LoadReel(Reel r, string path, bool recover)
    {
        FinishTrim(false);
        notice = "";
        pad.ResetView();
        reel = r;
        undo.Clear();
        redo.Clear();
        project = path;
        ClearThumbs();
        modified = recover;
        revision++;
        safeRevision = revision;
        DraftPath();
        scroll = 0;
        pps = 112;
        focusView = false;
        sheets = false;
        Stop(false);
        EndEdit();
        Sync();
        Arrange();
        EnsureVisible();
        Invalidate();
    }

    bool DiscardOK()
    {
        if (importing)
        {
            Say("正在处理音频，请稍候");
            return false;
        }

        if (exporting)
        {
            Say("请等导出完成");
            return false;
        }

        Stop(false);
        if (pad.Busy)
            pad.Commit();
        EndEdit();
        if (!modified)
            return true;
        DialogResult res = MessageBox.Show(this, "当前分镜有改动。要先保存工程吗？\n选「否」仍会保留一份自动草稿。", "FrameNib", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (res == DialogResult.Yes)
            return Save(false);
        if (res == DialogResult.No)
        {
            try
            {
                if (safeRevision != revision)
                {
                    if (savingDraft)
                        DraftPath();
                    Directory.CreateDirectory(Path.GetDirectoryName(draft));
                    reel.Write(draft, true);
                    safeRevision = revision;
                }

                return true;
            }
            catch (Exception e)
            {
                Error(e);
            }
        }

        return false;
    }

    void Error(Exception e)
    {
        MessageBox.Show(this, e.Message, "FrameNib  ·  操作未完成", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    bool Save(bool another)
    {
        Stop(true);
        if (pad.Busy)
            pad.Commit();
        EndEdit();
        string path = project;
        if (another || path == "")
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "FrameNib分镜工程 (*.gstory)|*.gstory";
                d.FileName = path == "" ? "新分镜.gstory" : Path.GetFileName(path);
                d.InitialDirectory = path == "" ? home : Path.GetDirectoryName(path);
                d.DefaultExt = "gstory";
                d.OverwritePrompt = true;
                if (d.ShowDialog(this) != DialogResult.OK)
                    return false;
                path = d.FileName;
            }

        try
        {
            reel.Write(path);
            modified = false;
            safeRevision = revision;
            project = path;
            Say("已保存工程");
            return true;
        }
        catch (Exception e)
        {
            Error(e);
            return false;
        }
    }

    void OpenPicker()
    {
        OpenChoose(false);
    }

    void DraftOpen()
    {
        OpenChoose(true);
    }

    void OpenChoose(bool recover)
    {
        if (!DiscardOK())
            return;
        string folder = recover ? Path.Combine(home, "草稿") : home;
        if (!Directory.Exists(folder))
        {
            Say("目前没有自动草稿");
            return;
        }

        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Title = recover ? "恢复草稿" : "打开工程";
            d.Filter = "FrameNib分镜工程 (*.gstory)|*.gstory";
            d.InitialDirectory = folder;
            if (d.ShowDialog(this) != DialogResult.OK)
                return;
            try
            {
                Reel result = Reel.Read(d.FileName);
                LoadReel(result, recover ? "" : d.FileName, recover);
            }
            catch (Exception e)
            {
                Error(e);
            }
        }
    }

    void ExportMenu()
    {
        if (exporting)
        {
            Say("正在导出");
            return;
        }

        var m = MenuOf();
        Item(m, reel.Sound != null && !reel.mute ? "动态分镜     MP4（含声音）" : "动态分镜     MP4（无声）", delegate
        {
            Export(0);
        });
        if (reel.W >= reel.H)
            Item(m, "当前六格分镜页     PNG", delegate
            {
                Export(4);
            });
        Item(m, "本镜画面     PNG", delegate
        {
            Export(1);
        });
        Item(m, "全部镜头     PNG 序列", delegate
        {
            Export(2);
        });
        Item(m, "图文分镜表     HTML（可打印）", delegate
        {
            Export(3);
        });
        Popup(m);
    }

    async void Export(int mode)
    {
        Stop(true);
        EndEdit();
        if (exporting)
            return;
        string name = project == "" ? "分镜" : Path.GetFileNameWithoutExtension(project);
        string path = "";
        if (mode == 2)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.SelectedPath = home;
                d.Description = "选择位置，程序会新建一个镜头图片文件夹";
                if (d.ShowDialog(this) != DialogResult.OK)
                    return;
                path = Path.Combine(d.SelectedPath, name + "-镜头-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            }
        }
        else
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = mode == 0 ? "动态分镜 (*.mp4)|*.mp4" : (mode == 1 || mode == 4) ? "PNG 图片 (*.png)|*.png" : "分镜表 (*.html)|*.html";
                d.InitialDirectory = project == "" ? home : Path.GetDirectoryName(project);
                d.FileName = name + (mode == 4 ? "-分镜页" + (ActivePage + 1).ToString("D2") : mode == 1 ? "-" + (reel.selected + 1).ToString("D3") : "");
                d.OverwritePrompt = true;
                if (d.ShowDialog(this) != DialogResult.OK)
                    return;
                path = d.FileName;
            }
        }

        Reel snapshot = reel.Copy();
        exporting = true;
        Say("正在导出，请稍候");
        try
        {
            await Task.Run(delegate
            {
                Publish(snapshot, mode, path);
            });
            Say("导出完成");
            MessageBox.Show(this, "已保存到\n" + path, "FrameNib  ·  导出完成");
        }
        catch (Exception e)
        {
            Error(e);
        }
        finally
        {
            exporting = false;
        }
    }

    static void Publish(Reel r, int mode, string target)
    {
        if (mode == 2)
        {
            Directory.CreateDirectory(target);
            for (int i = 0; i < r.shots.Count; i++)
                using (Bitmap b = r.shots[i].Render(r.W, r.H, r.W))
                    b.Save(Path.Combine(target, "shot-" + (i + 1).ToString("D3") + ".png"), ImageFormat.Png);
            return;
        }

        string path = Path.Combine(Path.GetDirectoryName(target), ".writing-" + Guid.NewGuid().ToString("N") + Path.GetExtension(target));
        if (mode == 0)
            Film(r, path);
        if (mode == 1)
            using (Bitmap b = r.Current.Render(r.W, r.H, r.W))
                b.Save(path, ImageFormat.Png);
        if (mode == 4)
            using (Bitmap b = SheetBitmap(r, r.selected / 6))
                b.Save(path, ImageFormat.Png);
        if (mode == 3)
            Table(r, path, Path.GetFileNameWithoutExtension(target));
        if (File.Exists(target))
            File.Replace(path, target, null);
        else
            File.Move(path, target);
    }

    static string Html(string s)
    {
        return WebUtility.HtmlEncode(s);
    }

    static void Table(Reel r, string path, string name)
    {
        using (StreamWriter s = new StreamWriter(path, false, Encoding.UTF8))
        {
            s.Write("<!doctype html><html lang='zh'><meta charset='utf-8'><title>" + Html(name) + "</title><style>body{font:15px/1.6 Microsoft YaHei UI,sans-serif;color:#202632;max-width:1130px;margin:36px auto;padding:0 20px}header{border-bottom:3px solid #202632;padding-bottom:12px}h1{font-size:29px;margin:8px 0}section{display:flex;gap:22px;break-inside:avoid;border-bottom:1px solid #acb4bf;padding:19px 0}img{width:42%;max-height:320px;object-fit:contain;align-self:flex-start;border:1px solid #acb4bf}small{color:#52657a;font-weight:bold}p{white-space:pre-wrap;overflow-wrap:anywhere;margin:4px 0 9px}h3{margin:0 0 6px}div{width:55%}@media print{body{margin:0;font-size:11px}section{padding:12px 0}img{max-height:250px}}</style><header>FrameNib　 /　 分镜表<h1>" + Html(name) + "</h1>" + r.shots.Count + " 镜　 ·　 " + r.Time(r.Total) + "　 ·　 " + r.Fps + " fps</header>");
            int frame = 0;
            for (int i = 0; i < r.shots.Count; i++)
            {
                Shot q = r.shots[i];
                using (Bitmap b = q.Render(r.W / 2, r.H / 2, r.W))
                using (MemoryStream m = new MemoryStream())
                {
                    b.Save(m, ImageFormat.Png);
                    s.Write("<section><img alt='镜头" + (i + 1) + "' src='data:image/png;base64," + Convert.ToBase64String(m.ToArray()) + "'><div><h3>" + (i + 1).ToString("D2") + "　" + Html(q.title) + "</h3><small>" + r.Time(frame) + "　/　" + ((q.frames + (i == r.shots.Count - 1 ? r.Total - r.PictureFrames : 0)) / (float)r.Fps).ToString("0.###") + " 秒　/　" + Html(q.size) + " · " + Html(q.move) + "</small><p>" + Html(q.notes) + "</p><small>台词与声音</small><p>" + Html(q.audio) + "</p></div></section>");
                    frame += q.frames;
                }
            }

            s.Write("</html>");
        }
    }

    static void Film(Reel r, string path)
    {
        bool sound = r.Sound != null && !r.mute;
        string channel = "framenib-" + Guid.NewGuid().ToString("N");
        string audioArgs = "-an ";
        if (sound)
        {
            string duration = (r.Total / (double)r.Fps).ToString("0.000000000", System.Globalization.CultureInfo.InvariantCulture);
            int delay = (int)Math.Round(r.offset * 48000.0 / r.Fps);
            audioArgs = @"-thread_queue_size 512 -f s16le -ar 48000 -ac 2 -i \\.\pipe\" + channel + " -map 0:v:0 -map 1:a:0 -af adelay=" + delay + "S:all=1,apad,atrim=duration=" + duration + " -c:a aac -b:a 192k ";
        }

        string args = "-hide_banner -nostdin -loglevel error -thread_queue_size 32 -f image2pipe -framerate " + r.Fps + " -vcodec png -i pipe:0 " + audioArgs + "-c:v libx264 -preset veryfast -crf 15 -pix_fmt yuv420p -movflags +faststart -f mp4 \"" + path + "\"";
        var si = new ProcessStartInfo(SoundClip.FF(), args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };
        var acl = new PipeSecurity();
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        using (NamedPipeServerStream pipe = sound ? new NamedPipeServerStream(channel, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536, acl) : null)
        using (Process p = Process.Start(si))
        {
            var err = p.StandardError.ReadToEndAsync();
            Exception problem = null;
            Task send = null;
            if (sound)
            {
                send = Task.Run(delegate
                {
                    pipe.WaitForConnection();
                    try
                    {
                        pipe.Write(r.Sound.pcm, 0, r.Sound.pcm.Length);
                    }
                    finally
                    {
                        pipe.Close();
                    }
                });
            }

            try
            {
                using (Stream input = p.StandardInput.BaseStream)
                {
                    for (int j = 0; j < r.shots.Count; j++)
                    {
                        Shot s = r.shots[j];
                        int count = s.frames + (j == r.shots.Count - 1 ? r.Total - r.PictureFrames : 0);
                        using (Bitmap pic = s.Render(r.W, r.H, r.W))
                        using (MemoryStream buf = new MemoryStream())
                        {
                            pic.Save(buf, ImageFormat.Png);
                            byte[] data = buf.ToArray();
                            for (int i = 0; i < count; i++)
                                input.Write(data, 0, data.Length);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                problem = e;
            }
            finally
            {
                try
                {
                    p.StandardInput.Close();
                }
                catch
                {
                }
            }

            p.WaitForExit();
            string errors = err.Result;
            if (p.ExitCode != 0 || problem != null)
                throw new IOException("视频导出失败。" + errors + (problem == null ? "" : problem.Message));
            if (send != null)
                send.GetAwaiter().GetResult();
        }
    }
}
