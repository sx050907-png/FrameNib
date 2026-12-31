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
using System.Globalization;
using System.Threading.Tasks;

struct Node
{
    public float x, y, w;
    public Node(float x0, float y0, float w0)
    {
        x = x0;
        y = y0;
        w = w0;
    }

    public PointF P
    {
        get
        {
            return new PointF(x, y);
        }
    }
}

enum Tool
{
    Brush,
    Wide,
    Rubber,
    Line,
    Arrow,
    Box,
    Oval,
    Bucket,
    Tint
}

class Mark
{
    public Mark original;
    public PenMap pose;
    public Tool tool;
    public int ink;
    public float width;
    public List<Node> points = new List<Node>();
    public bool Shape
    {
        get
        {
            return tool >= Tool.Line && tool <= Tool.Oval;
        }
    }

    public void Trace(Graphics g, Node a, Node b)
    {
        float w = (a.w + b.w) * .5f;
        Color co = tool == Tool.Rubber ? (g.CompositingMode == CompositingMode.SourceCopy ? Color.Transparent : Color.White) : Color.FromArgb(ink);
        using (Pen pen = new Pen(co, w))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            float dx = b.x - a.x, dy = b.y - a.y;
            if (dx * dx + dy * dy < .002)
            {
                using (Brush fill = new SolidBrush(co))
                    g.FillEllipse(fill, a.x - w / 2, a.y - w / 2, w, w);
            }
            else if (tool == Tool.Box || tool == Tool.Oval)
            {
                float x = Math.Min(a.x, b.x), y = Math.Min(a.y, b.y);
                if (Math.Abs(dx) < .1f || Math.Abs(dy) < .1f)
                    g.DrawLine(pen, a.P, b.P);
                else if (tool == Tool.Oval)
                    g.DrawEllipse(pen, x, y, Math.Abs(dx), Math.Abs(dy));
                else
                    g.DrawRectangle(pen, x, y, Math.Abs(dx), Math.Abs(dy));
            }
            else
            {
                g.DrawLine(pen, a.P, b.P);
                if (tool == Tool.Arrow)
                {
                    double t = Math.Atan2(dy, dx);
                    double len = Math.Min(Math.Sqrt(dx * dx + dy * dy) * .45, Math.Max(25, w * 4));
                    foreach (double s in new double[]
                    {
                        t + .48,
                        t - .48
                    }

                    )
                        g.DrawLine(pen, b.P, new PointF(b.x - (float)(Math.Cos(s) * len), b.y - (float)(Math.Sin(s) * len)));
                }
            }
        }
    }

    public void Paint(Graphics g)
    {
        if (points.Count == 0)
            return;
        if (Shape || points.Count == 1)
            Trace(g, points[0], points[points.Count - 1]);
        else
            for (int i = 1; i < points.Count; i++)
                Trace(g, points[i - 1], points[i]);
    }
}

class Shot
{
    public string title = "", notes = "", audio = "", size = "未指定", move = "固定";
    public int frames = 48;
    public List<Mark> marks = new List<Mark>();
    public int version;
    public Shot Copy()
    {
        Shot s = (Shot)MemberwiseClone();
        s.marks = new List<Mark>(marks);
        return s;
    }

    public Bitmap Render(int w, int h, int full, float zoom = 1, float ox = 0, float oy = 0)
    {
        if (marks.Any(m => m.tool == Tool.Bucket))
            return Bucket.Composite(this, w, h, full, zoom, ox, oy);
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(w * zoom / full, w * zoom / full);
            foreach (Mark m in marks)
                m.Paint(g);
        }

        return b;
    }
}

class Reel
{
    public int W = 1920, H = 1080, Fps = 24;
    public int selected = 0, frame = 0;
    public List<Shot> shots = new List<Shot>
    {
        new Shot()
    };
    public SoundClip Sound;
    public int offset;
    public bool mute;
    public int PictureFrames
    {
        get
        {
            return shots.Sum(s => s.frames);
        }
    }

    public int SoundEnd
    {
        get
        {
            return Sound == null ? 0 : offset + Sound.Frames(Fps);
        }
    }

    public int Total
    {
        get
        {
            return Math.Max(PictureFrames, SoundEnd);
        }
    }

    public Shot Current
    {
        get
        {
            return shots[selected];
        }
    }

    public int Start(int i)
    {
        int s = 0;
        for (int j = 0; j < i; j++)
            s += shots[j].frames;
        return s;
    }

    public int At(int f)
    {
        for (int j = 0; j < shots.Count; j++)
        {
            f -= shots[j].frames;
            if (f < 0)
                return j;
        }

        return shots.Count - 1;
    }

    public Reel Copy()
    {
        Reel x = (Reel)MemberwiseClone();
        x.shots = shots.Select(s => s.Copy()).ToList();
        return x;
    }

