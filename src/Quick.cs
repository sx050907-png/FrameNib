// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;

partial class Studio
{
    public void ShowPalette()
    {
        if (pad.MenuVisible)
            pad.ClosePalette();
        else
            pad.OpenPalette(new Point(pad.Width / 2, pad.Height / 2), false);
        Invalidate();
    }

    public void MenuAction(int key, Point anchor)
    {
        switch (key)
        {
            case 0:
                Use(Tool.Brush);
                break;
            case 1:
                Use(Tool.Wide);
                break;
            case 2:
                Use(Tool.Rubber);
                break;
            case 3:
                Use(Tool.Arrow);
                break;
            case 4:
                Nudge(-1);
                break;
            case 5:
                Nudge(1);
                break;
            case 6:
                Undo(false);
                break;
            case 7:
                Undo(true);
                break;
            case 8:
                pad.ZoomAt(.77f, anchor);
                break;
            case 9:
                pad.ZoomAt(1.30f, anchor);
                break;
            case 10:
                pad.Arm(1);
                break;
            case 11:
                pad.Arm(2);
                break;
            case 12:
                pad.ZoomAt(0, Point.Empty);
                break;
            case 13:
                Jump(reel.selected - 1);
                break;
            case 14:
                Play();
                break;
            case 15:
                Jump(reel.selected + 1);
                break;
            case 29:
                SelectTool();
                break;
            case 28:
                Use(Tool.Tint);
                break;
            case 27:
                Use(Tool.Bucket);
                break;
            case 16:
                Add(false);
                break;
            case 17:
                Add(true);
                break;
            case 18:
                Split();
                break;
            case 19:
                ToggleOnion();
                break;
            default:
                if (key >= 20 && key < 20 + palette.Length)
                {
                    color = palette[key - 20];
                    Use(tool == Tool.Rubber ? Tool.Brush : tool);
                }

                break;
        }

        Invalidate();
    }

    public float Magnification
    {
        get
        {
            return scaleUI;
        }
    }

