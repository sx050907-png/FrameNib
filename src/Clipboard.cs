// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Studio
{
    // An in-window snapshot preserves editable marks, including pressure and fill spans.
    // It deliberately leaves the Windows text/image clipboard alone.
    List<Mark> penClip = new List<Mark>();
    int clipWidth, clipHeight;
    bool ClipFits
    {
        get
        {
            return penClip.Count > 0 && clipWidth == reel.W && clipHeight == reel.H;
        }
    }

    bool CapturePens()
    {
        if (playing || pad.Busy || drag != "")
            return false;
        if (!picking || SelectionCount == 0)
        {
            Say("先框选或圈住要复制的笔画");
            return false;
        }

        var source = reel.Current.marks;
        var snapshot = new List<Mark>(selected.Count);
        foreach (int i in selected.OrderBy(k => k))
            snapshot.Add(MarkGeometry.Shift(source[i], 0, 0));
        penClip = snapshot;
        clipWidth = reel.W;
        clipHeight = reel.H;
        return true;
    }

    void CopyPens()
    {
        if (!CapturePens())
            return;
        Say("已复制 " + penClip.Count + " 笔  ·  选目标镜头后粘贴");
    }

    void CopyToNext()
    {
        if (CapturePens())
            PastePens(true);
    }

    void PasteHere()
    {
        PastePens(false);
    }

    void PastePens(bool next)
    {
        if (playing || pad.Busy || drag != "")
            return;
        if (!ClipFits)
        {
            Say(penClip.Count == 0 ? "请先复制笔画" : "请在相同尺寸的画布上粘贴");
            return;
        }

        int target = reel.selected + (next ? 1 : 0);
        bool create = target == reel.shots.Count;
        if (create && target >= 10000)
        {
            Say("已达到镜头数量上限");
            return;
        }

        if (!create && reel.shots[target].marks.Count + penClip.Count > 1000000)
        {
            Say("目标镜头的笔画太多");
            return;
        }

        var pasted = penClip.ConvertAll(m => MarkGeometry.Shift(m, 0, 0));
        SelectTool();
        // A newly created shot and all its pasted marks undo together.
        History();
        if (create)
            reel.shots.Add(new Shot { frames = 2 * reel.Fps });
        if (next)
        {
            reel.selected = target;
            reel.frame = reel.Start(target);
        }

        Shot dest = reel.Current;
        int first = dest.marks.Count;
        dest.marks.AddRange(pasted);
        dest.version++;
        extend = false;
        filter = 0;
        ValidateSelection();
        for (int i = first; i < dest.marks.Count; i++)
            selected.Add(i);
        pad.ForgetTint();
        pad.RevealPaste(GroupBounds());
        Dirty();
        DropThumb(dest);
        UpdateAll();
        Say((create ? "已新建并贴入" : next ? "已复制到" : "已粘贴到") + "第 " + (target + 1) + " 镜  ·  拖角缩放  /  圆柄旋转");
    }

    void ClipButtons(Graphics g, int x, int y, bool narrow)
    {
        bool ready = !playing && SelectionCount > 0;
        Btn(g, "copyPens", "", x, y, 40, 36, CopyPens, "复制选中的笔画   Ctrl+C", 1, false, ready, "copy");
        Btn(g, "pastePens", "", x + 45, y, 40, 36, PasteHere, penClip.Count == 0 ? "粘贴笔画   Ctrl+V" : ClipFits ? "原位粘贴 " + penClip.Count + " 笔   Ctrl+V" : "画布尺寸不同", 1, ClipFits && !playing, ClipFits && !playing, "paste");
        Btn(g, "nextPens", narrow ? "" : "到下一镜", x + 90, y, narrow ? 40 : 102, 36, CopyToNext, (reel.selected + 1 == reel.shots.Count ? "新建下一镜并复制选中笔画" : "复制选中笔画到下一镜") + "   Ctrl+Shift+D", 1, ready, ready, "sendPens");
    }
}

partial class Pad
{
    internal void RevealPaste(RectangleF bounds)
    {
        if (zoom > 1 && !OnScreen(bounds).IntersectsWith(ClientRectangle))
            ResetView();
    }
}
