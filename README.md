<div align="center">
  <img src="Watch264/Assets/logo.png" alt="Watch264 Logo" width="112" height="112" />
  <h1>Watch264</h1>
  <p><strong>A fast, frame-accurate raw H.264 Annex-B bitstream player and inspector for Windows.</strong></p>

  <p>
    <img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10.0" />
    <img src="https://img.shields.io/badge/Platform-Windows%20x64-0078D6?style=flat-square" alt="Windows x64" />
    <img src="https://img.shields.io/badge/UI-WPF%20Desktop-7C3AED?style=flat-square" alt="WPF Desktop" />
    <img src="https://img.shields.io/badge/Decoder-FFmpeg%207%20(Sdcb.FFmpeg)-007808?style=flat-square&logo=ffmpeg&logoColor=white" alt="FFmpeg 7" />
    <img src="https://img.shields.io/badge/Installer-WiX%20v5%20MSI-06B6D4?style=flat-square" alt="WiX v5 MSI" />
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-10B981?style=flat-square" alt="License: MIT" /></a>
    <img src="https://img.shields.io/badge/By-Darnok%20Technologies%2C%20Inc.-15161D?style=flat-square" alt="Darnok Technologies, Inc." />
  </p>

  <p>
    <a href="#why-watch264">Why Watch264?</a> •
    <a href="#key-features">Key Features</a> •
    <a href="#supported-formats">Supported Formats</a> •
    <a href="#keyboard--mouse-shortcuts">Shortcuts</a> •
    <a href="#installation">Installation</a> •
    <a href="#architecture">Architecture</a> •
    <a href="#building-from-source">Build</a> •
    <a href="#license">License</a>
  </p>
</div>

---

<div align="center">
  <img src="docs/screenshot.png" alt="Watch264 playing a 1280x720 High L3.1 H.264 stream with the Stream & Frame Inspector drawer open" width="900" />
  <p><em>Watch264 inspecting a 1280×720 High-profile Annex-B stream with the Stream &amp; Frame Inspector and IDR keyframe timeline active.</em></p>
</div>

---

## Why Watch264?

Raw H.264 elementary streams (`.264`, `.h264`, `.avc`) captured from IP cameras, RTSP dumps, hardware encoders, embedded SoCs, or codec test benches lack a container header like MP4 or MKV. As a result, most desktop media players:

- Fail to open raw Annex-B streams or guess wrong timestamps.
- Cannot scrub backward, step frame-by-frame, or jump cleanly to IDR keyframes.
- Hide bitstream internals such as SPS profile/level, chroma/bit-depth, slice types (`I` / `P` / `B`), byte offsets, and access unit sizes.
- Force a slow transcode just to share a clip in a standard `.mp4` wrapper.

**Watch264** solves this by streaming Annex-B start codes in parallel chunks, parsing SPS and slice headers directly in C#, grouping NAL units into frame-accurate Access Units, and decoding frames through FFmpeg 7 with a pooled BGRA lookahead pipeline — all inside a responsive dark-themed WPF desktop workspace.

---

## Key Features

### 1. Parallel Annex-B Bitstream Indexing
- **Chunked NAL scanning** (`H264AnnexBIndexer` / `AnnexBNalScanner`) streams large `.264` / `.h264` / `.avc` files in parallel with boundary deduplication and cancellable progress reporting.
- **Native bitstream parsing** (`H264SpsParser`, `H264SliceHeaderParser`, `AccessUnitBuilder`) extracts SPS/PPS parameter sets, video resolution, H.264 profile/level, chroma format & bit depth, VUI frame rate, and per-frame slice types (`I`, `P`, `B`).
- **Command-line & drag-and-drop launch**: Drop any `.264` / `.h264` / `.avc` file straight onto the window or pass a path via `Watch264.exe <file>` (or double-click associated files when installed).

### 2. Frame-Accurate Playback & Lookahead Decoding
- **Scrubbing with IDR keyframe ticks**: The timeline renders visual tick marks for IDR keyframes so you can see GOP cadence at a glance and scrub smoothly across any frame.
- **Precision stepping & jumping**: Step forward/backward 1 frame, jump to previous/next IDR keyframe, jump ±5 seconds, jump to Start/End, and toggle Loop playback.
- **FPS override & playback speed**: Keep stream VUI FPS (`Auto`) or override playback rate (`15`, `24`, `25`, `29.97`, `30`, `50`, `60` FPS) alongside speed multipliers (`0.25x`, `0.5x`, `1x`, `1.5x`, `2x`, `4x`).
- **Low-allocation decode pipeline**: Powered by `Sdcb.FFmpeg` (`FFmpeg 7.0` native `win-x64` runtime) with `FrameLookaheadBuffer` and `FrameBufferPool` for responsive playback and stepping.

