// Enclosure for a Raspberry Pi Pico used as a Timex Data Link Notebook Adapter.
// Three printed parts: base, lid and light pipe. They snap together; no screws, no supports.
//
// Open in OpenSCAD and choose a part below, or run build.ps1 to make all STL files.
// All sizes are in millimetres. The origin is the board's corner next to the USB port, on the top side of the board:
// x runs away from the USB port, y across the board, z up. Positions come from Raspberry Pi's own 3D model of the Pico.

stl = ["base", "lid", "pipe", "led-lid"];   // used by build.ps1
part = "assembly";    // "base", "lid", "pipe", "assembly" or "section" (cut open along the LED)
headers = true;       // true: room for soldered pin headers below the board. false: a slimmer case for a bare board
lettering = false;    // true: engrave "DATA LINK" and stripes on the lid. false: a plain lid
fit = 0.15;           // gap between parts that fit together; increase if your printer makes tight parts

// ---- the Pico ----
board = [51, 21, 1];
led = [4.8, 4.8];
led_top = 0.6;
holes = [[2, 4.8], [2, 16.2], [49, 4.8], [49, 16.2]];
usb_y = 10.5;
usb_z = 1.26;

// ---- the case ----
wall = 2.2;
x0 = -3.8; x1 = 54.2;             // outside, along the board
y0 = -6.5; y1 = 27.5;             // outside, across the board
corner = 6;
chamfer = 1.4;
above = 3.8;                      // space above the board
below = headers ? 12 : 3;         // space below the board
lid_thick = 3;
floor_thick = 2;
bottom = -board.z - below - floor_thick;
lip = 1.2;                        // thickness of the lid's two snap tongues
lip_height = 7;                   // long and thin enough to bend 0.35 mm without cracking (about 2 % strain)
snap_z = above - 5.5;
snap_depth = 0.35;
usb_hole = [11.5, 7.5];

$fn = 64;

module outline(inset = 0) {
    translate([x0 + inset, y0 + inset])
        offset(r = corner - inset) offset(delta = -(corner - inset))
            square([x1 - x0 - 2 * inset, y1 - y0 - 2 * inset]);
}

// A slab with the lower or the upper edge chamfered
module slab(z, height, low = false, high = false) {
    hull() {
        translate([0, 0, z + (low ? chamfer : 0)]) linear_extrude(height - (low ? chamfer : 0) - (high ? chamfer : 0)) outline();
        translate([0, 0, z]) linear_extrude(height) outline(chamfer);
        if (!low) translate([0, 0, z]) linear_extrude(0.01) outline();
        if (!high) translate([0, 0, z + height - 0.01]) linear_extrude(0.01) outline();
    }
}

module usb_opening() {
    translate([x0 - 1, usb_y, usb_z]) rotate([90, 0, 90])
        linear_extrude(wall + 1.5) offset(r = 1.5) square([usb_hole.x - 3, usb_hole.y - 3], center = true);
}

// The ridge on each tongue and the groove it clicks into
module snaps(extra = 0) {
    size = (snap_depth + fit + extra) * sqrt(2);
    for (y = [y0 + wall + fit, y1 - wall - fit])
        translate([(x0 + x1) / 2, y, snap_z]) rotate([45, 0, 0]) cube([16 + 2 * extra, size, size], center = true);
}

module base() {
    difference() {
        slab(bottom, above - bottom, low = true);
        translate([0, 0, bottom + floor_thick]) linear_extrude(50) outline(wall);
        usb_opening();
        snaps(extra = 0.2);
        // a slot at the far end to open the case with a coin
        translate([x1 - wall / 2, usb_y, above]) cube([wall + 1, 12, 1.6], center = true);
        // shallow places for 8 mm rubber feet
        for (x = [x0 + 9, x1 - 9], y = [y0 + 8, y1 - 8]) translate([x, y, bottom - 0.01]) cylinder(d = 8.4, h = 0.6);
    }
    for (h = holes) {
        translate([h.x, h.y, bottom + 0.5]) cylinder(d = 3.6, h = -board.z - bottom - 0.5);
        // pins that go through the board's mounting holes, with a slightly pointed end
        translate([h.x, h.y, -board.z - 0.01]) { cylinder(d = 1.8, h = board.z + 0.5); translate([0, 0, board.z + 0.5]) cylinder(d1 = 1.8, d2 = 1, h = 0.6); }
        // a rib from each post to the nearest end wall
        end = h.x < 25 ? x0 + wall / 2 : x1 - wall / 2;
        translate([min(h.x, end), h.y - 0.8, bottom + 0.5]) cube([abs(h.x - end), 1.6, -board.z - bottom - 0.5]);
    }
}

