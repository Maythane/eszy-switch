Updated: 2026-12-20

# HANDOFF: eszy-switch

## Goal

สลับ input ของจอ Xiaomi 2K Monitor A27Qi 2026 ระหว่าง MacBook Air M4 กับ Windows PC ด้วยการกดปุ่มหรือคลิกครั้งเดียว แทนการกด joystick หลังจอ ทำงานผ่าน DDC/CI (VCP `0x60`)

## Hardware และค่าที่ยืนยันแล้ว

- Mac: MacBook Air M4 ใช้แบบปิดฝา (clamshell) ต่อสาย USB-C เข้าพอร์ต DP ของจอ ค่า input = `15`
- PC: ใช้ AMD Radeon RX 9060 XT ต่อสาย HDMI ค่า input = `17` ใน ControlMyMonitor จอชื่อ `Mi Monitor` short ID `XMI3001`
- keyboard และ mouse เป็นชุดเดียวกัน สลับโหมด Bluetooth/Mac ↔ 2.4G/Windows ด้วยสวิตช์บนอุปกรณ์ software สั่งแทนไม่ได้
- จอรับคำสั่ง DDC **เฉพาะจากเครื่องที่กำลังแสดงอยู่** ดังนั้นแต่ละเครื่องสั่งได้ทางเดียว คือ "สลับไปอีกเครื่อง"

## Current Progress

- `README.md`: คู่มือติดตั้งทั้งสองเครื่อง และคู่มือแอป tray บน Windows
- `windows/EszySwitch.cs` และ `windows/build.bat`: แอป tray บน Windows (เขียนจาก PC) ทำได้ดังนี้:
  - ปรับความสว่าง, contrast, volume, color temp/RGB, ภาษา OSD
  - โหมดภาพที่แอปเก็บเอง
  - Switch to Mac, ปิดจอ, reset
  - hotkey ทั้งหมดเป็น `Ctrl+Alt+Shift+...` เพราะ `Ctrl+Alt+S` ชนกับแอป equalizer
  - build ด้วย `csc.exe` ที่มากับ Windows
- Mac:
  - `/opt/homebrew/bin/m1ddc` (ติดตั้งผ่าน brew)
  - `~/Applications/Switch to PC.app`: สร้างด้วย `osacompile` รันคำสั่ง `m1ddc set input 17` เปิดได้จาก Spotlight หรือ Dock
  - ยังไม่ได้ทดสอบเปิดแอปนี้จริง
- `.gitignore`: ไม่ commit `ControlMyMonitor.exe`, `monitors.txt`, `vcp.txt`, `*.zip`
- push ขึ้น `origin/main` (https://github.com/Maythane/eszy-switch) ล่าสุดที่ `a286e60`

## What Worked

- `m1ddc set input 17` บน Mac สลับจอไป PC ได้ Mac ยังเห็นจออยู่ ไม่เกิด hotplug drop
- `ControlMyMonitor.exe /SetValue "\\.\DISPLAY1\Monitor0" 60 15` บน PC สลับจอกลับ Mac ได้ (ทดสอบจาก PowerShell)
- ส่งงานระหว่าง Mac กับ PC ผ่าน git: เขียน HANDOFF แล้ว push จากเครื่องหนึ่ง แล้ว pull ที่อีกเครื่อง
- ติดตั้ง ControlMyMonitor ใน Git Bash ด้วย `curl -A "Mozilla/5.0" .../controlmymonitor.zip` แล้วแตกไฟล์ด้วย `/c/Windows/System32/tar.exe`

## What Didn't Work

- Mac สั่งสลับจอกลับ DP ตอนจอแสดง HDMI อยู่ไม่ได้: `DDC communication failure: no valid reply` จอไม่รับคำสั่งจากเครื่องที่ไม่ได้แสดงอยู่
- ลิงก์ `controlmymonitor-x64.zip` ตอบ 404 ใช้ `controlmymonitor.zip` แทน
- Git Bash บน PC ไม่มี `unzip`
- `grep` อ่าน `vcp.txt` ไม่เจอค่า เพราะไฟล์เป็น UTF-16 ต้องแปลงด้วย `iconv -f UTF-16 -t UTF-8` ก่อน
- Git Bash แปลง argument ที่ขึ้นต้นด้วย `/` เป็น path ต้องใช้ `MSYS_NO_PATHCONV=1` และใส่ชื่อ monitor ใน single quote
- `Ctrl+Alt+S` บน PC ชนกับแอป equalizer จึงเปลี่ยนเป็น `Ctrl+Alt+Shift+S`
- Deskflow ไม่ได้ช่วยเรื่องการสลับกลับ เพราะ DDC สั่งได้เฉพาะจากเครื่องที่กำลังแสดงอยู่ ตอนนี้จึงเลื่อนการใช้ Deskflow ออกไปก่อน

## Next Steps

1. **ทดสอบจริงตอนปิดฝา Mac** ทำ 3 รอบ:
   - ขั้นตอนต่อรอบ: เปิด `Switch to PC.app` → สลับสวิตช์ keyboard/mouse → บน PC กด `Ctrl+Alt+Shift+S` → สลับสวิตช์กลับ
   - สิ่งที่ต้องดู: Mac ไม่ sleep, หน้าต่างบน Mac ไม่ย้ายที่, ใช้ได้ทุกรอบ
   - ถ้า Mac sleep ให้ลองใช้ `caffeinate` หรือตั้งค่า Energy
2. ยืนยันว่า `/SetValue XMI3001 60 15` (ระบุจอด้วย short ID) ใช้ได้บน PC ถ้าไม่ได้ ให้ใช้ `\\.\DISPLAY1\Monitor0` (backslash 2 ตัวข้างหน้า)
3. ตัดสินใจเรื่องแอปบน Mac ให้เทียบเท่า EszySwitch บน Windows ตอนนี้ผู้ใช้ยังไม่ได้ตอบ มี 2 ทาง:
   - (a) ใช้ MonitorControl (`brew install --cask monitorcontrol`) ร่วมกับ `Switch to PC.app` (แนะนำ)
   - (b) เขียน menu bar app ด้วย Swift เอง
4. ถ้าเลือก (b) ให้ดูรายการ VCP code ของจอรุ่นนี้ได้จาก `windows/EszySwitch.cs`
   - ห้ามส่ง VCP `0xD6` (power mode) แบบไม่ตั้งใจ เพราะจอ Xiaomi บางรุ่นทำงานผิดพลาดกับคำสั่งนี้
