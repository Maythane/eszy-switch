# eszy-switch

กด hotkey เพื่อสลับ input ของจอ Xiaomi A27Qi 2026 ระหว่าง MacBook (DP) กับ PC (HDMI) ผ่าน DDC/CI แทนการกด joystick หลังจอ

| เครื่อง | hotkey | ผล |
|---|---|---|
| Mac | `Ctrl+Option+Cmd+S` | สลับจอไป PC (`m1ddc set input 17`) |
| PC | `Ctrl+Alt+Shift+S` | สลับจอไป Mac (`ControlMyMonitor /SetValue XMI3001 60 15`) |

จอรุ่นนี้รับคำสั่ง DDC จากเครื่องที่กำลังแสดงบนจออยู่เท่านั้น แต่ละเครื่องจึงสั่งได้ทางเดียว คือสลับไปอีกเครื่อง

วิธีใช้: กด hotkey บนเครื่องที่ใช้อยู่ **ก่อน** แล้วค่อยสลับสวิตช์บน keyboard และ mouse ไปอีกเครื่อง

ถ้าจอไม่ตอบสนองคำสั่ง ให้เปิดเมนู OSD ของจอแล้วตรวจว่าเปิด DDC/CI อยู่

## Mac

1. ติดตั้ง m1ddc:
   ```bash
   brew install m1ddc
   m1ddc get input   # ตอนจอแสดง Mac อยู่ ต้องได้ 15
   ```
2. สร้างแอป `Switch to PC` สำหรับคลิกเปิด จากนั้นเปิดได้จาก Spotlight หรือลากไปวางที่ Dock:
   ```bash
   mkdir -p ~/Applications
   osacompile -o ~/Applications/"Switch to PC.app" -e 'do shell script "/opt/homebrew/bin/m1ddc set input 17"'
   ```

ถ้าอยากใช้ hotkey ด้วย ให้ทำข้อ 3–5 ต่อ ถ้าไม่ใช้ข้ามไปได้

3. เปิดแอป Shortcuts ไปที่ Settings > Advanced แล้วเปิด **Allow Running Scripts**
4. สร้าง shortcut ใหม่ชื่อ `Switch to PC` เพิ่ม action **Run Shell Script** แล้วใส่คำสั่ง:
   ```
   /opt/homebrew/bin/m1ddc set input 17
   ```
5. เปิดแผง ⓘ (Shortcut Details) เลือก **Add Keyboard Shortcut** แล้วกด `Ctrl+Option+Cmd+S`

## Windows

ใน PowerShell รันคำสั่งต่อไปนี้เพื่อดาวน์โหลด ControlMyMonitor แล้วสร้าง shortcut ใน Start Menu พร้อม hotkey:

```powershell
$dir = "$env:LOCALAPPDATA\ControlMyMonitor"
New-Item -ItemType Directory -Force $dir | Out-Null
Invoke-WebRequest -UserAgent "Mozilla/5.0" https://www.nirsoft.net/utils/controlmymonitor.zip -OutFile "$dir\cmm.zip"
Expand-Archive -Force "$dir\cmm.zip" $dir; Remove-Item "$dir\cmm.zip"

$lnk = (New-Object -ComObject WScript.Shell).CreateShortcut("$([Environment]::GetFolderPath('Programs'))\Switch to Mac.lnk")
$lnk.TargetPath  = "$dir\ControlMyMonitor.exe"
$lnk.Arguments   = "/SetValue XMI3001 60 15"
$lnk.Hotkey      = "CTRL+ALT+SHIFT+S"
$lnk.WindowStyle = 7
$lnk.Save()
```

ทดสอบตอนจอแสดง PC อยู่ ด้วย `& "$env:LOCALAPPDATA\ControlMyMonitor\ControlMyMonitor.exe" /SetValue XMI3001 60 15` แล้วจอต้องสลับไป Mac

ถ้าใช้ `XMI3001` ไม่ได้ ให้เปลี่ยนเป็น `\\.\DISPLAY1\Monitor0` (ใช้ backslash 2 ตัวข้างหน้า) ดูชื่อ monitor ที่ถูกต้องได้จากคำสั่ง `ControlMyMonitor.exe /smonitors monitors.txt`

Windows รับ hotkey ของไฟล์ `.lnk` เฉพาะไฟล์ที่อยู่บน Desktop หรือใน Start Menu เท่านั้น หลังสร้าง shortcut แล้ว hotkey อาจยังไม่ทำงานจนกว่าจะ sign out แล้ว sign in ใหม่ 1 ครั้ง

### แอป tray: EszySwitch (Windows)

ใน Windows ปรับความสว่างของจอภายนอกไม่ได้ แอปนี้จึงปรับผ่าน DDC/CI ให้แทน ตั้งค่าได้ดังนี้:

- ความสว่าง, contrast, volume, color temp (6500K / 9300K / User พร้อม R/G/B) และภาษา OSD
- โหมดภาพ STD / Reading / Movie / Game / Night ที่แอปเก็บเอง เพราะโหมดในเมนูจอสั่งผ่าน DDC ไม่ได้ ปรับค่าแล้วบันทึกทับโหมดได้ ค่าจะอยู่ใน `%APPDATA%\EszySwitch\modes.txt`
- ปุ่ม Switch to Mac, ปิดจอ และ reset

ปุ่มลัด:

- `Fn+F1` / `Fn+F2`: ลด/เพิ่มความสว่าง
- `Ctrl+Alt+Shift+M`: เปิดหน้าต่าง
- `Ctrl+Alt+Shift+↑` / `↓`: เพิ่ม/ลดความสว่าง

Build ด้วย `windows\build.bat` ซึ่งใช้ `csc.exe` ที่มากับ Windows ไม่ต้องติดตั้ง .NET SDK จะได้ไฟล์ `windows\EszySwitch.exe`

ถ้าต้องการให้แอปเปิดเองตอน login ให้รันคำสั่งนี้:

```powershell
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name EszySwitch -Value "`"$PWD\windows\EszySwitch.exe`""
```

ก่อน build ใหม่ต้องปิดแอปจาก tray ก่อน เพราะ exe ที่กำลังรันอยู่ถูกเขียนทับไม่ได้

## ข้อมูลอ้างอิง

- input DP (Mac) = `15`, HDMI (PC) = `17` (VCP `0x60`)
- ทดสอบกับ MacBook Air M4 ที่ต่อ USB-C เข้าพอร์ต DP ตรงๆ และ PC ที่ใช้ AMD RX 9060 XT ต่อผ่าน HDMI
- ถ้ารำคาญที่ต้องสลับสวิตช์ keyboard และ mouse ทุกครั้ง ลองใช้ [Deskflow](https://github.com/deskflow/deskflow) ให้ keyboard และ mouse ต่อกับเครื่องเดียวตลอด