    static readonly int[] wheelIds =
    {
        0,
        28,
        2,
        3,
        10,
        12,
        6,
        7
    };
    static readonly string[] glyphs =
    {
        "Brush",
        "Tint",
        "Rubber",
        "Arrow",
        "zoom",
        "fit",
        "undo",
        "redo"
    };
    public void DrawMenu(Graphics g, Rectangle area, int hotKey)
    {
        var state = g.Save();
        g.TranslateTransform(area.X, area.Y);
        g.ScaleTransform(area.Width / 320f, area.Height / 360f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Dot(g, Color.FromArgb(55, 0, 0, 0), 160, 149, 278);
        Dot(g, C(0x10141b), 160, 143, 272);
        Dot(g, C(0x574e79), 160, 143, 268);
        Dot(g, top, 160, 143, 265);
        for (int i = 0; i < 8; i++)
        {
            double angle = (-90 + i * 45) * Math.PI / 180;
            int x = 160 + (int)Math.Round(94 * Math.Cos(angle)), y = 143 + (int)Math.Round(94 * Math.Sin(angle));
            bool active = !picking && i < 4 && (i == 1 ? tool == Tool.Tint : (int)tool == i) && !hand;
            bool disabled = i == 6 && undo.Count == 0 || i == 7 && redo.Count == 0;
            using (GraphicsPath arc = new GraphicsPath())
            {
                arc.AddArc(32, 15, 256, 256, -111.4f + 45 * i, 42.8f);
                arc.AddArc(104, 87, 112, 112, -68.6f + 45 * i, -42.8f);
                arc.CloseFigure();
                using (Brush b = BrushOf(hotKey == wheelIds[i] ? mint : active ? accent : raised))
                    g.FillPath(b, arc);
            }

            IconAt(g, glyphs[i], x, y, hotKey == wheelIds[i] || active ? back : disabled ? C(0x566272) : i == 4 ? mint : white, 1.36f);
        }

        Dot(g, hotKey == 11 ? mint : C(0x204042), 160, 143, 98);
        IconAt(g, "grab", 160, 143, hotKey == 11 ? back : mint, 1.55f);
        if (adjustable)
        {
            Dot(g, chrome, 38, 35, 54);
            T(g, SizeOf(tool).ToString("0"), 12, 13, 52, 28, 17, accent, true, 1, true);
            T(g, "px", 14, 35, 48, 20, 12, muted, false, 1, true);
            Dot(g, hotKey == 4 ? mint : chrome, 33, 251, 52);
            IconAt(g, "minus", 33, 251, hotKey == 4 ? back : white, 1.2f);
            Dot(g, hotKey == 5 ? mint : chrome, 287, 251, 52);
            IconAt(g, "plus", 287, 251, hotKey == 5 ? back : white, 1.2f);
        }

        Dot(g, hotKey == 29 ? mint : picking ? accent : chrome, 281, 35, 54);
        IconAt(g, "pick", 281, 35, hotKey == 29 || picking ? back : white, 1.28f);
        Box(g, top, 10, 291, 300, 54, 24);
        Edge(g, divider, 10, 291, 300, 54, 24);
        Box(g, hotKey == 27 ? mint : tool == Tool.Bucket ? accent : raised, 16, 297, 41, 42, 16);
        IconAt(g, "Bucket", 36, 318, hotKey == 27 || tool == Tool.Bucket ? back : white, 1.14f);
        for (int i = 0; i < palette.Length; i++)
        {
            float x = 77 + i * 36;
            if (hotKey == 20 + i)
                Dot(g, mint, x, 318, 36);
            Dot(g, palette[i].ToArgb() == color.ToArgb() ? accent : hotKey == 20 + i ? mint : C(0x687280), x, 318, 30);
            Dot(g, back, x, 318, 27);
            Dot(g, palette[i], x, 318, 23);
        }

        g.Restore(state);
    }

    public void DrawRail(Graphics g)
    {
        int gap = ins - paperRect.Right;
        if (gap < 69 || paperRect.Height < 314)
            return;
        int x = paperRect.Right + Math.Min(35, (gap - 54) / 2), y = paperRect.Top + (paperRect.Height - 310) / 2;
        Box(g, top, x, y, 54, 310, 20);
        Edge(g, divider, x, y, 54, 310, 20);
        Btn(g, "quickwheel", "", x + 6, y + 7, 42, 44, ShowPalette, "打开工具盘", 0, pad.MenuVisible, true, "wheel");
        L(g, divider, x + 12, y + 57, x + 42, y + 57);
        Btn(g, "quickpen", "", x + 6, y + 64, 42, 42, delegate
        {
            Use(Tool.Brush);
        }, "画笔", tool == Tool.Brush && !hand && !picking ? 2 : 0, false, true, "Brush");
        Btn(g, "quicktint", "", x + 6, y + 110, 42, 42, delegate
        {
            Use(Tool.Tint);
        }, "彩笔上色   C", tool == Tool.Tint && !hand && !picking ? 2 : 0, false, true, "Tint");
        L(g, divider, x + 12, y + 160, x + 42, y + 160);
        Btn(g, "quickzoom", "", x + 6, y + 166, 42, 43, delegate
        {
            MenuAction(10, Point.Empty);
        }, "下一笔上下滑动缩放", 0, pad.Armed == 1, true, "zoom");
        Btn(g, "quickmove", "", x + 6, y + 213, 42, 43, delegate
        {
            MenuAction(11, Point.Empty);
        }, "下一笔拖动画布", 0, pad.Armed == 2, true, "grab");
        Btn(g, "quickhome", "", x + 6, y + 259, 42, 42, delegate
        {
            MenuAction(12, Point.Empty);
        }, "复位画布", 0, false, true, "fit");
    }

    public void FocusStrip(Graphics g)
    {
        int left = w / 2 - 251;
        int[] actions =
        {
            29,
            0,
            28,
            2,
            27,
            3,
            6,
            7,
            10,
            11,
            12
        };
        string[] icons =
        {
            "pick",
            "Brush",
            "Tint",
            "Rubber",
            "Bucket",
            "Arrow",
            "undo",
            "redo",
            "zoom",
            "grab",
            "fit"
        };
        string[] hints =
        {
            "选移笔画",
            "画笔",
            "彩笔",
            "橡皮",
            "油漆桶",
            "箭头",
            "撤销",
            "重做",
            "滑动缩放",
            "单次移动",
            "复位"
        };
        for (int i = 0; i < 11; i++)
        {
            int key = actions[i];
            Btn(g, "focusTool" + i, "", left + 42 * i, 4, 39, 37, delegate
            {
                MenuAction(key, Point.Empty);
            }, hints[i], (key == 28 && tool == Tool.Tint || key == 27 && tool == Tool.Bucket || key <= 3 && key == (int)tool) ? 2 : 0, pad.Armed != 0 && key == pad.Armed + 9, true, icons[i]);
        }
    }

    public void DragHint(Graphics g, int a)
    {
        int x = pad.Width / 2 - 125;
        Box(g, Color.FromArgb(235, 30, 35, 43), x, 12, 250, 36, 9);
        T(g, a == 1 ? "上下拖动缩放，抬笔恢复绘画" : "拖动画布，抬笔恢复绘画", x, 12, 250, 36, 14, white, false, 1);
    }

    bool uiActive;
    uint uiId;
    string uiTrigger = "";
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x2cb)
        {
            m.Result = new IntPtr(0x10119);
            return;
        }

