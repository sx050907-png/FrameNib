// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Text;

sealed class SoundClip
{
    public const int Rate = 48000, Stride = 4, Block = 48, Capacity = 48000 * 4 * 60 * 30;
    public readonly string Name;
    public readonly Guid Id;
    public readonly byte[] pcm;
    public readonly ushort[] peaks;
    public readonly int max;
    public int Count
    {
        get
        {
            return pcm.Length / Stride;
        }
    }

    public double Seconds
    {
        get
        {
            return Count / (double)Rate;
        }
    }

    public int Frames(int fps)
    {
        return (int)Math.Ceiling(Count * (double)fps / Rate);
    }

    public SoundClip(string name, byte[] bytes, Guid id)
    {
        if (bytes.Length < 4 || bytes.Length % 4 != 0 || bytes.Length > Capacity)
            throw new InvalidDataException("音频长度不符合要求");
        pcm = bytes;
        Name = name;
        Id = id;
        peaks = new ushort[(Count + Block - 1) / Block];
        int biggest = 0;
        for (int j = 0; j < peaks.Length; j++)
        {
            int end = Math.Min((j + 1) * Block * 4, pcm.Length), p = 0;
            for (int i = j * Block * 4; i < end; i += 2)
            {
                int a = (short)(pcm[i] | pcm[i + 1] << 8);
                if (a < 0)
                    a = -a;
                if (a > p)
                    p = a;
            }

            peaks[j] = (ushort)p;
            if (p > biggest)
                biggest = p;
        }

        max = Math.Max(128, biggest);
    }

    public static string FF()
    {
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            try
            {
                string dir = folder.Trim().Trim('"');
                if (!Path.IsPathRooted(dir))
                    continue;
                string exe = Path.Combine(dir, "ffmpeg.exe");
                if (File.Exists(exe))
                    return exe;
            }
            catch
            {
            }
        }

        throw new InvalidOperationException("找不到 FFmpeg，请检查系统 PATH。");
    }

    public static SoundClip Import(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("找不到音频文件。");
        string arg = "-nostdin -hide_banner -loglevel error -protocol_whitelist file,pipe -i \"" + Path.GetFullPath(path) + "\" -map 0:a:0 -vn -ar 48000 -ac 2 -c:a pcm_s16le -t 1800.01 -f s16le pipe:1";
        var si = new ProcessStartInfo(FF(), arg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using (Process p = Process.Start(si))
        using (MemoryStream ms = new MemoryStream())
        {
            var err = p.StandardError.ReadToEndAsync();
            p.StandardOutput.BaseStream.CopyTo(ms);
            p.WaitForExit();
            if (ms.Length > Capacity)
                throw new InvalidDataException("单条音频最长 30 分钟，可以先分段再导入。");
            if (ms.Length < 4 || p.ExitCode != 0)
                throw new InvalidDataException("无法读取音轨，请确认文件有可用的声音。\n" + err.Result);
            return new SoundClip(Path.GetFileName(path), ms.ToArray(), Guid.NewGuid());
        }
    }

    public void Write(BinaryWriter w, string file, bool autosave)
    {
        w.Write(Name);
        w.Write(Id.ToByteArray());
        w.Write(pcm.Length);
        w.Write(autosave);
        if (!autosave)
        {
            w.Write(pcm);
            return;
        }

        string store = Path.Combine(Path.GetDirectoryName(file), Id.ToString("N") + ".gpcm");
        if (File.Exists(store) && new FileInfo(store).Length == pcm.Length)
            return;
        string pending = store + "." + Guid.NewGuid().ToString("N") + ".writing";
        File.WriteAllBytes(pending, pcm);
        if (!File.Exists(store))
            File.Move(pending, store);
        else if (new FileInfo(store).Length != pcm.Length)
            throw new IOException("草稿音频文件不完整，请另存工程。");
    }

    public static SoundClip Read(BinaryReader b, string file)
    {
        string name = b.ReadString();
        Guid id = new Guid(b.ReadBytes(16));
        int n = b.ReadInt32();
        bool external = b.ReadBoolean();
        if (n < 4 || n > Capacity || n % 4 != 0)
            throw new InvalidDataException("音轨数据大小不正确");
        byte[] bytes;
        if (external)
        {
            string store = Path.Combine(Path.GetDirectoryName(file), id.ToString("N") + ".gpcm");
            if (!File.Exists(store) || new FileInfo(store).Length != n)
                throw new InvalidDataException("草稿的配套声音文件不在原文件夹。请连同 .gpcm 文件一起恢复。");
            bytes = File.ReadAllBytes(store);
        }
        else
        {
            if (b.BaseStream.Length - b.BaseStream.Position < n)
                throw new InvalidDataException("音轨不完整");
            bytes = b.ReadBytes(n);
        }

        return new SoundClip(name, bytes, id);
    }
}

