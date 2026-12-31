// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

// Make a redistributable demo using only native marks and filtered noise.
// No drawing, recording or project from the local machine is used.
sealed class Harbor
{
    Shot shot;
    const int Dark = 0x262245;
    const int Rock = 0x3e3765;
    const int Rose = 0xf66d61;
    const int Cream = 0xffebbe;
    const int Warm = 0xffc276;
    void Shape(int rgb, params int[] xy)
    {
        var m = new Mark
        {
            tool = Tool.Bucket,
            ink = unchecked((int)0xff000000) | rgb,
            width = 1
        };
        var crossings = new List<double>();
        for (int y = 0; y < 1080; y++)
        {
            double scan = y + .5;
            crossings.Clear();
            for (int i = 0, last = xy.Length - 2; i < xy.Length; last = i, i += 2)
            {
                double a = xy[last + 1], b = xy[i + 1];
                if ((a > scan) != (b > scan))
                    crossings.Add(xy[last] + (xy[i] - xy[last]) * (scan - a) / (b - a));
            }

            crossings.Sort();
            for (int i = 0; i < crossings.Count; i += 2)
            {
                int x = Math.Max(0, (int)Math.Round(crossings[i])), end = Math.Min(1920, (int)Math.Round(crossings[i + 1]));
                if (end > x)
                    m.points.Add(new Node(x, y, end - x));
            }
        }

        if (m.points.Count > 0)
            shot.marks.Add(m);
    }

    void Rect(int c, int x, int y, int w, int h)
    {
        Shape(c, x, y, x + w, y, x + w, y + h, x, y + h);
    }

    void Sun(int x, int y, int r)
    {
        var pts = new List<int>();
        for (int a = 0; a < 360; a += 2)
        {
            pts.Add(x + (int)(r * Math.Cos(a * Math.PI / 180)));
            pts.Add(y + (int)(r * Math.Sin(a * Math.PI / 180)));
        }

        Shape(0xffedac, pts.ToArray());
    }

    void Sail(int x, int y, int size)
    {
        int z = size;
        Shape(Dark, x - z, y, x + z, y - 3, x + z * 3 / 5, y + z / 4, x - z * 2 / 3, y + z / 4);
        Rect(Dark, x - 3, y - z * 2, 6, z * 2);
        Shape(Cream, x - 12, y - z * 2 + 8, x - 12, y - 14, x - z + 9, y - 14);
        Shape(Rose, x + 10, y - z * 3 / 2, x + z * 4 / 5, y - 14, x + 10, y - 14);
        Shape(Dark, x, y - z * 2, x + z / 2, y - z * 2 + 10, x, y - z * 2 + 19);
        Rect(0xffb88b, x - z * 2, y + z / 3, z * 3, 4);
    }

    void Gull(int x, int y, int k)
    {
        Shape(Dark, x - k, y - k / 5, x - k / 2, y - k / 5, x, y, x + k / 2, y - k / 2, x + k, y - k * 3 / 5, x + k / 2, y - k / 3, x, y + k / 5, x - k / 2, y - k / 10);
    }

    void Beacon()
    {
        Shape(0xfaab76, 1330, 618, 1365, 292, 1465, 292, 1506, 622);
        Shape(Cream, 1330, 618, 1365, 292, 1413, 292, 1402, 618);
        Shape(0xc74c62, 1420, 618, 1427, 292, 1465, 292, 1506, 622);
        Shape(Rose, 1350, 433, 1479, 385, 1486, 451, 1342, 501);
        Shape(0x953356, 1425, 405, 1479, 385, 1486, 451, 1422, 475);
        Rect(Dark, 1400, 531, 32, 82);
        Rect(Dark, 1394, 357, 17, 35);
        Rect(Dark, 1364, 206, 101, 89);
        Rect(0xffc061, 1373, 215, 83, 66);
        Rect(Cream, 1374, 215, 40, 66);
        Rect(Dark, 1412, 212, 7, 76);
        Rect(Dark, 1412, 122, 6, 67);
        Shape(Dark, 1345, 210, 1415, 159, 1485, 210);
        Shape(Rose, 1345, 205, 1415, 159, 1394, 205);
        Rect(Dark, 1323, 289, 184, 16);
        Rect(Dark, 1323, 258, 184, 5);
        for (int x = 1326; x < 1507; x += 25)
            Rect(Dark, x, 258, 4, 34);
        Rect(Cream, 1494, 514, 174, 94);
        Rect(0xce5864, 1603, 514, 68, 94);
        Shape(Dark, 1477, 517, 1529, 461, 1650, 461, 1690, 517);
        Rect(Dark, 1532, 543, 23, 32);
        Rect(Dark, 1579, 543, 23, 32);
    }