### 3. Collapsible Stream & Frame Inspector (`I`)
Toggle the right-hand **Inspector** drawer to inspect both file-wide stream metrics and exact per-frame telemetry:
- **Stream Details**: File name/path, file size, resolution, H.264 Profile / Level, chroma subsampling & bit depth, VUI FPS, total frame count, duration, IDR keyframe count, average GOP length, and estimated bitrate.
- **Current Frame**: Frame index, timecode, color-coded slice badge (**I-frame** green, **P-frame** amber, **B-frame** violet), exact hexadecimal byte offset, and Access Unit byte size.
- **Virtualized Keyframe List**: Scroll through every IDR keyframe in a virtualized list and click any entry to seek directly to that frame.

### 4. Interactive Inspection Viewport
- **Zoom & Pan**: Zoom with mouse wheel or `+` / `-`, drag to pan across fine macroblock/pixel detail, and reset with `0`.
- **Fit Modes**: Cycle between `Fit`, `100%` (pixel-accurate), and `Fill` directly from the transport bar.
- **Distraction-Free Fullscreen**: Double-click the viewport or press `F` / `F11` to toggle fullscreen (`Esc` to exit), complete with sleek HUD OSD toast feedback.

### 5. Lossless MP4 Remuxing & Frame Snapshots
- **Lossless MP4 Export (`Ctrl+E`)**: Remuxes the raw H.264 Annex-B bitstream into a standard `.mp4` container (`Mp4Exporter`) with **zero video re-encoding**, honoring your active FPS override and showing cancellable export progress.
- **PNG Frame Snapshot (`S`)**: Saves the exact currently displayed decoded frame as a lossless `.png` image (`PngSnapshotService`).

---

## Supported Formats

| Direction | Extensions | Notes |
| --- | --- | --- |
| **Input** | `.264`, `.h264`, `.avc` | Raw Annex-B H.264 elementary bitstreams (video-only, no embedded audio track; SPS/PPS + VCL NAL units) |
| **Export** | `.mp4` | Lossless container remuxing (no re-encoding; applies selected FPS) |
| **Snapshot** | `.png` | Lossless PNG capture of the current decoded frame |

---

## Keyboard & Mouse Shortcuts

### Keyboard Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl + O` | Open `.264` / `.h264` / `.avc` bitstream |
| `Ctrl + E` | Export lossless `.mp4` |
| `S` | Save current frame as `.png` snapshot |
| `Space` / `K` | Play / Pause |
| `Left` / `,` | Step backward 1 frame |
| `Right` / `.` | Step forward 1 frame |
| `Ctrl + Left` | Jump to previous IDR keyframe |
| `Ctrl + Right` | Jump to next IDR keyframe |
| `Shift + Left` | Jump backward 5 seconds |
| `Shift + Right` | Jump forward 5 seconds |
| `Home` / `End` | Seek to first / last frame |
| `L` | Toggle loop playback |
| `[` / `]` | Decrease / increase playback speed |
| `I` | Toggle Stream & Frame Inspector drawer |
| `+` / `-` | Zoom in / zoom out |
| `0` | Reset zoom & pan |
| `F` / `F11` | Toggle fullscreen |
| `Esc` | Exit fullscreen |

### Mouse & Transport Controls

| Interaction | Action |
| --- | --- |
| **Drag & drop file** | Index and open a `.264` / `.h264` / `.avc` file |
| **Single click viewport** | Play / Pause |
| **Double-click viewport** | Toggle fullscreen |
| **Mouse wheel on viewport** | Zoom in / out |
| **Left-drag on viewport** | Pan around zoomed frame |
| **Click keyframe in Inspector** | Seek directly to selected IDR keyframe |
| **Fit / 100% / Fill pill** | Cycle viewport scaling mode |
| **Mute button / Volume slider** | UI transport volume control (note: raw H.264 Annex-B bitstreams are video-only) |