    public string Time(int f)
    {
        return string.Format("{0:00}:{1:00}:{2:00}:{3:00}", f / Fps / 3600, f / Fps / 60 % 60, f / Fps % 60, f % Fps);
    }

    static int Check(int v, int low, int high)
    {
        if (v < low || v > high)
            throw new InvalidDataException("工程数据超出范围");
        return v;
    }

    public void Write(string file, bool autosave = false)
    {
        string tmp = file + "." + Guid.NewGuid().ToString("N") + ".writing";
        using (FileStream stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write))
        using (BinaryWriter b = new BinaryWriter(stream, Encoding.UTF8))
        {
            bool fill = shots.Any(s => s.marks.Any(m => m.tool == Tool.Bucket));
            b.Write(fill ? (Sound == null ? 0x33524a47 : 0x34524a47) : (Sound == null ? 0x31524a47 : 0x32524a47));
            b.Write(W);
            b.Write(H);
            b.Write(Fps);
            b.Write(selected);
            b.Write(frame);
            b.Write(shots.Count);
            foreach (Shot s in shots)
            {
                b.Write(s.frames);
                b.Write(s.title);
                b.Write(s.notes);
                b.Write(s.audio);
                b.Write(s.size);
                b.Write(s.move);
                b.Write(s.marks.Count);
                foreach (Mark m in s.marks)
                {
                    b.Write((byte)m.tool);
                    b.Write(m.ink);
                    b.Write(m.width);
                    b.Write(m.points.Count);
                    foreach (Node p in m.points)
                    {
                        b.Write(p.x);
                        b.Write(p.y);
                        b.Write(p.w);
                    }
                }
            }

            if (Sound != null)
            {
                b.Write(offset);
                b.Write(mute);
                Sound.Write(b, file, autosave);
            }

            b.Write(0x454e4421);
            b.Flush();
            stream.Flush(true);
        }

        if (File.Exists(file))
            File.Replace(tmp, file, null);
        else
            File.Move(tmp, file);
    }

    public static Reel Read(string file)
    {
        if (new FileInfo(file).Length > 512L * 1024 * 1024)
            throw new InvalidDataException("文件过大");
        using (BinaryReader b = new BinaryReader(File.OpenRead(file), Encoding.UTF8))
        {
            int sig = b.ReadInt32();
            bool fill = sig == 0x33524a47 || sig == 0x34524a47;
            if (!fill && sig != 0x31524a47 && sig != 0x32524a47)
                throw new InvalidDataException("无法识别这个工程");
            Reel r = new Reel();
            r.shots.Clear();
            r.W = Check(b.ReadInt32(), 360, 4096);
            r.H = Check(b.ReadInt32(), 360, 4096);
            r.Fps = Check(b.ReadInt32(), 1, 120);
            int i0 = b.ReadInt32(), f = b.ReadInt32();
            int n = Check(b.ReadInt32(), 1, 10000);
            for (int i = 0; i < n; i++)
            {
                Shot s = new Shot();
                s.frames = Check(b.ReadInt32(), 1, 8640000);
                s.title = b.ReadString();
                s.notes = b.ReadString();
                s.audio = b.ReadString();
                s.size = b.ReadString();
                s.move = b.ReadString();
                int nm = Check(b.ReadInt32(), 0, 1000000);
                for (int j = 0; j < nm; j++)
                {
                    Mark m = new Mark();
                    m.tool = (Tool)Check(b.ReadByte(), 0, fill ? 7 : 6);
                    m.ink = b.ReadInt32();
                    m.width = b.ReadSingle();
                    int k = Check(b.ReadInt32(), 1, 20000000);
                    for (int ii = 0; ii < k; ii++)
                    {
                        Node p = new Node(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                        if (m.tool == Tool.Bucket)
                        {
                            if (!(p.x >= 0 && p.y >= 0 && p.w >= 1 && p.x + p.w <= r.W && p.y < r.H))
                                throw new InvalidDataException("填色区域有误");
                        }
                        else if (!(Math.Abs(p.x) < 1e5 && Math.Abs(p.y) < 1e5 && p.w > 0 && p.w < 1000))
                            throw new InvalidDataException("笔迹数据有误");
                        m.points.Add(p);
                    }

                    s.marks.Add(m);
                }

                r.shots.Add(s);
            }

            if (sig == 0x32524a47 || sig == 0x34524a47)
            {
                r.offset = Check(b.ReadInt32(), 0, 8640000);
                r.mute = b.ReadBoolean();
                r.Sound = SoundClip.Read(b, file);
            }

            if (b.ReadInt32() != 0x454e4421)
                throw new InvalidDataException("工程不完整");
            r.selected = Check(i0, 0, n - 1);
            r.frame = Check(f, 0, r.Total - 1);
            return r;
        }
    }
}