    Shot Board(int index, string name, string note)
    {
        shot = new Shot
        {
            title = name,
            notes = note,
            frames = 60,
            audio = "远处传来一阵潮声",
            size = "远景",
            move = "固定"
        };
        int[] sky =
        {
            0x9da4db,
            0xe89298,
            0xff9e7c,
            0xc97f99,
            0x676295
        };
        int[] sea =
        {
            0x726f9e,
            0x836997,
            0x986891,
            0x665e91,
            0x414373
        };
        int sx = 540 + index * 54, sy = 385 + index * 58;
        Rect(sky[index], 0, 0, 1920, 1080);
        Shape(0xffb386, 0, 440, 470, 464, 920, 433, 1742, 479, 1920, 441, 1920, 721, 0, 721);
        Rect(0xffc489, 0, 543, 1920, 165);
        Sun(sx, sy, 216);
        Shape(0xffd8a2, 0, 241, 138, 241, 202, 223, 307, 223, 336, 236, 509, 247, 0, 251);
        Shape(0xffd29d, 832, 342, 919, 329, 998, 330, 1044, 317, 1190, 342);
        Shape(0xffcf94, 1460, 390, 1633, 361, 1699, 361, 1760, 336, 1920, 334, 1920, 390);
        Shape(0xd37387, 0, 532, 145, 518, 385, 620, 479, 650, 593, 695, 0, 710);
        Shape(0xab6384, 0, 541, 215, 616, 313, 622, 520, 697, 0, 720);
        Shape(0xd47384, 775, 706, 943, 656, 1010, 643, 1206, 571, 1440, 624, 1400, 730);
        Rect(sea[index], 0, 692, 1920, 388);
        Rect(0xffc39b, 0, 692, 1920, 6);
        var random = new Random(70);
        for (int y = 701; y < 1080; y += 9)
        {
            int w = random.Next(38, 214);
            Rect(y < 880 ? 0xffcf91 : 0xed9182, sx + random.Next(-92, 92) - w / 2, y, w, random.Next(2, 8));
            Rect(0xffb590, random.Next(8, 1310), y, random.Next(18, 156), 2);
        }

        Shape(Rock, 0, 639, 111, 675, 207, 677, 318, 712, 406, 731, 0, 738);
        Shape(0x635075, 875, 759, 929, 720, 1021, 705, 1157, 655, 1233, 659, 1369, 600, 1599, 640, 1920, 564, 1920, 781);
        if (index >= 3)
            Shape(0xffd690, 1374, 233, 775, 133, 771, 325, 1374, 251);
        Beacon();
        Shape(Rock, 1018, 789, 1087, 736, 1127, 731, 1264, 609, 1485, 586, 1709, 572, 1920, 440, 1920, 900);
        Shape(Dark, 1167, 825, 1210, 723, 1304, 676, 1340, 632, 1461, 607, 1647, 599, 1745, 533, 1920, 492, 1920, 861, 1724, 841, 1507, 825);
        Shape(0x5e466b, 1207, 720, 1275, 626, 1429, 598, 1649, 586, 1399, 630, 1360, 680, 1294, 700, 1248, 764);
        Shape(0xff956b, 1217, 644, 1264, 607, 1399, 587, 1667, 580, 1491, 600, 1345, 609);
        Shape(Rock, 918, 802, 985, 769, 1080, 773, 1172, 802);
        Sail(239 + index * 128, 866 - index * 18, 62 - index * 4);
        Gull(777 + index * 37, 218, 42);
        Gull(893 + index * 37, 152, 27);
        Gull(940 + index * 37, 231, 21);
        Shape(Dark, 0, 911, 139, 950, 281, 946, 469, 1023, 682, 1060, 731, 1080, 0, 1080);
        Shape(Dark, 941, 1080, 1157, 1024, 1211, 982, 1443, 948, 1516, 910, 1724, 865, 1920, 830, 1920, 1080);
        return shot;
    }

