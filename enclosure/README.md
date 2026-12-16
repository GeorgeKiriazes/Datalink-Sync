# Enclosure

> **Not tested:** this design was only checked on the computer. It has never been printed, and its LED wiring has never been built.
> For one that has been tested, see [Shilbo's docking station](https://github.com/Shilbo/Datalink/).

For a Raspberry Pi Pico. It snaps together without screws. Print one base and one lid:

| With a separate 3 mm LED (brighter, needs soldering) | With the Pico's own LED (no soldering) |
|---|---|
| ![](../docs/images/enclosure-led.png) | ![](../docs/images/enclosure.png) |
| `lid-for-3mm-led.stl` | `lid.stl` and `light-pipe.stl` |

Both lids fit both bases. Timex recommends 1/4 inch to 2 inches (6 to 50 mm) between the LED and the watch.

| File | Print | Size |
|---|---|---|
| `base-for-pico-with-headers.stl` | once, if your Pico has pin headers soldered on | 58 x 34 x 19 mm |
| `base-slim-for-pico-without-headers.stl` | once, for a bare Pico | 58 x 34 x 10 mm |
| `lid-for-3mm-led.stl` | once, for a separate LED. No light pipe needed | 58 x 34 x 10 mm |
| `lid.stl` | once, for the Pico's own LED: plain lid without text | 58 x 34 x 10 mm |
| `lid-with-text.stl` | only if you want "DATA LINK" engraved; replaces `lid.stl` | 58 x 34 x 10 mm |
| `light-pipe.stl` | once, in clear or natural filament | 7 x 7 x 5 mm |

**Printing:** any FDM printer, 0.4 mm nozzle, 0.2 mm layers (0.12 mm for the light pipe), 3 walls, 15% infill, PLA or
PETG, **no supports**. The files are already turned the right way: the lid lies on its face, so its top comes out as
smooth as your print bed. The opaque parts should be dark, so that light only comes out of the window.

## Assembly with the Pico's own LED
![Section through the light pipe](../docs/images/enclosure-section.png)

Press the Pico onto the four pins with its USB port at the opening. Push the light pipe into the lid from
outside; a small drop of glue keeps it in. Press the lid on until it clicks. To open it, turn a coin in the slot at the
end. Four 8 mm rubber feet fit the recesses underneath.

## Assembly with a 3 mm LED
You need a 3 mm LED (red, clear lens, "high brightness"), a 220 Ω resistor (1/4 W or smaller), two thin wires of about 5 cm,
and heat-shrink tube or tape. The firmware already drives this LED; nothing has to be changed or flashed again.

![Wiring, seen from above](../docs/images/enclosure-led-wiring.png)

1. Unplug the Pico. Work on the side with the USB port and the chips.
2. Shorten both LED legs to about 8 mm, but remember which was the **long** one. The short leg is on the flat side of the rim.
3. Solder the resistor to the **long** leg, and a wire to the other end of the resistor. Solder the second wire to the
   **short** leg. Cover all bare metal, because it lies just above the Pico's components.
4. Solder the resistor's wire to **pin 24 (GP18)** and the other wire to **pin 23 (GND)**. They are the fourth and third
   pins from the end opposite the USB port, on the side away from the BOOTSEL button. With pin headers, solder to the
   tops of the pins.
5. Test before closing: plug the Pico in and press **Test Adapter** or send something. The LED must flicker. If only the
   Pico's own LED does, the legs are probably swapped; that does no harm.
6. Push the LED into the lid from below until its rim rests against the step. Fix it with a drop of glue on the rim.
   Lay the resistor in the recess, with its wire folded back to pin 24 as in the picture, and press the lid on.

![Section through the LED](../docs/images/enclosure-led-section.png)

**Resistor:** 220 Ω gives roughly 5 mA with a red LED, several times more than the 1 kΩ the firmware's author suggests.
Do not go below 100 Ω. Blue and white LEDs need nearly all of the Pico's 3.3 V and may stay dim.
A clear high-brightness LED shines in a narrow beam, so point it straight at the watch's sensor.

## Other notes
**No clear filament?** Leave the light pipe out. The open hole works too.

**Adjusting:** open `datalink-adapter.scad` in [OpenSCAD](https://openscad.org). If parts are too tight or too loose,
change `fit`. `lettering` turns the engraved text on or off. `build.ps1` makes all STL files again.

LED, button and USB positions come from Raspberry Pi's own 3D model of the Pico. The parts were checked on the computer
for collisions and gaps, but have not been printed yet, and the LED wiring has not been built yet. The Pico 2 has the same outline; the position of
its own LED was not checked. A Pico W needs the 3 mm LED lid; its fit was not checked.