// ---- the lid with its own 3 mm LED ----
// The LED goes in from below. Its rim rests against a step, and the dome sticks out of the lid.
led3 = [45, 16.2];                        // in the corner away from the USB port, next to the two pins it needs
led3_seat = above + lid_thick - 1.6;      // height of the step
led3_base = led3_seat - 1;                // underside of the LED; its rim is 1 mm thick
pin24 = [42.01, 19.39];                   // GP18
pin23 = [44.55, 19.39];                   // GND

module led3_cutout() {
    translate([led3.x, led3.y, above - 1]) cylinder(d = 3 + 2 * fit, h = 10);
    translate([led3.x, led3.y, above - 1]) cylinder(d = 3.8 + 2 * fit + 0.1, h = led3_seat - above + 1);
    // a small chamfer, so that a squashed first layer does not narrow the hole
    translate([led3.x, led3.y, above + lid_thick - 0.4]) cylinder(d1 = 3 + 2 * fit, d2 = 4.1 + 2 * fit, h = 0.41);
    // recess for the resistor and the wires
    translate([27, 12.5, above - 0.01]) cube([14.3, 9, 1.2]);
}

// The LED, resistor and wires, to check the fit
module led3_parts() {
    module wire(points, d = 0.8) for (i = [0:len(points) - 2]) hull() for (p = [points[i], points[i + 1]]) translate(p) sphere(d = d, $fn = 12);
    color("red") translate([led3.x, led3.y, led3_base]) { cylinder(d = 3.8, h = 1); cylinder(d = 3, h = 3.8); translate([0, 0, 3.8]) sphere(d = 3); }
    a = [led3.x - 1.27, led3.y]; k = [led3.x + 1.27, led3.y]; z = 2.3;
    color("silver") { wire([[a.x, a.y, led3_base], [a.x, a.y, z], [39.5, a.y, 3.2]], 0.5); wire([[k.x, k.y, led3_base], [k.x, k.y, z]], 0.5); }
    color("tan") translate([33.2, a.y, 3.2]) rotate([0, 90, 0]) cylinder(d = 2.4, h = 6.3);
    color("orange") wire([[33.2, a.y, 3.2], [31.5, a.y, 3.2], [31.5, pin24.y, 3], [pin24.x - 1, pin24.y, 2.4], [pin24.x, pin24.y, 0.4]]);
    color("black") wire([[k.x, k.y, z], [pin23.x, pin23.y, 2], [pin23.x, pin23.y, 0.4]]);
}

module lid(own_led = false) {
    difference() {
        union() {
            slab(above, lid_thick, high = true);
            // inside each long wall: a springy tongue in the middle and two short guides
            for (y = [y0 + wall + fit, y1 - wall - fit - lip]) {
                translate([(x0 + x1) / 2 - 10, y, above - lip_height]) cube([20, lip, lip_height + 0.01]);
                for (x = [x0 + corner, x1 - corner - 9]) translate([x, y, above - 3]) cube([9, lip, 3.01]);
            }
            intersection() {
                snaps();
                translate([x0, y0 + wall - 1, -20]) cube([100, y1 - y0 - 2 * wall + 2, 60]);
            }
            // pegs that hold the board down; the corner next to the LED has no room for one
            for (i = [1, 2, 3]) translate([holes[i].x, holes[i].y, 0.1]) cylinder(d = 3.2, h = above);
        }
        for (i = [1, 2, 3]) translate([holes[i].x, holes[i].y, 0]) cylinder(d = 2.3, h = 1.6);
        usb_opening();
        // room for the taller debug connector of a Pico H
        translate([43, 6, above - 0.01]) cube([8.8, own_led ? 7.4 : 9, 1.2]);
        if (own_led) led3_cutout();
        else {
            // funnel, seat for the lens, and the hole for the light pipe
            translate([led.x, led.y, above + lid_thick - 1]) cylinder(d1 = 7, d2 = 12.4, h = 1.01);
            translate([led.x, led.y, above + lid_thick - 2]) cylinder(d = 7, h = 2);
            translate([led.x, led.y, above - 1]) cylinder(d = 3 + 2 * fit, h = 5);
        }
        // optional lettering and the stripes of the Data Link watches
        if (lettering && !own_led) translate([33, usb_y, above + lid_thick - 0.5]) linear_extrude(1) text("DATA LINK", size = 5, font = "Liberation Sans:style=Bold", halign = "center", valign = "center");
        if (lettering && !own_led) for (dy = [-6.6, -5, 5, 6.6]) translate([15.5, usb_y + dy - 0.3, above + lid_thick - 0.4]) cube([35, 0.6, 1]);
    }
}