sealed class Speakers : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Format
    {
        public ushort type, ch;
        public uint rate, bytes;
        public ushort block, bits, extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public IntPtr data;
        public uint length, recorded;
        public UIntPtr user;
        public uint flags, loops;
        public IntPtr next, reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Clock
    {
        public uint type, value, more;
    }

    [DllImport("winmm.dll")]
    static extern int waveOutOpen(out IntPtr device, uint dev, ref Format format, IntPtr cb, IntPtr instance, int flags);
    [DllImport("winmm.dll")]
    static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int len);
    [DllImport("winmm.dll")]
    static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int len);
    [DllImport("winmm.dll")]
    static extern int waveOutWrite(IntPtr h, IntPtr hdr, int len);
    [DllImport("winmm.dll")]
    static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")]
    static extern int waveOutClose(IntPtr h);
    [DllImport("winmm.dll")]
    static extern int waveOutGetPosition(IntPtr h, ref Clock pos, int cb);
    IntPtr h = IntPtr.Zero, hdr = IntPtr.Zero;
    GCHandle pinned;
    int len = Marshal.SizeOf(typeof(Header));
    bool prepared;
    public int Samples { get; private set; }

    public bool Running
    {
        get
        {
            return hdr != IntPtr.Zero && prepared;
        }
    }

    public bool Complete
    {
        get
        {
            return !Running || (Marshal.ReadInt32(hdr, (int)Marshal.OffsetOf(typeof(Header), "flags")) & 1) != 0;
        }
    }

    public double Seconds
    {
        get
        {
            if (!Running)
                return 0;
            if (Complete)
                return Samples / 48000.0;
            Clock c = new Clock
            {
                type = 2
            };
            if (waveOutGetPosition(h, ref c, 12) != 0)
                return -1;
            return c.type == 2 ? c.value / 48000.0 : c.type == 4 ? c.value / 192000.0 : c.type == 1 ? c.value / 1000.0 : -1;
        }
    }

    public bool Start(SoundClip clip, int pos, int max)
    {
        Stop();
        Samples = Math.Min(clip.Count - pos, max);
        if (Samples <= 0 || pos < 0)
            return false;
        if (h == IntPtr.Zero)
        {
            Format fmt = new Format
            {
                type = 1,
                ch = 2,
                rate = 48000,
                bytes = 192000,
                block = 4,
                bits = 16
            };
            if (waveOutOpen(out h, 0xffffffff, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            {
                h = IntPtr.Zero;
                return false;
            }
        }

        pinned = GCHandle.Alloc(clip.pcm, GCHandleType.Pinned);
        Header header = new Header
        {
            data = IntPtr.Add(pinned.AddrOfPinnedObject(), pos * 4),
            length = (uint)(Samples * 4)
        };
        hdr = Marshal.AllocHGlobal(len);
        Marshal.StructureToPtr(header, hdr, false);
        prepared = waveOutPrepareHeader(h, hdr, len) == 0;
        if (!prepared || waveOutWrite(h, hdr, len) != 0)
        {
            Stop();
            return false;
        }

        return true;
    }

    public void Stop()
    {
        if (h != IntPtr.Zero && prepared)
        {
            waveOutReset(h);
            waveOutUnprepareHeader(h, hdr, len);
            prepared = false;
        }

        if (hdr != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(hdr);
            hdr = IntPtr.Zero;
        }

        if (pinned.IsAllocated)
            pinned.Free();
    }

    public void Dispose()
    {
        Stop();
        if (h != IntPtr.Zero)
        {
            waveOutClose(h);
            h = IntPtr.Zero;
        }
    }
}
