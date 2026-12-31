// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

partial class Studio
{
    class KeyMap : Form
    {
        Studio studio;
        public KeyMap(Studio src)
        {
            studio = src;
            Text = "FrameNib " + Brand.Version + "   ·   图标指南";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(832, 598);
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            BackColor = top;
            KeyPreview = true;
            KeyDown += delegate (object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                    Close();
            };
            MouseDown += delegate (object o, MouseEventArgs e)
            {
                if (e.Y > 535 && e.X > 688)
                    Close();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            studio.T(g, "图标指南", 26, 11, 190, 49, 23, white, true);
            studio.T(g, "淡紫色表示当前工具，薄荷绿表示悬停。再点一下确认。", 229, 11, 573, 49, 14, muted, false, 2);
            string[] group =
            {
                "画布与笔",
                "镜头与播放",
                "声音与工程"
            };
            string[] icon =
            {
                "wheel",
                "Brush",
                "Tint",
                "Rubber",
                "Bucket",
                "zoom",
                "grab",
                "fit",
                "full",
                "addframe",
                "copy",
                "cut",
                "trash",
                "onion",
                "grid",
                "play",
                "prev",
                "next",
                "wave",
                "speaker",
                "fit",
                "loop",
                "folder",
                "save",
                "export",
                "undo",
                "redo"
            };
            string[] caption =
            {
                "圆形工具盘",
                "画笔",
                "彩笔涂色",
                "橡皮",
                "油漆桶",
                "上下滑动缩放",
                "拖动一次",
                "恢复全图",
                "专注模式",
                "新镜头",
                "复制镜头",
                "按播放头拆分",
                "移除镜头或选中笔画",
                "透看前一镜",
                "构图辅助线",
                "播放 / 暂停",
                "上一镜",
                "下一镜",
                "音轨设置",
                "有声 / 静音",
                "全览时间轴",
                "循环预览",
                "文件菜单",
                "保存工程",
                "导出",
                "撤销",
                "重做"
            };
            string[] key =
            {
                "",
                "B",
                "C",
                "E",
                "K",
                "",
                "",
                "0",
                "F",
                "N",
                "Ctrl+D",
                "S",
                "Del",
                "I",
                "G",
                "空格",
                "PgUp",
                "PgDn",
                "Ctrl+I",
                "",
                "",
                "",
                "",
                "Ctrl+S",
                "",
                "Ctrl+Z",
                "Ctrl+Y"
            };
            for (int j = 0; j < 3; j++)
            {
                int x = 20 + j * 268;
                Box(g, chrome, x, 66, 255, 411, 13);
                studio.T(g, group[j], x + 16, 71, 210, 39, 15, accent, true);
                for (int i = 0; i < 9; i++)
                {
                    int k = j * 9 + i, y = 112 + i * 39;
                    IconAt(g, icon[k], x + 27, y + 18, i < 2 && j == 2 ? mint : white, .92f);
                    studio.T(g, caption[k], x + 54, y, 145, 36, 14, white);
                    studio.T(g, key[k], x + 163, y, 74, 36, 13, muted, false, 2);
                }
            }

            studio.T(g, "拖蓝框移动，拖四角等比缩放，拖圆形箭头旋转。V 切换六格，F 专注绘制。[ 和 ] 调笔宽。", 26, 486, 769, 33, 15, mint);
            studio.T(g, "拖波形定位，拖文件名条调整声音的起点，拖镜头右边缘调整时长。", 26, 517, 770, 30, 14, muted);
            studio.T(g, "M 选笔画，Ctrl+C 复制，Ctrl+V 粘贴，Del 删除。点「到下一镜」直接复制。", 26, 551, 640, 30, 14, muted);
            Box(g, accent, 697, 546, 110, 36, 9);
            studio.T(g, "知道了", 697, 546, 110, 36, 15, field, true, 1);
        }
    }

    void Help()
    {
        Stop(true);
        using (KeyMap k = new KeyMap(this))
            k.ShowDialog(this);
    }
}