        if (m.Msg >= 0x245 && m.Msg <= 0x24a && pad != null && title != null)
        {
            uint id = (uint)(m.WParam.ToInt64() & 65535);
            Input.PenInfo info;
            if (Input.GetPointerPenInfo(id, out info))
            {
                Point p = PointToClient(info.pt.pixel);
                int x = ux(p.X), y = ux(p.Y);
                if (m.Msg == Input.WM_POINTERDOWN)
                {
                    Hit hit = FindHit(x, y);
                    uiActive = true;
                    uiId = id;
                    uiTrigger = hit != null && hit.name != "size" && hit.name != "paintDrag" && hit.name != "opacityDrag" && hit.name != "holdSlider" && hit.name != "emptyAudio" ? hit.name : "";
                    if (hit != null && hit.name == "emptyAudio")
                        uiTrigger = hit.name;
                    if (uiTrigger == "")
                        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0));
                }
                else if (uiActive && id == uiId && m.Msg == Input.WM_POINTERUPDATE && uiTrigger == "")
                {
                    OnMouseMove(new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0));
                }
                else if (uiActive && id == uiId && m.Msg == Input.WM_POINTERUP)
                {
                    uiActive = false;
                    if (uiTrigger != "")
                    {
                        Hit hit = FindHit(x, y);
                        if (hit != null && hit.name == uiTrigger && hit.enabled)
                        {
                            EndEdit();
                            Focus();
                            if (hit.name != "openPad" && hit.name != "quickwheel")
                                pad.ClosePalette();
                            Action fire = hit.fire;
                            if (fire != null)
                                BeginInvoke((MethodInvoker)delegate
                                {
                                    fire();
                                });
                        }
                    }
                    else
                        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0));
                    uiTrigger = "";
                }

                m.Result = IntPtr.Zero;
                return;
            }
        }

        if (m.Msg == 0x24c && uiActive)
        {
            uiActive = false;
            uiTrigger = "";
            if (drag == "holdSlider")
                StorePrefs();
            if (drag == "size")
            {
                SaveWidths();
                pad.Invalidate();
            }

            if (drag == "edge") FinishTrim(false);
            Capture = false;
            drag = "";
            dropAt = -1;
        }

        base.WndProc(ref m);
    }
}

partial class Pad
{
    Timer holdTimer = new Timer
    {
        Interval = 16
    };
    bool popup, openedHeld, selecting;
    Point anchor, downAt, gestureFrom;
    Rectangle menuBox;
    int hot = -1, armed;
    bool activeGesture;
    float initZoom, initX, initY;
    public bool MenuVisible
    {
        get
        {
            return popup;
        }
    }

    public bool GestureArmed
    {
        get
        {
            return armed != 0;
        }
    }

