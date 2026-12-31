// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

partial class Studio
{
    [STAThread]
    static void Main(string[] args)
    {
        Input.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool test = false;
#if TESTS
        test = args.Length > 0 && args[0] == "--test";
#endif
        try
        {
            using (Studio s = new Studio(test))
            {
#if TESTS
                if (test)
                {
                    s.Test();
                    return;
                }

#endif
                if (args.Length >= 2 && args[0] == "--draft-copy" && File.Exists(args[1]))
                {
                    s.LoadReel(Reel.Read(args[1]), "", true);
                    s.Say("已打开草稿副本，请另存工程");
                }
                else if (args.Length > 0 && File.Exists(args[0]) && Path.GetExtension(args[0]).ToLowerInvariant() == ".gstory")
                    s.LoadReel(Reel.Read(args[0]), args[0], false);
                if (Array.IndexOf(args, "--settings") >= 0)
                    s.showSettings = true;
                Application.Run(s);
            }
        }
        catch (Exception ex)
        {
            if (test)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fail.log"), ex.ToString());
                Environment.ExitCode = 2;
            }
            else
                MessageBox.Show(ex.Message, "FrameNib");
        }
    }
}
