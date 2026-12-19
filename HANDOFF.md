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

## NEXT: Windows test (run on the PC, in Git Bash, inside this repo)

```bash
curl -L -o cmm.zip https://www.nirsoft.net/utils/controlmymonitor-x64.zip
unzip -o cmm.zip ControlMyMonitor.exe && rm cmm.zip
export MSYS_NO_PATHCONV=1
./ControlMyMonitor.exe /smonitors monitors.txt
./ControlMyMonitor.exe /stext vcp.txt
cat monitors.txt
grep -iE "^VCP Code *: 60" -A6 vcp.txt
# While the monitor is showing the PC:
./ControlMyMonitor.exe /SetValue Primary 60 15
```

If `Primary` does not work, use the monitor string from `monitors.txt`, for example `"\\.\DISPLAY1\Monitor0"`.

Record the answers below, then commit and push (do not commit `ControlMyMonitor.exe`, `monitors.txt` or `vcp.txt`):

1. Contents of `monitors.txt`:
2. VCP 60 block from `vcp.txt` (current value and possible values):
3. Did `/SetValue ... 60 15` switch the monitor to the Mac?
4. When the monitor came back to the Mac, were the windows still in place?
5. PC GPU (NVIDIA, AMD or Intel):

If the PC cannot switch the monitor back to the Mac, the fallback is to keep the Mac hotkey for going to the PC and use the joystick for coming back. That decision is still open.