    static SoundClip Surf()
    {
        int count = SoundClip.Rate * 25 / 2;
        var pcm = new byte[count * 4];
        var rng = new Random(7107);
        double low = 0, high = 0;
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)SoundClip.Rate;
            double swell = Math.Pow(.5 + .5 * Math.Sin(t * 2.17 + Math.Sin(t * 1.4) * .59), 2.0);
            double rnd = rng.NextDouble() - .5;
            low += .04 * (rnd - low);
            high += .23 * (rnd - high);
            double env = Math.Min(1, Math.Min(t, 12.5 - t) * 2) * (.05 + .95 * swell);
            short sample = (short)((low * 24000 + high * 6000) * env);
            pcm[i * 4] = pcm[i * 4 + 2] = (byte)sample;
            pcm[i * 4 + 1] = pcm[i * 4 + 3] = (byte)(sample >> 8);
        }

        return new SoundClip("潮声.wav", pcm, new Guid("a1db6241-c793-4826-a5c3-da6a24df2032"));
    }

    public Reel Make()
    {
        var r = new Reel();
        r.shots.Clear();
        r.shots.Add(Board(0, "离岸", "风鼓起白帆，船驶离礁石。"));
        r.shots.Add(Board(1, "顺风", "帆船向右穿过海湾。"));
        r.shots.Add(Board(2, "归航", "白帆掠过落日的倒影。\r\n\r\n几只海鸥迎风掠过船头。"));
        r.shots.Add(Board(3, "亮灯", "灯塔亮起，余晖渐淡。"));
        r.shots.Add(Board(4, "入港", "船驶近灯塔，远处只剩海浪声。"));
        r.selected = 2;
        r.frame = r.Start(2) + 20;
        r.Sound = Surf();
        return r;
    }
}

partial class Studio
{
    void TestHarbor()
    {
        Use(Tool.Brush);
        grid = onion = hand = false;
        Stop(true);
        string file = Path.Combine(home, "Harbor.gstory");
        var sample = new Harbor().Make();
        sample.Write(file);
        var loaded = Reel.Read(file);
        Check(loaded.Total == 300 && loaded.shots.Count == 5 && loaded.Sound.Count == 600000, "Harbor example round trip");
        ClientSize = new Size(1536, 946);
        LoadReel(loaded, "归航.gstory", false);
        color = palette[0];
        SetPixels(6, false);
        pressure = true;
        notice = "";
        pps = 101;
        ShotPic("harbor.png");
        ShowPalette();
        ShotPic("harbor-wheel.png");
        pad.ClosePalette();

        int x = (int)((FX(reel.Start(3)) - 10) * scaleUI);
        int y = (int)((rowY + rowH / 2) * scaleUI);
        OnMouseDown(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left, 1, x, y, 0));
        PreviewTrim(ux(x) + 51);
        Check(trimming != null && trimming.frames == 72 && reel.Sound.Count == 600000, "Waveform-aligned preview at 3 seconds");
        ShotPic("harbor-trim.png");
        PressToolKey(System.Windows.Forms.Keys.Escape);
    }
}
