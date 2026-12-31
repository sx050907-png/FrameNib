// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Globalization;
using System.Windows.Forms;

partial class Studio
{
    const int FirstWidth = 393;
    int sizeStart, sizeEnd;
    string WidthPath
    {
        get
        {
            return Path.Combine(home, testing ? "test-prefs" : "草稿", "FrameNib-工具尺寸.ini");
        }
    }

    bool adjustable
    {
        get
        {
            return tool != Tool.Bucket && !picking && !hand;
        }
    }

    int MinimumWidth(Tool which)
    {
        return which == Tool.Tint ? 2 : 1;
    }

    int MaximumWidth(Tool which)
    {
        return which == Tool.Rubber ? 480 : which == Tool.Tint || which == Tool.Wide ? 320 : 160;
    }

    string WidthName
    {
        get
        {
            return names[(int)tool].Replace("涂色", "") + (tool == Tool.Rubber ? "大小" : "粗细");
        }
    }

    void LoadWidths()
    {
        try
        {
            string file = WidthPath;
            if (!testing && !File.Exists(file))
                file = Path.Combine(home, "草稿", "格间-工具尺寸.ini");
            if (!File.Exists(file))
                return;
            string[] parts = File.ReadAllText(file).Trim().Split(',');
            for (int i = 0; i < Math.Min(parts.Length, sizes.Length); i++)
            {
                int n;
                if (i != (int)Tool.Bucket && int.TryParse(parts[i], out n) && n >= MinimumWidth((Tool)i) && n <= MaximumWidth((Tool)i))
                    sizes[i] = n;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    void SaveWidths()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WidthPath));
            File.WriteAllText(WidthPath, string.Join(",", sizes.Select(s => s.ToString("0", CultureInfo.InvariantCulture))));
        }
        catch (Exception)
        {
            Say("本次调节已生效，暂时无法保存尺寸");
        }
    }

    void SetPixels(int n, bool save)
    {
        if (tool == Tool.Bucket || picking)
            return;
        int v = Math.Max(MinimumWidth(tool), Math.Min(MaximumWidth(tool), n));
        if (v != sizes[(int)tool])
        {
            sizes[(int)tool] = v;
            Invalidate();
            pad.Invalidate();
        }

        if (save)
            SaveWidths();
    }

    void Nudge(int direction)
    {
        if (picking)
            return;
        if (tool == Tool.Bucket)
        {
            SetGap(gapRadius + direction);
            return;
        }

        int n = (int)SizeOf(tool);
        int baseValue = direction < 0 ? n - 1 : n;
        int step = baseValue < 20 ? 1 : baseValue < 100 ? 5 : baseValue < 200 ? 10 : 20;
        SetPixels(n + direction * step, true);
    }

    void WidthDrag(int x)
    {
        float f = Math.Max(0, Math.Min(1, (x - sizeStart) / (float)Math.Max(1, sizeEnd - sizeStart)));
        if (x <= sizeStart + 1)
            f = 0;
        if (x >= sizeEnd - 1)
            f = 1;
        SetPixels(MinimumWidth(tool) + (int)Math.Round((MaximumWidth(tool) - MinimumWidth(tool)) * f * f), false);
    }

    public bool Sizing
    {
        get
        {
            return drag == "size";
        }
    }

    void WidthRow(Graphics g, int x, int width)
    {
        int sx = x + 39, right = x + width - 39;
        Btn(g, "widthDown", "", x, 64, 32, 36, delegate
        {
            Nudge(-1);
        }, "减小尺寸    [", 1, false, SizeOf(tool) > MinimumWidth(tool), "minus");
        Btn(g, "widthUp", "", right + 6, 64, 32, 36, delegate
        {
            Nudge(1);
        }, "增大尺寸    ]", 1, false, SizeOf(tool) < MaximumWidth(tool), "plus");
        sizeStart = sx + 5;
        sizeEnd = right - 5;
        float f = (float)Math.Sqrt((SizeOf(tool) - MinimumWidth(tool)) / (MaximumWidth(tool) - MinimumWidth(tool)));
        int knob = (int)Math.Round(sizeStart + (sizeEnd - sizeStart) * f);
        T(g, WidthName, sx, 59, right - sx - 49, 20, 12, white, true);
        T(g, SizeOf(tool).ToString("0") + " px", right - 63, 58, 61, 22, 14, accent, true, 2);
        Box(g, C(0x525e6e), sizeStart, 89, sizeEnd - sizeStart, 4, 2);
        Box(g, accent, sizeStart, 89, knob - sizeStart, 4, 2);
        Dot(g, white, knob, 91, 13);
        HitBox("size", sx - 3, 79, right - sx + 6, 26, delegate
        {
        }, "拖动改变" + WidthName);
        HitBox("exactSize", sx - 3, 59, right - sx + 6, 20, SizeDialog, "点按选择预设或输入像素");
    }

    void StandardWidthBar(Graphics g)
    {
        bool canPress = tool == Tool.Brush || tool == Tool.Wide;
        int x = FirstWidth, room = ins - 188 - x;
        if (room >= 350)
        {
            float d = (float)Math.Min(29, Math.Max(3, Math.Sqrt(SizeOf(tool)) * 2.15));
            if (tool == Tool.Rubber)
            {
                Dot(g, white, x + 15, 82, d);
                Dot(g, chrome, x + 15, 82, Math.Max(0, d - 4));
            }
            else
            {
                Dot(g, muted, x + 15, 82, d + 2);
                Dot(g, color, x + 15, 82, d);
            }

            HitBox("penPreview", x, 61, 32, 42, SizeDialog, "选择尺寸");
            x += 42;
            room -= 42;
        }

        int width = Math.Min(346, room - (canPress ? 45 : 0));
        WidthRow(g, x, width);
        if (canPress)
            Btn(g, "pressure", "", x + width + 5, 64, 38, 36, delegate
            {
                pressure = !pressure;
                Invalidate();
            }, "开关笔压", 0, pressure, true, "pressure");
    }

    void TintWidthBar(Graphics g)
    {
        int x = FirstWidth, right = ins - (ins < 1110 ? 10 : 188);
        if (right - x > 565)
        {
            Box(g, color, x, 68, 26, 26, 6);
            Edge(g, muted, x, 68, 26, 26, 6);
            HitBox("paintColour", x - 4, 62, 35, 39, PickColor, "选择彩笔颜色");
            Dot(g, white, x + 49, 81, 19);
            HitBox("whiteTint", x + 33, 62, 32, 39, delegate
            {
                color = Color.White;
                Invalidate();
            }, "白色");
            x += 73;
        }

        int span = right - x;
        int width = Math.Min(319, (int)((span - 86) * .622));
        WidthRow(g, x, width);
        x += width + 11;
        int opacityW = Math.Min(169, right - x - 87);
        PaintSlider(g, x, opacityW, "不透明度", paintOpacity + "%", paintOpacity / 100f, true);
        x += opacityW + 5;
        Btn(g, "pressure", "", x, 64, 37, 36, delegate
        {
            pressure = !pressure;
            Invalidate();
        }, "开关彩笔压感", 0, pressure, true, "pressure");
        Btn(g, "resetTint", "", x + 40, 64, 37, 36, delegate
        {
            ResetPaint();
            SaveWidths();
        }, "重置上色参数", 0, false, true, "reset");
    }

    void FocusWidths(Graphics g)
    {
        if (!adjustable)
            return;
        int x = w / 2 + 222;
        Btn(g, "focusDown", "", x, 5, 33, 35, delegate
        {
            Nudge(-1);
        }, "减小尺寸", 1, false, true, "minus");
        Btn(g, "focusSize", ((int)SizeOf(tool)).ToString() + " px", x + 35, 5, 65, 35, SizeDialog, "输入尺寸");
        Btn(g, "focusUp", "", x + 102, 5, 33, 35, delegate
        {
            Nudge(1);
        }, "增大尺寸", 1, false, true, "plus");
    }

    void SizeDialog()
    {
        if (pad.Busy || picking || tool == Tool.Bucket)
            return;
        Stop(true);
        EndEdit();
        pad.ClosePalette();
        using (Form f = new Form())
        {
            f.Text = WidthName;
            f.StartPosition = FormStartPosition.CenterParent;
            f.Font = Font;
            f.ClientSize = new Size(446, 206);
            f.BackColor = chrome;
            f.ForeColor = white;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MinimizeBox = f.MaximizeBox = false;
            int max = MaximumWidth(tool), min = MinimumWidth(tool);
            var val = new NumericUpDown
            {
                Bounds = new Rectangle(23, 25, 116, 37),
                Minimum = min,
                Maximum = max,
                Value = (decimal)SizeOf(tool),
                Font = Face(20, false, true)
            };
            f.Controls.Add(val);
            f.Controls.Add(new Label { Text = "px      " + min + " – " + max + " px", Bounds = new Rectangle(150, 28, 242, 30) });
            int[] presets = tool == Tool.Rubber ? new[]
            {
                5,
                15,
                30,
                60,
                120,
                240
            }

            : max >= 320 ? new[]
            {
                3,
                8,
                18,
                36,
                72,
                144
            }

            : new[]
            {
                1,
                3,
                5,
                10,
                20,
                48
            };
            int i = 0;
            foreach (int p in presets)
            {
                int px = p;
                var b = new Button
                {
                    Text = px.ToString(),
                    Bounds = new Rectangle(22 + i * 68, 74, 60, 48),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = raised,
                    ForeColor = white
                };
                b.Click += delegate
                {
                    val.Value = px;
                };
                f.Controls.Add(b);
                i++;
            }

            var cancel = new Button
            {
                Text = "取消",
                Bounds = new Rectangle(212, 148, 98, 38),
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.Cancel
            };
            var ok = new Button
            {
                Text = "确定",
                Bounds = new Rectangle(323, 148, 98, 38),
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.OK,
                BackColor = accent,
                ForeColor = back
            };
            f.Controls.Add(cancel);
            f.Controls.Add(ok);
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            f.Shown += delegate
            {
                val.Focus();
                val.Select(0, val.Text.Length);
            };
            if (f.ShowDialog(this) == DialogResult.OK)
                SetPixels((int)val.Value, true);
        }
    }
}