// Print in clear or natural filament. Push it in from outside; a drop of glue keeps it there.
module pipe() {
    translate([led.x, led.y, 0]) {
        translate([0, 0, above + lid_thick - 2]) cylinder(d = 7 - 2 * fit, h = 1);
        translate([0, 0, led_top + 0.4]) cylinder(d = 2.8, h = above + lid_thick - 2 - led_top - 0.4 + 0.01);
    }
}

// A simple model of the board, to check the fit
module pico() {
    color("green") difference() {
        translate([0, 0, -board.z]) cube(board);
        for (h = holes) translate([h.x, h.y, -2]) cylinder(d = 2.1, h = 4);
    }
    color("silver") translate([-1.3, usb_y - 4, -0.2]) cube([5.6, 8, 2.93]);     // USB
    color("white") translate([12 - 1.6, 7 - 2.12, 0]) cube([3.2, 4.25, 2.5]);      // BOOTSEL
    color("red") translate([led.x - 0.4, led.y - 0.8, 0]) cube([0.8, 1.6, led_top]);
    if (headers) color("dimgray") for (y = [1.61, 19.39]) {
        translate([0.1, y - 1.27, -board.z - 2.54]) cube([50.8, 2.54, 2.54]);
        for (i = [0:19]) translate([1.37 + 2.54 * i, y, -board.z - 8.6]) cylinder(d = 0.7, h = 8, $fn = 8);
    }
}

// Each part is turned the way it should be printed.
if (part == "base") translate([-x0, -y0, -bottom]) base();
if (part == "lid") translate([-x0, y1, above + lid_thick]) rotate([180, 0, 0]) lid();
if (part == "pipe") translate([-led.x, led.y, above + lid_thick - 1]) rotate([180, 0, 0]) pipe();
if (part == "led-lid") translate([-x0, y1, above + lid_thick]) rotate([180, 0, 0]) lid(own_led = true);
if (part == "led-assembly") { color("#333") base(); color("#444") lid(own_led = true); led3_parts(); pico(); }
if (part == "led-section") difference() {
    union() { color("#555") base(); color("#888") lid(own_led = true); led3_parts(); pico(); }
    translate([-50, -50, -50]) cube([200, 50 + led3.y, 100]);
}
if (part == "wiring") {
    pico(); led3_parts();
    for (i = [0:19], y = [1.61, 19.39]) color("gold") translate([1.37 + 2.54 * i, y, 0]) cylinder(d = 1.5, h = 0.1);
    color("black") linear_extrude(0.1) {
        translate([-3, usb_y]) rotate(90) text("USB", size = 2.4, halign = "center");
        translate([pin24.x - 1, 23]) text("pin 24 (GP18)", size = 2.2, halign = "right");
        translate([pin23.x + 1, 23]) text("pin 23 (GND)", size = 2.2);
        translate([pin24.x, 21.3]) square([0.3, 3], center = false);
        translate([pin23.x, 21.3]) square([0.3, 3], center = false);
    }
    color("white") translate([0, 0, 1.2]) linear_extrude(0.1) {
        translate([42.6, 10.6]) text("long leg", size = 1.8, halign = "right");
        translate([43.4, 6.6]) text("short leg", size = 1.8, halign = "right");
        translate([43.5, 11.4]) rotate(90) square([3, 0.25]);
        translate([46.4, 7.3]) rotate(90) square([7, 0.25]);
        translate([44, 7.3]) square([2.4, 0.25]);
        translate([43, 11.4]) square([0.5, 0.25]);
        translate([29.5, 13.4]) text("resistor", size = 1.8, halign = "right");
    }
}
if (part == "led-clash") union() {                                                          // must be empty
    intersection() { union() { base(); lid(own_led = true); } pico(); }
    intersection() { union() { base(); lid(own_led = true); } led3_parts(); }
    intersection() { base(); lid(own_led = true); }
    // leave 1.2 mm for the components on the board
    intersection() { led3_parts(); translate([14, 3, -1]) cube([32, 15, 2.2]); }
}
if (part == "assembly") { color("#333") base(); color("#444") lid(); color("white", 0.6) pipe(); pico(); }
if (part == "section") difference() {
    union() { color("#555") base(); color("#888") lid(); color("cyan") pipe(); pico(); }
    translate([-50, -50, -50]) cube([200, 50 + led.y, 100]);
}
if (part == "clash") intersection() { union() { base(); lid(); pipe(); } pico(); }        // must be empty
if (part == "clash-parts") union() { intersection() { base(); lid(); } intersection() { lid(); pipe(); } intersection() { base(); pipe(); } }
