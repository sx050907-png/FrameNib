// SPDX-License-Identifier: GPL-3.0-only
partial class Studio
{
    void TestSettings()
    {
        Check(holdMs == DefaultHold && longPress, "Default 900ms");
        ToggleSettings();
        ShotPic("prefs.png");
        int cy = 82;
        Gesture(ins - 155, cy, ins - 155, cy);
        Check(RingDelay == 350 && holdMs == 900, "Independent ring delay");
        preferredDelay = 50;
        LoadPrefs();
        Check(RingDelay == 350, "Reload ring delay");
        Gesture(ins - 262, cy, ins - 262, cy);
        Check(RingDelay == 300, "Reduce ring delay");
        Gesture(holdLeft, cy, holdRight, cy);
        Check(holdMs == MaxHold, "Delay upper bound");
        Gesture(holdRight, cy, holdLeft, cy);
        Check(holdMs == MinHold, "Delay lower bound");
        Gesture(holdRight + 33, cy, holdRight + 33, cy);
        Check(holdMs == 450, "50ms step");
        Gesture(150, cy, 150, cy);
        Check(!longPress, "Long press switch");
        holdMs = 1200;
        longPress = true;
        LoadPrefs();
        Check(holdMs == 450 && !longPress, "Persists delay and switch");
        Gesture(ins - 90, cy, ins - 90, cy);
        Check(longPress && holdMs == DefaultHold, "Reset to default");
        Gesture(ins - 32, cy, ins - 32, cy);
        Check(!showSettings, "Close settings");
    }
}
