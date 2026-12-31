// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Windows.Forms;

partial class Studio
{
    void SetMode(int index)
    {
        moveMode = index;
        extend = false;
        Deselect();
    }

    void Filter(int index)
    {
        filter = index;
        Deselect();
    }

    void SelectionBar(Graphics g)
    {
        bool compact = ins < 1040, cycle = ins < 922;
        int step = compact ? 46 : 84, x = 107;
        Btn(g, "direct", compact ? "" : "点选", x, 64, step - 4, 36, delegate
        {
            SetMode(0);
        }, "直接拖动一笔，空白处拖动框选", 0, moveMode == 0, true, "pick");
        Btn(g, "boxselect", compact ? "" : "框选", x + step, 64, step - 4, 36, delegate
        {
            SetMode(1);
        }, "拖出矩形，框住完整笔画", 0, moveMode == 1, true, "marquee");
        Btn(g, "lasso", compact ? "" : "套索", x + 2 * step, 64, step - 4, 36, delegate
        {
            SetMode(2);
        }, "沿轮廓圈住完整笔画", 0, moveMode == 2, true, "lasso");
        x += 3 * step + 12;
        L(g, divider, x - 8, 69, x - 8, 96);
        Btn(g, "multi", "多选", x, 64, 61, 36, delegate
        {
            extend = !extend;
            Invalidate();
        }, "点按增减选中项，拖动已选笔画", 1, extend);
        Btn(g, "deselect", "", x + 65, 64, 40, 36, Deselect, "取消选择   Esc", 0, false, SelectionCount > 0, "unpick");
        x += 121;
        L(g, divider, x - 8, 69, x - 8, 96);
        string[] scopes =
        {
            "全部",
            "线稿",
            "底色"
        };
        if (cycle)
        {
            Btn(g, "scopeCycle", scopes[filter], x, 64, 63, 36, delegate
            {
                Filter((filter + 1) % 3);
            }, "切换全部、线稿或底色", 1);
            x += 68;
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                int f = i;
                Btn(g, "scope" + i, scopes[i], x + 58 * i, 64, 55, 36, delegate
                {
                    Filter(f);
                }, "可选择的笔画类别", 0, filter == i);
            }

            x += 174;
        }

        Btn(g, "selectAll", "", x, 64, 40, 36, SelectAllMarks, "全选符合条件的笔画   Ctrl+A", 0, false, true, "allmarks");
        x += 58;
        L(g, divider, x - 9, 69, x - 9, 96);
        ClipButtons(g, x, 64, false);
        TrashSelection(g, x + 208, 64, 40, "deleteSelected");
        x += 262;
        if (ins - x >= 200)
            T(g, SelectionCount + " 笔", x, 62, 86, 40, 14, mint, true);
        if (ins - x >= 103)
            Btn(g, "openPad", "", ins - 98, 64, 40, 36, ShowPalette, "工具盘", 0, pad.MenuVisible, true, "wheel");
        Btn(g, "full", "", ins - 51, 64, 43, 36, ShowFocus, "专注绘制   F", 0, false, true, "full");
    }

    void MoveFocusBar(Graphics g)
    {
        bool compact = w < 1140;
        int left = (w + 100 - (compact ? 611 : 673)) / 2;
        Btn(g, "fPick", "", left, 4, 40, 37, delegate
        {
            SetMode(0);
        }, "点选", 0, moveMode == 0, true, "pick");
        Btn(g, "fBox", "", left + 43, 4, 40, 37, delegate
        {
            SetMode(1);
        }, "框选", 0, moveMode == 1, true, "marquee");
        Btn(g, "fLasso", "", left + 86, 4, 40, 37, delegate
        {
            SetMode(2);
        }, "套索", 0, moveMode == 2, true, "lasso");
        Btn(g, "fMulti", "多选", left + 129, 4, 57, 37, delegate
        {
            extend = !extend;
            Invalidate();
        }, "添加或移除", 0, extend);
        Btn(g, "fScope", new[] { "全部", "线稿", "底色" }[filter], left + 190, 4, 58, 37, delegate
        {
            Filter((filter + 1) % 3);
        }, "切换筛选", 1);
        Btn(g, "fUndo", "", left + 254, 4, 40, 37, delegate
        {
            Undo(false);
        }, "撤销", 0, false, undo.Count > 0, "undo");
        Btn(g, "fRedo", "", left + 297, 4, 40, 37, delegate
        {
            Undo(true);
        }, "重做", 0, false, redo.Count > 0, "redo");
        Btn(g, "fClear", "", left + 340, 4, 40, 37, Deselect, "取消选择", 0, false, true, "unpick");
        ClipButtons(g, left + 386, 4, compact);
        int trash = left + (compact ? 526 : 588);
        TrashSelection(g, trash, 4, 40, "focusDelete");
        Btn(g, "fExit", "", trash + 45, 4, 40, 37, ExitSelect, "回到绘制", 2, false, true, "check");
    }

    string MoveHint()
    {
        if (extend)
            return "点按增减  ·  拖动选中笔画";
        if (SelectionCount > 0)
            return "选中 " + SelectionCount + " 笔  ·  拖角缩放  /  圆柄旋转  /  拖框移动";
        if (ClipFits)
            return "已复制 " + penClip.Count + " 笔  ·  Ctrl+V 原位粘贴";
        return moveMode == 0 ? "拖动单笔  ·  空白处拖动框选" : moveMode == 1 ? "完整框住后拖动选区" : "圈住完整笔画后拖动选区";
    }

    void ExitSelect()
    {
        if (!picking)
            return;
        pad.CancelPick();
        picking = false;
        extend = false;
        Deselect();
        pad.Cursor = Cursors.Cross;
    }

    bool MoveKeys(Keys k)
    {
        if (!picking)
            return false;
        if (k == Keys.Delete || k == Keys.Back)
        {
            DeletePens();
            return true;
        }

        if (playing)
            return false;
        if (k == (Keys.Control | Keys.A))
        {
            SelectAllMarks();
            extend = false;
            return true;
        }

        if (SelectionCount == 0 || (k & ~(Keys.KeyCode | Keys.Shift)) != 0)
            return false;
        int n = (k & Keys.Shift) == Keys.Shift ? 10 : 1;
        switch (k & Keys.KeyCode)
        {
            case Keys.Left:
                MoveBy(-n, 0);
                break;
            case Keys.Right:
                MoveBy(n, 0);
                break;
            case Keys.Up:
                MoveBy(0, -n);
                break;
            case Keys.Down:
                MoveBy(0, n);
                break;
            default:
                return false;
        }

        return true;
    }
}
