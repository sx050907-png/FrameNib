# FrameNib

**A pen-first storyboard editor for Windows.** Sketch a shot, carry selected strokes into the next shot, then adjust the cut against an audio waveform. The editor runs locally and the interface is in Simplified Chinese.

[Download for Windows x64](https://github.com/sx050907-png/FrameNib/releases/latest) · [中文使用指南](docs/guide.zh-CN.md) · [GPL-3.0-only](LICENSE)

![FrameNib with a coastal storyboard, five shots and an audio waveform](docs/workspace.png)

## 快速开始

FrameNib 是一款手绘分镜工具，原名「格间」。支持 Windows 手写笔和鼠标，沿用原有的 .gstory 工程格式。

1. 从 [Releases](https://github.com/sx050907-png/FrameNib/releases/latest) 下载便携压缩包，解压到可写文件夹，运行 FrameNib.exe。
2. 打开包内的 Harbor.gstory，按空格试听《归航》。时间轴下方的绿色波形可以拖动定位。
3. 按 M 框选第三镜的帆船。拖蓝框移动，拖四角等比缩放，拖圆形箭头旋转。点「到下一镜」可以复制所选笔画。
4. 按 Ctrl+Shift+S 另存练习工程。按 Ctrl+N 新建自己的分镜。

## 调整每镜时长

拖镜头右边的双竖线，沿着绿色竖线对齐波形。右边栏可一键切换 0.5、1、2、3 或 5 秒，点加减号每次调一帧。需要精确时长时，点秒数输入整秒和额外帧数。后续镜头跟着移动，音轨位置保持不变。

## Drawing and editing

| Task | Controls |
| --- | --- |
| Sketch, color, erase or fill | B, C, E, K |
| Select strokes, change size or rotate | M, then drag a selection handle |
| Copy selected strokes to another shot | Ctrl+C, PgUp or PgDn, Ctrl+V |
| Carry the selection straight into the next shot | Ctrl+Shift+D |
| Create, duplicate or split a shot | N, Ctrl+D, S |
| Switch between one shot and six panels | V |
| Focus on the canvas | F |
| Import sound, play or pause | Ctrl+I, Space |

Hold the pen still until the ring completes, lift it, then tap a tool. Adjust the hold time and ring delay with the gear button.

<details>
<summary>See the pen wheel</summary>

![Pen wheel on the storyboard canvas](docs/pen-wheel.png)
</details>

## Requirements and files

- Windows 10 1703 or later or Windows 11, x64, with .NET Framework 4.8. Use a writable folder. The application is unsigned.
- For audio import and MP4 export, put an FFmpeg build with the required decoders, libx264 and AAC on PATH. FFmpeg is not bundled. You can draw, play the included project, and export PNG or HTML without it.
- A saved .gstory contains editable artwork, shot notes, timing and any imported audio. Drafts and pen preferences live in the adjacent 草稿 folder. Keep the entire folder together when moving drafts with sound.
- Copy and paste works within the same window and canvas dimensions. One audio track is supported, up to 30 minutes.

## Build from source

Run these commands from a PowerShell prompt at the repository root on Windows x64. The script uses the .NET Framework compiler and renders the app icon from source.

~~~powershell
.\build.ps1
.\build\FrameNib.exe
~~~

Run the drawing, timeline, editing and serialization checks with the following command in an interactive Windows desktop session.

~~~powershell
.\build.ps1 -Test
~~~

The test build runs in its own new directory under build and produces pass.log, screenshots and Harbor.gstory. The example uses native editable shapes and synthesized surf noise. The application build excludes the test suite. Tests using external media fixtures and device checks are conditional.

## Project layout

- [src](src) contains the WinForms editor. Start at [App.cs](src/App.cs) and [Studio.cs](src/Studio.cs).
- [Reel.cs](src/Reel.cs) handles projects and shot data. [InkTransform.cs](src/InkTransform.cs) handles stroke geometry and paint resampling.
- [tests](tests) contains the test runner and [the example project generator](tests/Harbor.cs).
- [assets](assets) builds the icon from [Brand.cs](src/Brand.cs).

## License

Copyright © 2026 FrameNib contributors. FrameNib is distributed under the [GNU General Public License, version 3 only](LICENSE), without warranty.
