# Release notes

## Not released yet
- **CRT monitor:** sends with flashing lines on a real CRT, as the original software did, with its screens, tutorial and
  pictures. The lines adapt to the monitor's refresh rate, and Test in the setup wizard helps to find a good position. Not tested
  with a real CRT yet. The web version has it too, with less exact timing.

## Web version
The app as a web page, with nothing to install: https://georgekiriazes.github.io/Datalink-Sync/. It sends through the same Pico and
needs Chrome, Edge, or Firefox 151 or newer on a computer. The Windows app is unchanged.

The Pico firmware is no longer copied here. Get it from its own project, which always has the newest version:
https://github.com/famiclone6502/DIY_Datalink_Adapter/releases/latest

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
