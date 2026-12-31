// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Globalization;
using System.IO;

partial class Studio
{
    const int DefaultHold = 900, MinHold = 400, MaxHold = 2000, HoldStep = 50;
    public bool longPress = true;
    public int holdMs = DefaultHold;
    const int DefaultDelay = 300;
    int preferredDelay = DefaultDelay;
    int MaxDelay
    {
        get
        {
            return Math.Min(750, holdMs - 100);
        }
    }

    public int RingDelay
    {
        get
        {
            return Math.Min(preferredDelay, MaxDelay);
        }
    }

    void DelayStep(int delta)
    {
        preferredDelay = Math.Max(50, Math.Min(MaxDelay, RingDelay + delta));
        StorePrefs();
        Invalidate();
    }

    bool showSettings;
    const int holdLeft = 232;
    int holdRight
    {
        get
        {
            return Math.Min(holdLeft + 405, ins - 505);
        }
    }

    string PrefPath
    {
        get
        {
            return Path.Combine(home, testing ? "test-prefs" : "草稿", "FrameNib-长按设置.ini");
        }
    }

    string HoldTime
    {
        get
        {
            return (holdMs / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " 秒";
        }
    }

    void LoadPrefs()
    {
        try
        {
            string file = PrefPath;
            if (!testing && !File.Exists(file))
                file = Path.Combine(home, "草稿", "格间-长按设置.ini");
            if (!File.Exists(file))
                return;
            string[] f = File.ReadAllText(file).Trim().Split(',');
            int v;
            if ((f.Length == 2 || f.Length == 3) && int.TryParse(f[0], out v) && v >= MinHold && v <= MaxHold && v % HoldStep == 0 && (f[1] == "1" || f[1] == "0"))
            {
                holdMs = v;
                longPress = f[1] == "1";
                int d;
                preferredDelay = f.Length == 3 && int.TryParse(f[2], out d) && d >= 50 && d <= 750 && d % 50 == 0 ? d : DefaultDelay;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    void StorePrefs()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefPath));
            File.WriteAllText(PrefPath, holdMs.ToString(CultureInfo.InvariantCulture) + "," + (longPress ? "1" : "0") + "," + preferredDelay.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception)
        {
            Say("本次设置已生效，未能保存到本机");
        }
    }

    void ToggleSettings()
    {
        if (pad.Busy)
            return;
        EndEdit();
        Stop(true);
        pad.ClosePalette();
        if (focusView)
            ShowFocus();
        if (picking)
            ExitSelect();
        showSettings = !showSettings;
        Invalidate();
    }

    void HoldSettings(ContextMenuStrip menu)
    {
        Item(menu, "长按轮盘设置     " + (longPress ? HoldTime : "已关闭"), delegate
        {
            if (!showSettings)
                ToggleSettings();
        });
    }

    void SetDuration(int value, bool save)
    {
        value = Math.Max(MinHold, Math.Min(MaxHold, value));
        bool diff = holdMs != value || !longPress;
        holdMs = value;
        longPress = true;
        if (save)
            StorePrefs();
        if (diff)
            Invalidate();
    }

    void SetByX(int x)
    {
        double d = (x - holdLeft) / (double)(holdRight - holdLeft);
        SetDuration(MinHold + HoldStep * (int)Math.Round(Math.Max(0, Math.Min(1, d)) * ((MaxHold - MinHold) / HoldStep)), false);
    }

    void DrawSettings(Graphics g)
    {
        IconAt(g, "wheel", 32, 82, accent, .99f);
        T(g, "长按轮盘", 52, 60, 80, 44, 15, white, true);
        Box(g, longPress ? mint : C(0x49505c), 132, 71, 40, 22, 12);
        Dot(g, longPress ? back : white, longPress ? 161 : 143, 82, 16);
        HitBox("enableHold", 12, 62, 163, 40, delegate
        {
            longPress = !longPress;
            StorePrefs();
            Invalidate();
        }, "开关长按轮盘");
        Btn(g, "delayLess", "", 182, 64, 36, 36, delegate
        {
            SetDuration(holdMs - HoldStep, true);
        }, "缩短 0.05 秒", 1, false, holdMs > MinHold, "minus");
        int r = holdRight;
        float sx = holdLeft + (r - holdLeft) * (holdMs - MinHold) / (float)(MaxHold - MinHold);
        Box(g, C(0x485260), holdLeft, 79, r - holdLeft, 6, 3);
        Box(g, longPress ? accent : dim, holdLeft, 79, sx - holdLeft, 6, 3);
        for (int i = 0; i <= 8; i++)
        {
            float tickX = holdLeft + (r - holdLeft) * i / 8f;
            Dot(g, tickX < sx ? C(0x7d6bb6) : C(0x818b9a), tickX, 82, 2.4f);
        }

        Dot(g, back, sx, 82, 21);
        Dot(g, longPress ? accent : muted, sx, 82, 17);
        Dot(g, back, sx, 82, 5);
        HitBox("holdSlider", holdLeft - 11, 60, r - holdLeft + 22, 44, delegate
        {
        }, "长按 0.40 到 2.00 秒，拖动即时生效");
        Btn(g, "delayMore", "", r + 15, 64, 36, 36, delegate
        {
            SetDuration(holdMs + HoldStep, true);
        }, "延长 0.05 秒", 1, false, holdMs < MaxHold, "plus");
        T(g, longPress ? HoldTime : "已关闭", r + 57, 60, 91, 44, 16, longPress ? accent : muted, true, 1);
        int x = ins - 350;
        L(g, divider, x - 9, 69, x - 9, 95);
        T(g, "圆环延迟", x, 60, 68, 44, 14, muted, true, 1);
        Btn(g, "ringEarlier", "", x + 72, 65, 32, 34, delegate
        {
            DelayStep(-50);
        }, "让圆环提早 0.05 秒出现", 1, false, RingDelay > 50, "minus");
        T(g, (RingDelay / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " 秒", x + 104, 60, 76, 44, 15, mint, true, 1);
        Btn(g, "ringLater", "", x + 180, 65, 32, 34, delegate
        {
            DelayStep(50);
        }, "让圆环推迟 0.05 秒出现", 1, false, RingDelay < MaxDelay, "plus");
        Btn(g, "defaults", "重置", ins - 121, 65, 59, 34, delegate
        {
            preferredDelay = DefaultDelay;
            SetDuration(DefaultHold, true);
            Invalidate();
        }, "恢复默认时间", 1);
        Btn(g, "done", "", ins - 54, 64, 42, 36, ToggleSettings, "完成设置", 2, false, true, "check");
    }
}
