// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Studio
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int bytes);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0)
            DwmSetWindowAttribute(Handle, 19, ref dark, 4);
        int color = ColorTranslator.ToWin32(top);
        DwmSetWindowAttribute(Handle, 35, ref color, 4);
    }

    static void InputFrame(Graphics g, Rectangle r, TextBox input)
    {
        Box(g, field, r.X, r.Y, r.Width, r.Height, 9);
        Edge(g, input.Focused ? accent : divider, r.X, r.Y, r.Width, r.Height, 9, input.Focused ? 1.5f : 1);
    }

    void DrawMat(Graphics g)
    {
        var state = g.Save();
        int area = trackY - 137;
        if (area <= 1 || ins < 68)
        {
            g.Restore(state);
            return;
        }

        g.SetClip(new Rectangle(66, 106, ins - 66, area), CombineMode.Intersect);
        using (var surface = new LinearGradientBrush(new Point(66, 106), new Point(ins, trackY), C(0x161826), C(0x10121c)))
            g.FillRectangle(surface, 66, 106, ins - 66, area);
        // One tiled brush instead of per-point painting on every pen event.
        using (var tile = new Bitmap(19, 19))
        {
            using (var dots = Graphics.FromImage(tile))
            using (var paint = new SolidBrush(Color.FromArgb(54, 128, 132, 169)))
            {
                dots.SmoothingMode = SmoothingMode.AntiAlias;
                dots.FillEllipse(paint, 8, 8, 1.6f, 1.6f);
            }

            using (var pattern = new TextureBrush(tile))
                g.FillRectangle(pattern, 66, 106, ins - 66, area);
        }

        if (!tiled)
        {
            for (int i = 11; i > 0; i -= 2)
                Box(g, Color.FromArgb(24, 3, 4, 12), paperRect.Left - i, paperRect.Top - i + 3, paperRect.Width + 2 * i, paperRect.Height + 2 * i, i);
            Edge(g, C(0x41455b), paperRect.Left - 1, paperRect.Top - 1, paperRect.Width + 2, paperRect.Height + 2, 2);
        }

        g.Restore(state);
    }

    sealed class FrameMenu : ToolStripProfessionalRenderer
    {
        public FrameMenu()
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(chrome);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Edge(e.Graphics, divider, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1, 1);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            L(e.Graphics, divider, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected)
                Box(e.Graphics, soft, 1, 1, e.Item.Width - 2, e.Item.Height - 2, 6);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? dim : e.Item.Selected ? accent : white;
            base.OnRenderItemText(e);
        }
    }
}
