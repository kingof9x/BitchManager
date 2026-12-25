<p align="center">
  <img src="assets/header.png" alt="BitchManager" width="100%" style="border-radius: 10px;" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-macOS%2014.0+-000000?style=for-the-badge&logo=apple&logoColor=white" alt="Platform" />
  <img src="https://img.shields.io/badge/Release-v1.1.0-00E5FF?style=for-the-badge&logo=github&logoColor=black" alt="Release" />
  <img src="https://img.shields.io/badge/Swift-5.9%20%2F%20SwiftUI-FA7343?style=for-the-badge&logo=swift&logoColor=white" alt="Swift" />
  <img src="https://img.shields.io/badge/Protocols-MIDI%20%E2%80%A2%20OSC-00E676?style=for-the-badge" alt="Protocols" />
</p>

<p align="center">
  <strong>BitchManager</strong> is the official high-performance macOS companion, lighting engine, and MIDI/OSC command station for the <strong>BitchBoy V1</strong> 69-control hardware console.
</p>

---

## 💿 Quick Install

### 1-Click DMG Installer
1. Download **[BitchManager-Installer.dmg](BitchManager-Installer.dmg)** or grab the latest build from [GitHub Releases](https://github.com/kookly/BitchManager/releases/latest).
2. Double-click **`BitchManager-Installer.dmg`** to mount the disk image.
3. Drag **`BitchManager.app`** into your **`Applications`** folder.
4. Launch and connect your hardware!

> **Automatic GitHub Updates**: BitchManager includes an in-app updater that automatically detects new releases on this repository and updates seamlessly with 1 click.

---

## 🌟 Key Features

### 🎛️ Show Control // Full OSC Studio
- **65-Control MIDI ➔ OSC Matrix**: Independently map every single hardware key, pad, fader, and encoder to custom OSC address paths and network targets.
- **1-Click Industry Templates**: Instant auto-configuration presets for **QLab**, **Resolume Arena**, and **ETC Eos**.
- **Flexible Argument Types**: Transmit `Bang (Trigger)`, `Float (0.0 – 1.0)`, `Integer (0 – 127)`, or `String` arguments with configurable on-release reset values.
- **Manual UDP Packet Tester**: Transmit custom OSC packets directly to any target IP and port with live payload inspection.
- **Hardware Feedback**: Bidirectional LED key illumination and inbound MIDI echo monitoring.

### 🧩 Dynamic Modular Workspace
- **Drag, Drop & Dock Anywhere**: Freely arrange modules across the **Left Wing**, **Right Wing**, and **Bottom Rack**.
- **Dynamic Resizing**: Resize any module on the fly with live drag handles or cycle between presets (`COMPACT`, `STANDARD`, `TALL`, `EXPANDED`).
- **Spotlight Mode**: Click any module title bar to bring it front-and-center in an isolated spotlight overlay with background defocusing.
- **Tactile Hover Magnification**: Subtle visual feedback and hover-scaling across all interactive buttons, faders, and keys.

### ⚡ Reactive Key-Press FX Engine
- **Spatial 2D Physics Animations**: Live visual wave propagation triggered by physical BitchBoy key presses or software clicks.
- **6 FX Modes**: **Ripple Ring**, **Laser Cross**, **Supernova**, **Heat Trail**, **Meteor Drop**, and **Arc Lightning**.
- **Prism Color Dispersion**: Full rainbow spectrum dynamics, adjustable propagation speed, wave decay, and custom neon palettes.

### 💡 Chassis Lighting Studio & Sequencer
- **49-Key RGB Chassis Painter**: Set per-key RGB colors across the 8×4 Grid, 1×8 Strip, and 3×3 Keypad.
- **Multi-Frame Keyframe Sequencer**: Design custom animations, frame delays, and loop playback.
- **15+ Built-in Light Shows**: Wave Synthesizer, Plasma Flow, Matrix Rain, Audio Reactive Pulse, Neon Strobe, Breathing, and Rainbow Cycle.

### 🧠 8-Slot Memory Bank Engine
- **Instant Bank Switching**: Store full hardware setups across 8 memory slots (`SLOT A` through `SLOT H`) split into `BANK A–D` and `BANK E–H`.
- **1-Click Management**: Clone, lock, and customize slot badges and neon themes.
- **JSON Clipboard Export/Import**: Backup, share, or version-control your entire configuration as clean JSON.

### 🎚️ Virtual MIDI Patchbay & Macro Sequencer
- **Virtual MIDI Source (`BitchBoy Virtual Out`)**: Seamless driverless connectivity into Ableton Live, Logic Pro, FL Studio, Reaper, QLab, and Resolume.
- **Real-Time Telemetry & Scope**: Live incoming MIDI log, note velocity curves, and channel transpose (-24 to +24 semitones).
- **Macro Action Engine**: Fire complex QWERTY keystroke chords, text sequences, timed delays, or AppleScript automation from hardware buttons.

---

## 🎹 Hardware Control Layout (69 Controls)

| Section | Controls | Description |
| :--- | :---: | :--- |
| **Top Grid** | `32 Keys` | 8×4 Matrix of RGB/Velocity-sensitive mechanical keys |
| **Middle Strip** | `8 Keys` | 1×8 Row for hotkeys, bank triggers, and navigation |
| **Numeric Keypad** | `9 Keys` | 3×3 Right-hand keypad for direct cue and slot access |
| **Vertical Faders** | `8 Faders` | Smooth 100mm-style continuous controllers |
| **Horizontal Crossfaders** | `4 Faders` | Left/Right transition and blend crossfaders |
| **Rotary Encoders** | `8 Knobs` | 360° continuous rotary parameter dials |

---

## 🛠️ Building from Source

```bash
# Clone the repository
git clone https://github.com/kookly/BitchManager.git
cd BitchManager

# Build Debug version
xcodebuild -scheme BB -configuration Debug build

# Build Release version
xcodebuild -scheme BB -configuration Release build
```

---

## 💬 Community & Support

Have questions, suggestions, or want to share your custom profiles?
- **Discord**: `@Kooklys`
- **GitHub Issues**: [Open an issue or feature request](https://github.com/kookly/BitchManager/issues)

## Project status

**Status:** Testing the Windows port on hardware  
**Waiting on:** Developer: side-by-side test of the Windows port against the Mac app (checklist below)  
**Notes:** Windows port rebuilt from Mac v3.0.0 in [PR #8](https://github.com/kingof9x/BitchManager/pull/8). It launches, passes the automated self-test on Windows, and detects the BitchBoy. First hardware test passed on 2026-12-25 (basic functionality confirmed); each feature below still needs testing. Test build: [BitchManager.exe](https://github.com/kingof9x/BitchManager/releases/download/pr-8/BitchManager.exe).  
**Last updated:** 2026-12-25

### Task list

- [ ] Work through the Windows vs Mac feature checklist below with the BitchBoy plugged in
- [ ] Report anything that differs from the Mac app (a screenshot of each side helps)
- [ ] Merge PR #8 once the checklist passes

### Windows vs Mac feature checklist

Run the Mac app and the Windows build side by side. Tick an item when Windows behaves the same as the Mac. Windows uses Ctrl where the Mac uses ⌘.

**Connection and hardware**
- [ ] Status pill shows ONLINE when the BitchBoy is plugged in, and OFFLINE when unplugged
- [ ] Unplug and replug: it reconnects by itself (and Rescan BitchBoy Hardware, Ctrl+Shift+R, works)
- [ ] On-connect light show and "connected & ready" banner play when the BitchBoy connects (Preview On-Connect FX Now)
- [ ] HW MIDI button mutes and unmutes all MIDI sent to the hardware
- [ ] Key LEDs on the BitchBoy match the colors shown on screen
- [ ] LEDs stay correct after minimising and restoring the window

**Console (69 controls)**
- [ ] 8x4 grid: every pad lights on screen when pressed on the hardware, and shows its name, color and note
- [ ] 1x8 strip (S1 to S8) and 3x3 keypad (P1 to P9) work the same
- [ ] 8 vertical faders (CC 0 to 7) follow the hardware
- [ ] 4 horizontal faders (CC 8 to 11) follow the hardware
- [ ] 8 rotary knobs (CC 20 to 27) follow the hardware; double-click centers at 64
- [ ] Clicking a pad on screen selects it; Shift-click multi-selects; Ctrl+A selects all; Esc deselects
- [ ] RX stream updates when you press a hardware pad

**Color picker and LED HUD**
- [ ] Change the IDLE LED color (slider, VEL box, color name)
- [ ] Change the PRESSED LED color from the quick color palette
- [ ] Rename a key with NAME
- [ ] Step through controls with the < > arrows
- [ ] LED palette modes (Velocity multi-color, Cyber cyan, Matrix green, Solar amber, Synth magenta, Arctic white)

**Mapping editor (right-click a pad, Edit Mapping & Assignment)**
- [ ] Feedback modes: Momentary, Toggle, Static, Custom color, Echo velocity, Disabled
- [ ] Action: Passthrough MIDI
- [ ] Action: QWERTY macro (keystroke chords, typed text, timed delays) types into another app
- [ ] Action: Script (AppleScript on Mac; PowerShell on Windows, `cmd:` prefix for cmd.exe)
- [ ] Action: OSC over UDP (Float, Int, String, Boolean arguments and release value)
- [ ] Action: MIDI Show Control broadcast
- [ ] Action: Art-Net DMX and sACN (E1.31) DMX
- [ ] Assign a keyboard key to a control from the HUD

**Editing**
- [ ] Copy, paste, cut, duplicate a control (Ctrl+C, Ctrl+V, Ctrl+X, Ctrl+D)
- [ ] Paste color only (Ctrl+Alt+V)
- [ ] Undo and redo (Ctrl+Z); Clear Undo History

**Memory slots (A to H)**
- [ ] Switch slots (SLOT menu, Memory Slots module, Ctrl+[ and Ctrl+])
- [ ] Each slot keeps its own colors, names and mappings
- [ ] Save slot (Ctrl+S), clone to next slot (Ctrl+Shift+S), lock a slot, rename a slot
- [ ] Export preset JSON to clipboard (Ctrl+E) and import it back (Ctrl+I)
- [ ] Export and import slot JSON files
- [ ] A JSON exported on the Mac imports on Windows, and the other way round

**MIDI router**
- [ ] MIDI from the BitchBoy reaches a DAW or synth on Windows (pick an output target in the router)
- [ ] MIDI thru, forward notes, forward CCs, forward UI clicks
- [ ] Remap channel, transpose (-24 to +24), velocity curve (Linear, Soft, Hard, Max 127)
- [ ] Send a TEST CHORD and watch the TX out stream
- [ ] Tap tempo
- [ ] (Optional, needs loopMIDI) BitchBoy Virtual Out / Virtual In ports

**Hardware MIDI and mute**
- [ ] Choose what the controller may do: send MIDI, trigger hotkeys, both, or nothing
- [ ] Input channel filter; blocked packet count goes up while muted

**Show control (OSC studio)**
- [ ] QLab template (port 53000, 32 cues, transport keys, 8 volume faders)
- [ ] Resolume template (port 7000, clip grid, layer opacity faders)
- [ ] ETC Eos template (port 8000, Go/Stop, submaster faders)
- [ ] Manual UDP packet tester sends to a target IP and port
- [ ] Enable and disable all OSC mappings; Emergency blackout
- [ ] MSC, Art-Net and sACN tabs send (check with the protocol terminal or a receiver)

**Lighting**
- [ ] Built-in LED FX: Rainbow wave, Cylon scanner, Digital matrix, Cyberpunk pulse, Live fader VU, Fire & embers, Center ripple, Twinkle stars, Strobe flash, Heartbeat, Plasma field, Spiral vortex, EQ dance, Color runner
- [ ] Stop FX and restore preset LEDs (Ctrl+.); Panic blackout (Ctrl+K); Rainbow refresh wave (Ctrl+R)
- [ ] LED cycle calibration sweep
- [ ] Reactive key FX: TEST RIPPLE PULSE, and effects ripple across the hardware when you press keys
- [ ] Custom FX studio: paint frames, frame delays, Loop / Bounce / 1-shot playback
- [ ] Custom FX studio: procedural lighting synthesizer (wave shapes)
- [ ] User custom light shows appear in the FX menu and play on the hardware
- [ ] Custom FX made on the Mac import on Windows

**Protocol terminal**
- [ ] Console, Network and Settings tabs show MIDI, OSC, DMX and system messages
- [ ] Pause logging, clear logs (Ctrl+L), copy logs (Ctrl+Shift+C), text size (Ctrl+Alt+= / - / 0)
- [ ] Inject mock test protocol packets

**Workspace and windows**
- [ ] Drag modules between Left wing, Right wing and Bottom rack (rearrange mode, then DONE)
- [ ] Resize modules (drag handles; Compact, Standard, Expanded for all)
- [ ] Spotlight a module (click its title bar); close with the X or Esc
- [ ] Pop a module out into its own window; dock it back; Dock All (Ctrl+Shift+D)
- [ ] Pin a module window, and keep the main window always on top
- [ ] Reset module positions to defaults
- [ ] Layout and module positions are remembered after restarting the app

**Appearance, sound and app**
- [ ] Chassis themes from the menu, and the Custom Theme Studio
- [ ] Zoom 50% to 200%, and Auto-fit to window (Ctrl+0)
- [ ] Frame rate: 60 FPS and 120 FPS
- [ ] Sound packs: 8-bit arcade, Cherry MX blue, Sci-fi synth, Custom sounds (Manage Custom Sounds), Mute
- [ ] Inspector HUD and engine telemetry
- [ ] Interactive tutorial: every step's tasks tick off, and SHOW ME does the step
- [ ] Check for updates on GitHub, and About BitchManager
- [ ] Settings are kept after quitting and reopening
