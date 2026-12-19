# HANDOFF: eszy-switch

Goal: switch the input of one monitor between a MacBook Air and a Windows PC with a hotkey, instead of the joystick on the back of the monitor.

## Hardware

- Monitor: Xiaomi 2K Monitor A27Qi 2026 (P27QDA-RAGL). It has 1x DP 1.4, 1x HDMI 2.0, no USB hub and no KVM.
- Mac: MacBook Air M4, lid closed (clamshell). It connects with a USB-C to DisplayPort cable to the monitor's DP port, input value `15`.
- PC: connects with an HDMI cable to the monitor's HDMI port, input value `17` (sent and confirmed from the Mac).
- Keyboard and mouse: one set for both machines. A switch on each device selects Bluetooth with Mac mode or the 2.4 GHz USB receiver with Windows mode. No software can change it.

## Decisions (agreed)

- Approach A: each machine has one hotkey, "switch to the other machine". There is no network link between the machines and no Deskflow for now. Deskflow is a possible later step if flipping the keyboard and mouse switches gets annoying.
- Order when switching: press the hotkey on the current machine first, then flip the keyboard and mouse switches.
- Hotkeys use only what the OS already has:
  - Mac: a Shortcuts app action "Run Shell Script" with `/opt/homebrew/bin/m1ddc set input 17`, bound to a keyboard shortcut.
  - Windows: `ControlMyMonitor.exe` (NirSoft), started from a `.lnk` whose "Shortcut key" is `Ctrl+Alt+S`. It runs `/SetValue <monitor> 60 15`.
- The repo will hold `mac/switch-to-pc.sh`, the Windows shortcut or `.bat` file, and `README.md` with setup steps.

## Test results so far (from the Mac, 2026-12-19)

- `m1ddc display list` shows `Mi Monitor`, so DDC/CI works over USB-C to DP.
- `m1ddc get input` returns `15` while the Mac is showing.
- `m1ddc set input 17` switches the monitor to the PC. The Mac still sees the display afterwards, so there is no hotplug drop and the Mac did not sleep.
- After that, `m1ddc set input 15` from the Mac does nothing, and `get input` fails with `DDC communication failure: no valid reply`. The monitor only accepts DDC from the input it is currently showing, so the switch back to the Mac has to come from the PC.

## Test results from the PC (Windows, 2026-12-19)

Setup that works (Git Bash, inside this repo). The `-x64` zip URL returns 404, and Git Bash on this PC has no `unzip`:

```bash
curl -L -A "Mozilla/5.0" -o cmm.zip https://www.nirsoft.net/utils/controlmymonitor.zip
/c/Windows/System32/tar.exe -xf cmm.zip ControlMyMonitor.exe && rm cmm.zip
export MSYS_NO_PATHCONV=1
./ControlMyMonitor.exe /smonitors monitors.txt
./ControlMyMonitor.exe /stext vcp.txt
# Both files are UTF-16, so plain grep finds nothing:
iconv -f UTF-16 -t UTF-8 vcp.txt | tr -d '\r' | grep -iE "VCP Code *: 60" -A6
# Single quotes: inside double quotes bash turns \ into \ and the monitor name is wrong.
./ControlMyMonitor.exe /SetValue '\.\DISPLAY1\Monitor0' 60 15
```

1. `monitors.txt`: device `\.\DISPLAY1\Monitor0`, name `Mi Monitor`, short ID `XMI3001`, adapter `AMD Radeon RX 9060 XT`.
2. VCP 60 `Input Select`: Read+Write, current value `17`, possible values `17, 15`.
3. Yes. `/SetValue "\.\DISPLAY1\Monitor0" 60 15` switches the monitor to the Mac (tested from PowerShell). The first try from Git Bash did nothing because of the double-quote problem above. `Primary` as the monitor name was not tested.
4. Not tested yet: the MacBook lid was open during the test, so macOS had two displays. Repeat with the lid closed.
5. GPU: AMD Radeon RX 9060 XT.

Other notes:
- `/GetValue` returns the value as the process exit code, and `0` when the monitor does not answer. Read it from PowerShell with `Start-Process -Wait -PassThru`; Git Bash `$?` gave `0`.
- DDC writes from the PC work (brightness VCP `10` was set and read back).
- Both directions work by DDC, so the joystick fallback is not needed.

## NEXT

1. Add `windows/switch-to-mac.bat` (or a `.lnk` with `Ctrl+Alt+S`) running `ControlMyMonitor.exe /SetValue "\.\DISPLAY1\Monitor0" 60 15`.
2. Add `mac/switch-to-pc.sh` running `/opt/homebrew/bin/m1ddc set input 17`, bound in Shortcuts.
3. Add `README.md` with setup steps for both machines.
4. Repeat test 4 with the MacBook lid closed.
