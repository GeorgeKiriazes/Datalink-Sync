# Release notes

## 1.2.1
Adds a way to start over, and lets phones show the CRT screens.

**Rather not install anything?** Use the web version in your browser: https://georgekiriazes.github.io/Datalink-Sync/

**New**
- **Reset** in the File menu deletes everything you have entered and all settings, then starts again as if new. It asks first. WristApp files you added to the program's folder stay.

**Fixed**
- Web version: where the browser allows no full screen, such as on an iPhone, Calibrate and sending with a CRT monitor now use the whole page instead of stopping with an error. A tap ends them. A watch cannot read the lines from a phone.

**Changed**
- Web version: fewer links at the bottom of the page.

**Warning:** while sending with a CRT monitor, the whole screen flickers. Do not use it if flickering light can cause you seizures.

**Which file?** Most people need `Datalink-Sync-1.2.1-Setup.exe`. The `-portable.zip` is the same app without an installer. What you typed in an older version is kept.

**A Pico also needs its firmware**, made by famiclone6502. Download it from [DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter/releases/latest). If your Pico already has it, you're set. The [README](https://github.com/GeorgeKiriazes/Datalink-Sync#readme) has step-by-step instructions.

## 1.2.0
Finds any adapter by itself, and the web version now fits on phones.

**Rather not install anything?** Use the web version in your browser: https://georgekiriazes.github.io/Datalink-Sync/

**New**
- **Every adapter is found automatically**, not only a Pico: an Arduino or Pro Micro with adapter firmware and an original Timex adapter too. The app asks each COM port and remembers the one that answered. In the web version, the browser's list now also shows Arduino and SparkFun boards, and the page finds the adapter among the devices you have allowed.
- **Preview** in the Send window, with CRT Monitor chosen, lists everything that would be sent, without sending or flashing anything.

**Changed**
- **Simulated Sync is gone** as a separate output. If you used it, the app now has CRT Monitor chosen and shows the tutorial first, because sending that way makes the whole screen flicker.
- The CRT monitor's **Test** button is now called **Calibrate**.

**Fixed**
- Web version: on phones, text ran out of its boxes.

**Warning:** while sending with a CRT monitor, the whole screen flickers. Do not use it if flickering light can cause you seizures.

**Not tested yet**
- CRT sending with a real CRT and watch. If you try it, please [tell us](https://github.com/GeorgeKiriazes/Datalink-Sync/issues) whether it worked. Flat screens (LCD, OLED, laptops) cannot send.
- An original Timex adapter, and an Arduino Uno.

**Which file?** Most people need `Datalink-Sync-1.2.0-Setup.exe`. The `-portable.zip` is the same app without an installer. What you typed in an older version is kept.

**A Pico also needs its firmware**, made by famiclone6502. Download it from [DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter/releases/latest). If your Pico already has it, you're set. The [README](https://github.com/GeorgeKiriazes/Datalink-Sync#readme) has step-by-step instructions.

## 1.1.0
Adds sending with a CRT monitor, the way the original software did it in the 1990s, and a web version.

**Rather not install anything?** Use the web version in your browser: https://georgekiriazes.github.io/Datalink-Sync/

**New**
- **CRT monitor:** sends by flashing lines on a real CRT, with the original's screens, tutorial and pictures. The lines adapt to the monitor's refresh rate (50 to 170 Hz), and **Test** in the setup wizard helps to find a good position for the watch.
- **Web version:** the app as a web page, for Chrome, Edge, or Firefox 151 or newer on a computer. It sends through the same Pico, and can use a CRT monitor too, with less exact timing.

**Changed**
- Without an adapter, the setup wizard now suggests a CRT monitor, as the original did. Simulated sync is still there.
- The Pico firmware is no longer copied here. It comes from its own project, which always has the newest version.

**Warning:** while sending with a CRT monitor, the whole screen flickers. Do not use it if flickering light can cause you seizures.

**Not tested yet**
- CRT sending with a real CRT and watch. The lines, bytes and pauses were compared with the original's own CRT program, but nobody has tried it for real. If you do, please [tell us](https://github.com/GeorgeKiriazes/Datalink-Sync/issues) whether it worked. Flat screens (LCD, OLED, laptops) cannot send.
- The web version with a real watch. A real Pico received everything correctly.

**Which file?** Most people need `Datalink-Sync-1.1.0-Setup.exe`. The `-portable.zip` is the same app without an installer. What you typed in an older version is kept.

**A Pico also needs its firmware**, made by famiclone6502. Download it from [DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter/releases/latest). If your Pico already has it, you're set. The [README](https://github.com/GeorgeKiriazes/Datalink-Sync#readme) has step-by-step instructions.

## 1.0.0
First release of Datalink Sync, an unofficial Windows 11 app for Timex Data Link watches.

**The app**
- Looks and works like the original Timex Data Link 2.1d software: appointments, anniversaries, phone numbers, lists,
  alarms, time zones, WristApps and watch sounds, with the setup wizard and tutorial. No Wine, no .NET installation and no
  administrator rights needed.
- Sends through a Raspberry Pi Pico, which it finds by itself, or an original Notebook Adapter on any COM port.
- Simulated sync: shows everything that would be sent, without an adapter.
- Play Tunes: a melody creator for the Data Link 150 and 150s, limited to what the watch's buzzer and memory can do.
  Imports RTTTL ringtones.
- Supports the Data Link 50, 70, 150 and 150s, Beepwear Pro, Ironman Triathlon and e-BRAIN.

**Also included**
- A printable enclosure with a lid for a bright 3 mm LED or for the Pico's own LED.

**Tested**
- With a real watch: a melody made in Play Tunes was sent through a Pico, and it played.
- The data matches a proven library byte for byte, and a real Pico received all of it correctly.

**Not tested yet**
- The exact speed of tunes on the watch.
- The enclosure has been checked on the computer but not printed, and the LED wiring has not been built.

**Which file?** Most people need `Datalink-Sync-1.0.0-Setup.exe`. The Pico also needs its firmware, by famiclone6502, from
https://github.com/famiclone6502/DIY_Datalink_Adapter/releases/latest. The README has step-by-step instructions.