---

## Installation

Watch264 ships with a 64-bit Windows Installer (`.msi`) built with WiX Toolset v5. By default, the MSI bundles a **self-contained `.NET 10` runtime and `FFmpeg 7` native libraries**, so end users do not need to pre-install any dependencies.

1. Download `Watch264-<version>-x64.msi` from the [GitHub Releases](https://github.com/konraddeleon55/Watch264/releases/latest) page (or build it locally from source).
2. Run the `.msi` wizard:
   - Choose your install location (defaults to `C:\Program Files\Watch264`).
   - Optionally select **File Associations (`.264`, `.h264`, `.avc`)** and **Desktop Shortcut**.
3. Launch **Watch264** from the Start Menu, Desktop, double-clicking an associated bitstream file, or from a terminal:
   ```powershell
   Watch264.exe "C:\path\to\stream.264"
   ```

---

## Architecture

Watch264 follows a clean, layered architecture with strict separation between domain bitstream parsing, playback orchestration, FFmpeg/filesystem infrastructure, and WPF presentation:

```text
Watch264 (WPF Presentation)
   ├── Watch264.Application (Playback state, lookahead buffer, transport abstractions)
   │      └── Watch264.Domain (Zero-dependency Annex-B, SPS, slice header & AU parsing)
   └── Watch264.Infrastructure (Parallel file indexer, Sdcb.FFmpeg decoder & MP4 remuxer)
```

| Project | Role |
| --- | --- |
| `Watch264.Domain` | Pure C# H.264 Annex-B start code matcher, Exp-Golomb `BitReader`, `H264SpsParser`, `H264SliceHeaderParser`, `AccessUnitBuilder`, and `KeyframeNavigator` |
| `Watch264.Application` | `MediaPlayerController`, `FrameLookaheadBuffer`, `PlaybackStateStore`, and transport/decoder interfaces |
| `Watch264.Infrastructure` | `H264AnnexBIndexer`, `AnnexBNalScanner`, `H264DecoderSession` (`Sdcb.FFmpeg`), `FrameBufferPool`, `BgraFrameConverter`, and `Mp4Exporter` |
| `Watch264` | WPF desktop UI (`net10.0-windows`, `x64`) with custom dark theme, viewport zoom/pan, inspector drawer, OSD toasts, and snapshot service |
| `Watch264.Tests` | Automated xUnit suite (**105 tests**) covering Domain, Application, Infrastructure, Integration, and WPF Presentation smoke tests |
| `Watch264.Installer` | WiX Toolset v5 SDK-style `.msi` installer (`WixToolset.Sdk/5.0.2`) |

---

## Building from Source

### Prerequisites
- Windows 10 or Windows 11 (`x64`)
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (or newer, e.g. .NET 11 SDK)

### Build, Run & Test

```powershell
# Restore & build the application
dotnet build Watch264.slnx

# Run the WPF desktop app
dotnet run --project Watch264\Watch264.csproj

# Run all 105 automated tests
dotnet test Watch264.slnx
```

### Build the Windows Installer (`.msi`)

WiX Toolset v5 (`WixToolset.Sdk/5.0.2`) restores automatically via NuGet—no separate WiX installation is needed.

```powershell
# Self-contained x64 MSI (recommended for distribution)
.\build-installer.ps1

# Specify a custom release version
.\build-installer.ps1 -Version 1.2.0

# Build a smaller framework-dependent MSI (requires .NET 10 Desktop Runtime on target PC)
.\build-installer.ps1 -FrameworkDependent

# Or build directly via dotnet CLI / full Release solution build
dotnet build Watch264.slnx -c Release
```

The compiled installer is written to:
`Watch264.Installer\bin\Release\Watch264-<version>-x64.msi`

---

## Support

If Watch264 saves you time inspecting raw bitstreams, you can support ongoing development here:
- [Buy Me a Coffee](https://buymeacoffee.com/konraddeleon)

---

## License

Watch264 is licensed under the [MIT License](LICENSE).  
Bundled native FFmpeg libraries (`Sdcb.FFmpeg.runtime.windows-x64`) remain subject to their respective upstream licenses.

---

<div align="center">
  <strong>Copyright © 2026 Darnok Technologies, Inc. All rights reserved.</strong>
</div>
