// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio
{
    void DrawUI(Graphics g)
    {
        g.Clear(back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scaleUI, scaleUI);
        hits.Clear();
        if (focusView)
        {
            Box(g, top, 0, 0, w, 45);
            T(g, "# " + (reel.selected + 1).ToString("D2"), 18, 0, 82, 45, 16, white, true);
            Btn(g, "pause", "", 84, 5, 36, 34, Play, "播放或暂停   Space", 0, false, true, playing ? "pause" : "play");
            T(g, reel.Time(reel.frame), 122, 0, 144, 45, 17, accent, true, 1, true);
            if (picking)
                MoveFocusBar(g);
            else
            {
                FocusStrip(g);
                FocusWidths(g);
            }

            Btn(g, "settings", "", w - 166, 4, 44, 37, ToggleSettings, "长按轮盘设置", 0, false, true, "gear");
            Btn(g, "openPad", "", w - 113, 4, 44, 37, ShowPalette, "工具盘", 1, pad.MenuVisible, true, "wheel");
            Btn(g, "return", "", w - 60, 4, 44, 37, ShowFocus, "退出专注绘制   F", 1, false, true, "full");
            return;
        }

        Box(g, top, 0, 0, w, 58);
        Box(g, divider, 0, 57, w, 1);
        Brand.Draw(g, 16, 12, 34);
        using (Font nameFont = new Font("Segoe UI", 19, FontStyle.Bold, GraphicsUnit.Pixel))
            g.DrawString("FrameNib", nameFont, Brushes.White, 54, 16);
        L(g, divider, 155, 16, 155, 42);
        Btn(g, "file", "", 163, 10, 44, 38, FileMenu, "文件  ·  新建、打开和管理工程", 0, false, true, "folder");
        Btn(g, "save", "", 213, 10, 44, 38, delegate
        {
            Save(false);
        }, "保存工程    Ctrl+S", 0, false, true, "save");
        Btn(g, "help", "", 263, 10, 44, 38, Help, "工具说明和快捷键", 0, false, true, "help");
        Btn(g, "settings", "", 313, 10, 44, 38, ToggleSettings, "长按轮盘设置", 0, showSettings, true, "gear");
        PageButtons(g);
        string name = project == "" ? "未命名分镜" : Path.GetFileNameWithoutExtension(project);
        int nameLeft = tiled ? 554 : 427;
        T(g, name + (modified ? "  •" : ""), nameLeft, 0, w - nameLeft - 248, 58, 16, white, true, 1);
        Box(g, connected ? C(0x1b3438) : raised, w - 228, 13, 95, 32, 16);
        Dot(g, connected ? mint : dim, w - 212, 29, 7);
        T(g, connected ? "Q8W" : "鼠标", w - 200, 0, 62, 58, 13, connected ? mint : muted, true);
        Btn(g, "export", "导出", w - 112, 11, 95, 36, ExportMenu, "导出动态分镜、图片或分镜表", 2, false, true, "export");
        Box(g, chrome, 0, 58, ins, 48);
        Box(g, divider, 0, 105, ins, 1);
        if (showSettings && !picking)
            DrawSettings(g);
        else
        {
            Btn(g, "undo", "", 12, 64, 36, 35, delegate
            {
                Undo(false);
            }, "撤销   Ctrl+Z", 0, false, undo.Count > 0, "undo");
            Btn(g, "redo", "", 50, 64, 36, 35, delegate
            {
                Undo(true);
            }, "重做   Ctrl+Y", 0, false, redo.Count > 0, "redo");
            L(g, divider, 95, 70, 95, 94);
            if (picking)
                SelectionBar(g);
            else
            {
                for (int i = 0; i < palette.Length; i++)
                {
                    int j = i, x = 121 + i * 31;
                    if (palette[i].ToArgb() == color.ToArgb())
                    {
                        using (Pen pen = new Pen(accent, 1.8f))
                            g.DrawEllipse(pen, x - 13, 69, 26, 26);
                    }

                    Dot(g, C(0x545b65), x, 82, 21);
                    Dot(g, palette[i], x, 82, 19);
                    HitBox("color" + i, x - 14, 66, 28, 31, delegate
                    {
                        color = palette[j];
                        if (tool == Tool.Rubber)
                            Use(Tool.Brush);
                        else
                            Use(tool);
                        Invalidate();
                    }, "切换颜色");
                }

                Btn(g, "moreColor", "", 327, 65, 36, 34, PickColor, "自定义颜色", 0, false, true, "palette");
                L(g, divider, 376, 71, 376, 93);
                if (tool == Tool.Tint)
                    TintWidthBar(g);
                else if (tool == Tool.Bucket)
                    PaintOptions(g);
                else
                    StandardWidthBar(g);
                if (!Colouring(tool) || ins >= 1110)
                {
                    Btn(g, "openPad", "", ins - 181, 64, 38, 36, ShowPalette, "打开或收起工具盘", 1, pad.MenuVisible, true, "wheel");
                    Btn(g, "onion", "", ins - 136, 64, 38, 36, ToggleOnion, "上一镜参考   I", 0, onion, true, "onion");
                    Btn(g, "grid", "", ins - 91, 64, 38, 36, ToggleGrid, "构图线   G", 0, grid, true, "grid");
                    Btn(g, "full", "", ins - 46, 64, 38, 36, ShowFocus, "专注绘制   F", 0, false, true, "full");
                }
            }
        }

        DrawMat(g);
        Box(g, top, 0, 106, 66, trackY - 106);
        Box(g, divider, 65, 106, 1, trackY - 106);
        int step = Math.Min(46, (trackY - 166) / 10);
        int[] order =
        {
            0,
            8,
            2,
            7,
            1,
            3,
            4,
            5,
            6
        };
        Btn(g, "moveTool", "", 11, 115, 44, Math.Min(step - 2, 43), delegate
        {
            if (picking)
                ExitSelect();
            else
                SelectTool();
        }, "选笔画、移动、缩放或旋转    M", picking ? 2 : 0, false, true, "pick");
        for (int i = 0; i < 9; i++)
        {
            int j = order[i];
            Tool t = (Tool)j;
            int y = 115 + (i + 1) * step;
            Btn(g, "tool" + i, "", 11, y, 44, Math.Min(step - 2, 43), delegate
            {
                Use((Tool)j);
            }, names[j] + "    " + letters[j], t == tool && !hand && !picking ? 2 : 0, false, true, t.ToString());
        }

        if (picking)
            Btn(g, "exitpick", "", 12, trackY - 48, 42, 35, ExitSelect, "完成选移", 2, false, true, "check");
        else
            Btn(g, "clear", "", 12, trackY - 48, 42, 35, ClearInk, "清空本镜画面，可撤销", 0, false, reel.Current.marks.Count > 0, "trash");
        int sy = trackY - 30;
        Btn(g, "scaleDown", "", 78, sy, 26, 26, delegate
        {
            pad.ZoomAt(.8f, new Point(pad.Width / 2, pad.Height / 2));
        }, "缩小画布   -", 0, false, true, "minus");
        Btn(g, "truezoom", Math.Round(pad.zoom * 100) + "%", 106, sy, 61, 26, delegate
        {
            pad.ZoomAt(0, Point.Empty);
        }, "恢复完整画面   0", 0, pad.zoom > 1.001f);
        Btn(g, "scaleUp", "", 169, sy, 26, 26, delegate
        {
            pad.ZoomAt(1.25f, new Point(pad.Width / 2, pad.Height / 2));
        }, "放大画布   +", 0, false, true, "plus");
        Btn(g, "hand", "", 202, sy, 34, 26, Hand, "持续移动画布   H", 0, hand, true, "grab");
        Btn(g, "oneZoom", "", 240, sy, 34, 26, delegate
        {
            MenuAction(10, Point.Empty);
        }, "上下滑动缩放", 0, pad.Armed == 1, true, "zoom");
        DrawCells(g);
        DrawRail(g);
        if (ins > 1040)
            T(g, tiled ? "左列 1–3   ·   右列 4–6" : (reel.W > reel.H ? "16 ∶ 9" : reel.W < reel.H ? "9 ∶ 16" : "1 ∶ 1") + "     " + reel.W + " × " + reel.H, 286, sy, 180, 27, 12, dim);
        string msg = notice != "" ? notice : picking ? MoveHint() : tool == Tool.Bucket && !hand ? (connectedFill ? "轻点填充  ·  拖动涂色" : "全镜换色  ·  拖动涂色") : tool == Tool.Tint && !hand ? "彩笔  ·  拖动上色" : hand ? "拖动画布，按 H 返回绘制" : modified ? (revision == safeRevision ? "草稿已自动保存" : "正在编辑") : project != "" ? "工程已保存" : longPress ? "长按 " + HoldTime + "打开轮盘" : "";
        T(g, msg, ins > 1040 ? 463 : 280, sy, ins - (ins > 1040 ? 633 : 444), 27, 13, notice != "" ? accent : muted, false, 1);
        T(g, reel.frame >= reel.PictureFrames ? "末镜停留" : "第 " + (reel.frame - reel.Start(reel.selected) + 1) + " / " + reel.Current.frames + " 帧", ins - 166, sy, 145, 27, 13, muted, false, 2);
        Inspector(g);
        Timeline(g);
    }

    void Inspector(Graphics g)
    {
        Shot s = reel.Current;
        int x = ins + 17, d = w - ins - 34;
        Box(g, chrome, ins, 58, w - ins, trackY - 58);
        Box(g, divider, ins, 58, 1, trackY - 58);
        Box(g, soft, x, 70, 46, 32, 10);
        T(g, (reel.selected + 1).ToString("D2"), x, 70, 46, 32, 17, accent, true, 1, true);
        T(g, "镜头", x + 57, 60, d - 144, 53, 17, white, true);
        T(g, "共 " + reel.shots.Count + " 镜", x + d - 92, 60, 92, 53, 13, muted, false, 2);
        InputFrame(g, ti, title);
        InputFrame(g, nt, notes);
        InputFrame(g, au, audio);
        DurationPanel(g, x, d);
        int half = (d - 10) / 2;
        IconAt(g, "frame", x + 10, 234, muted, .75f);
        T(g, "景别", x + 27, 222, half - 24, 24, 13, muted);
        IconAt(g, "cam", x + half + 20, 234, muted, .75f);
        T(g, "运镜", x + half + 37, 222, half - 24, 24, 13, muted);
        Btn(g, "scale", s.size, x, 249, half, 34, ScaleMenu, "选择景别", 1);
        IconAt(g, "down", x + half - 13, 266, muted, .75f);
        Btn(g, "motion", s.move, x + half + 10, 249, half, 34, MotionMenu, "选择运镜", 1);
        IconAt(g, "down", x + d - 13, 266, muted, .75f);
        IconAt(g, "film", x + 10, 303, accent, .73f);
        T(g, "画面与动作", x + 27, 287, d - 27, 32, 14, muted, true);
        IconAt(g, "wave", x + 10, nt.Bottom + 16, mint, .73f);
        T(g, "台词与声音", x + 27, nt.Bottom, d - 27, 32, 14, muted, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        DrawUI(e.Graphics);
    }
}
