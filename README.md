# Datalink Sync

<a href="https://georgekiriazes.github.io/Datalink-Sync/"><img src="docs/images/launch-web.svg" width="420" alt="▶ Launch Web Version: use it in your browser, nothing to install"></a>

An unofficial Windows 11 app for Timex Data Link watches. It sends alarms, appointments, phone numbers, to-do lists,
anniversaries and the time to the watch, through a Raspberry Pi Pico that takes the place of the Timex Notebook Adapter.
If you still have a CRT monitor, it can also send [the original way](#sending-with-a-crt-monitor), with flashing lines.

It looks and works like the original Timex Data Link 2.1d software, needs no Wine or old PC, and adds one thing:
**Play Tunes**, a small melody creator for the watch's buzzer.

![Main window](docs/images/app/main.png)

## Web version
**[Open it in your browser](https://georgekiriazes.github.io/Datalink-Sync/)** if you would rather not install anything. It looks
and works like the Windows app and sends through the same Pico, which needs [its firmware](#2-the-picos-firmware) once.

Use Chrome, Edge, or Firefox 151 or newer on a computer. When you first send, the browser asks which device to use: choose the
Pico and click **Connect**. What you type stays in your browser. Details: [web](web/README.md).

## Install

You need a Windows 11 PC (64-bit), a Raspberry Pi Pico with a USB **data** cable (or a CRT monitor), and the watch.
Without either you can still enter data and see what would be sent, with **Preview** in the Send window.

### 1. The app
1. Open the [latest release](../../releases/latest) and download `Datalink-Sync-…-Setup.exe`. The `-portable.zip` needs no
   installation: unpack it and start `TimexDataLink.exe`.
2. Run it. The app is not signed, so Windows may show "Windows protected your PC": click **More info**, **Run anyway**.

Nothing else is needed. .NET is included, and no administrator rights are required.

### 2. The Pico's firmware
The firmware is made by famiclone6502, in the project [DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter).
If your Pico already has it, skip this step.

1. Open [its latest release](https://github.com/famiclone6502/DIY_Datalink_Adapter/releases/latest) and download the file whose name
   starts with `DIY_Datalink_Pico_` (or `DIY_Datalink_Pico2_` for a Pico 2) and ends in `.uf2`. This app was tested with v1.2.
2. Hold the white **BOOTSEL** button on the Pico while you plug it into the PC, then let go. A drive called `RPI-RP2`
   (or `RP2350`) appears.
3. Copy the `.uf2` file onto that drive. The drive disappears by itself: the Pico is ready. Windows needs no driver.

This replaces whatever was on the Pico. It only has to be done once.
A Pico **W** needs an external LED (GPIO 18, with a resistor to GND), because its own LED is wired differently.
On any Pico, such an LED is also brighter.

### 3. First start
The setup wizard asks which watch you have and finds the adapter by itself. **Test Adapter** checks the connection.

Any adapter that answers like the original works: a Pico, an Arduino with
[DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter), a Pro Micro with adapter firmware, or Timex's own. If it
is not where it was last time, the app asks every COM port, by sending two characters. To prevent that, choose the port in the wizard.

### 4. Send something
1. Open **Time Settings** and choose *Send new time and time zones*. Open **Alarms**, set one, and choose *Send all alarms*.
2. Press MODE on the watch until it shows COMM READY.
3. Click **Send to Watch**, then hold the watch's sensor 1 to 5 cm from the Pico's LED until the watch shows
   COMM DONE, DATA OK. The first nine seconds are a synchronizing signal, so there is time to find the position.

Bright light and flickering lamps can disturb the watch's sensor. Shade it if the watch reports an error.

### Sending with a CRT monitor
Choose **CRT Monitor** under *Send Using*. No Pico is needed, but the monitor must be a real CRT, the kind with a glass tube. Flat
screens draw the whole picture at once instead of line by line, so the watch sees no flashes.

1. Move the app's window to the CRT, and send.
2. After a moment of measuring the monitor, white lines appear. Hold the watch in front of the middle of the screen, 10 to 16
   inches (25 to 40 cm) away, until it beeps steadily. The data follows by itself. Enter stops it.

If the watch does not beep, use **Calibrate** in File, Advanced: it shows the lines until you press Enter, and the up and down arrow
keys change their spacing. Refresh rates from 50 to 170 Hz work; the lines are spaced to match.

The whole screen flickers while sending. **Do not use this if flickering light can cause you seizures.**
The web version can do it too, but a browser's timing is less exact, so it may take more tries.

**Nobody has tried this with a real CRT yet.** If you do, please [tell us](../../issues) whether it worked.

### More WristApps
The app comes with Timex's own WristApps for the Data Link 150 and 150s. The [WristApp Foundry](https://www.panix.com/~mpoly/timex/)
by Michael Polymenakos has more to download, such as Numpad, Txtpad, NoPad and Animator. They are not included here and have not been
tested on a watch with this app.

Unpack the download, copy its `.zap` files into the `WristApps` folder next to the app (normally
`%LOCALAPPDATA%\Programs\Timex Data Link\WristApps`) and start the app again. The web version cannot add WristApps.

### Removing it
Use Windows Settings, Apps. What you typed stays in `%APPDATA%\TimexDataLink`; delete that folder to remove it too.

## Which watches

| Device | COMM READY shows | What can be sent |
|---|---|---|
| Data Link 50, 70 | no number | time, alarms, appointments, anniversaries, phone numbers, lists |
| Data Link 150 | V2.0 | the same, plus WristApps, sounds and tunes |
| Data Link 150s | V2.1 | the same as the 150 |
| Motorola Beepwear Pro | | time, alarms, phone numbers, chimes |
| Timex Ironman Triathlon | | time, alarms, phone numbers, chimes |
| DSI e-BRAIN | | time, phone numbers |

## What has been tested
- The data for every watch is identical, byte for byte, to what the
  [timex_datalink_client](https://github.com/synthead/timex_datalink_client) library produces.
- Sending the time and an alarm through a real Pico: every byte arrived and was echoed back correctly.
- The app finds both a Pico and an Arduino-type Pro Micro by itself, and every byte sent through either was echoed back correctly.
- A melody made in Play Tunes was sent to a real watch, and it played.
- The web version, in Chrome: every byte arrived at a real Pico and was echoed back correctly, with the same data and pauses as
  the Windows app.
- CRT sending was compared with the original software's own CRT program, running in an emulator: the same bytes, lines and pauses.
  On flat screens, the right lines appear, each for exactly one refresh.
- **Not tested:** CRT sending with a real CRT and watch, the web version with a real watch, or in other browsers,
  an original Timex adapter, or an Arduino Uno.

## Play Tunes
![Play Tunes](docs/images/app/play-tunes.png)

For the Data Link 150 and 150s. The watch has 14 tones (C, D, F and G# in several octaves) and plays one at a time.
The melody creator offers exactly those, and shows how much of the watch's memory the tune takes.
Details: [docs/play-tunes.md](docs/play-tunes.md).

## Enclosure
[Shilbo's docking station](https://github.com/Shilbo/Datalink/) is a 3D-printed stand, made for the Data Link 150s, that holds the watch
in front of a Raspberry Pi Pico. It has been printed and tested. The files and instructions are on that page.

## Build it yourself
Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Git](https://git-scm.com), then:

```powershell
git clone https://github.com/GeorgeKiriazes/Datalink-Sync
cd Datalink-Sync
dotnet run --project src/Datalink.App    # start the app
dotnet test                              # run all tests
```

To also test a connected adapter, set `$env:DATALINK_PORT = "COM7"` (your port) and run `dotnet test -m:1`, so that the tests do not
use it at the same time.

| Folder | Contents |
|---|---|
| `src/Datalink.Core` | The watch protocol, tunes and adapter connection. No user interface. |
| `src/Datalink.App` | The Windows app. `Retro.cs` holds the Windows 95 look, the `…Forms.cs` files the windows. |
| `web` | The [web version](web/README.md). It uses the folders above and `assets`. |
| `tests` | Automatic tests for the first two. |
| `enclosure` | An enclosure design that was never printed or tested. |
| `assets` | `timex`: original artwork, sounds and WristApps. `app`: own artwork. |
| `docs` | Tune research and pictures. |
| `tools` | Scripts that take screenshots and make the protocol test data, and a backup of the Pico firmware. |
| `installer` | The installer script. |

A release is made by pushing a tag such as `v1.0.1`; [the workflow](.github/workflows/release.yml) builds, tests and
publishes everything.

## The originals
This project would not exist without these:

| | What it is |
|---|---|
| [Timex Data Link software 2.1d](https://assets.timex.com/html/data_link_software.html) | The original Windows program by Timex and Microsoft that this app recreates. Timex still offers it for download. |
| [Original WristApps](https://assets.timex.com/html/data_link_wristapps.html) | Timex's page of extra programs for the Data Link 150 and 150s. |
| [WristApp Foundry](https://www.panix.com/~mpoly/timex/) | More WristApps, written by Michael Polymenakos. See [how to add them](#more-wristapps). |
| [timex_datalink_client](https://github.com/synthead/timex_datalink_client) | The Ruby library by synthead that documents how to talk to the watches. This app's protocol code is a translation of it. |
| [Timex Notebook Adapter](https://en.wikipedia.org/wiki/Timex_Datalink#Notebook_adapter) | The original adapter from 1997. It plugs into a serial port and sends data with a red LED, for laptops whose screens could not. It should also work with this app, through a COM port, but that has not been tested. |
| [DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter) | The adapter rebuilt with a Raspberry Pi Pico or Arduino, by famiclone6502. This app uses its Pico firmware. |
| [timex_datalink_crt](https://github.com/synthead/timex_datalink_crt) | The Ruby library by synthead that sends with a CRT monitor. The thickness of the lines comes from it. |
| [timex-datalink-arduino](https://github.com/synthead/timex-datalink-arduino) | Another Notebook Adapter replacement, for Arduino, by synthead. |
| [Timex Datalink on Wikipedia](https://en.wikipedia.org/wiki/Timex_Datalink) | The history of the watches. |

## Credits and license
Protocol: [timex_datalink_client](https://github.com/synthead/timex_datalink_client) and
[timex_datalink_crt](https://github.com/synthead/timex_datalink_crt) (MIT). The full text is in
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). The Pico firmware is not part of this project: it comes from
[DIY_Datalink_Adapter](https://github.com/famiclone6502/DIY_Datalink_Adapter), under its own license (BSD-3-Clause).
An unchanged copy is kept in [`tools/pico-firmware-backup`](tools/pico-firmware-backup) in case that page ever disappears.

This project's own code, enclosure and documentation are under the [MIT license](LICENSE.txt). The original artwork, sounds
and WristApps in `assets/timex` are not: they belong to their respective owners. Timex, Data Link and Indiglo are
trademarks of Timex. This project is not connected with Timex or Microsoft.