    public bool ClosePalette()
    {
        StopHold();
        bool was = popup || armed != 0 || activeGesture;
        ForgetPress();
        popup = selecting = openedHeld = activeGesture = false;
        armed = 0;
        hot = -1;
        if (was)
        {
            Invalidate();
            app.Invalidate();
        }

        return was;
    }

    public void OpenPalette(Point position, bool holding)
    {
        app.Stop(false);
        app.EndEdit();
        if (Busy)
            Commit();
        ClosePalette();
        popup = true;
        openedHeld = holding;
        anchor = position;
        float k = Math.Min(app.Magnification, Math.Min((Width - 4) / 320f, (Height - 4) / 360f));
        k = Math.Max(.01f, k);
        int ww = (int)(320 * k), hh = (int)(360 * k);
        int x = Math.Max(0, Math.Min(Width - ww, position.X - ww / 2)), y = Math.Max(0, Math.Min(Height - hh, position.Y - (int)Math.Round(143 * k)));
        menuBox = new Rectangle(x, y, ww, hh);
        Invalidate();
    }

    internal static int LocateDisk(int x, int y)
    {
        if ((x - 281) * (x - 281) + (y - 35) * (y - 35) < 27 * 27)
            return 29;
        if (y >= 295 && y <= 341 && x >= 17 && x <= 303)
        {
            if (x <= 57)
                return 27;
            int i = (int)Math.Round((x - 77) / 36.0);
            if (i >= 0 && i < 7 && Math.Abs(x - (77 + i * 36)) < 18)
                return 20 + i;
            return -1;
        }

        int dx = x - 160, dy = y - 143;
        int rr = dx * dx + dy * dy;
        if (rr < 50 * 50)
            return 11;
        if (rr < 55 * 55 || rr > 131 * 131)
            return -1;
        double ang = (Math.Atan2(dy, dx) * 180 / Math.PI + 450) % 360;
        int sector = (int)Math.Floor((ang + 22.5) / 45);
        if (Math.Abs(ang - sector * 45) > 21.6)
            return -1;
        int[] keys =
        {
            0,
            1,
            2,
            3,
            10,
            12,
            6,
            7
        };
        return keys[sector % 8];
    }

    int Locate(Point q)
    {
        if (!menuBox.Contains(q))
            return -1;
        int xx = (q.X - menuBox.Left) * 320 / menuBox.Width, yy = (q.Y - menuBox.Top) * 360 / menuBox.Height;
        if (!app.picking && app.tool != Tool.Bucket && !app.hand)
        {
            if ((xx - 33) * (xx - 33) + (yy - 251) * (yy - 251) < 26 * 26)
                return 4;
            if ((xx - 287) * (xx - 287) + (yy - 251) * (yy - 251) < 26 * 26)
                return 5;
        }

        return LocateDisk(xx, yy);
    }

    public int Armed
    {
        get
        {
            return armed;
        }
    }

    public void Arm(int id)
    {
        if (app.hand)
        {
            app.hand = false;
            Cursor = Cursors.Cross;
        }

        armed = id;
        activeGesture = false;
        Invalidate();
    }

    public bool MenuEvent(Point q, int msg)
    {
        if (!popup && armed == 0)
            return false;
        if (armed != 0)
        {
            if (msg == Input.WM_POINTERDOWN)
            {
                activeGesture = true;
                gestureFrom = q;
                initZoom = zoom;
                initX = ox;
                initY = oy;
            }
            else if (msg == Input.WM_POINTERUPDATE && activeGesture)
            {
                if (armed == 1)
                {
                    zoom = Math.Min(5, Math.Max(1, initZoom * (float)Math.Exp((gestureFrom.Y - q.Y) / 137.0)));
                    ox = gestureFrom.X - (gestureFrom.X - initX) * zoom / initZoom;
                    oy = gestureFrom.Y - (gestureFrom.Y - initY) * zoom / initZoom;
                }
                else
                {
                    ox = initX + q.X - gestureFrom.X;
                    oy = initY + q.Y - gestureFrom.Y;
                }

                Limit();
                Rebuild();
            }
            else if (msg == Input.WM_POINTERUP && activeGesture)
            {
                ClosePalette();
                app.Invalidate();
            }

            return true;
        }

        return WheelInput(q, msg);
    }
}
