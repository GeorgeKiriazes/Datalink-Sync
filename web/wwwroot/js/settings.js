// Time Settings, WristApps, Watch Sounds and the setup wizard. See SettingsForms.cs.
import { art, el, error, info, Win } from "./ui.js";
import { call, can, facts, model, output, outputName, play, setOutput, stop, store } from "./core.js";
import * as adapter from "./adapter.js";
import { help } from "./misc.js";
import { testScreen } from "./screen.js";

const two = n => String(n).padStart(2, "0");

/** Whether this computer is on daylight saving time now. */
function isDaylight() {
  const now = new Date(), offset = month => new Date(now.getFullYear(), month, 1).getTimezoneOffset();
  return now.getTimezoneOffset() < Math.max(offset(0), offset(6));
}

export function timeSettings() {
  const win = new Win("Time Settings", 459, 450, "Time Settings"), clocks = [], here = facts.localZone;
  win.frame("PC clock", 28, 12, 401, 97);
  win.sunken(44, 36, 265, 25, Intl.DateTimeFormat().resolvedOptions().timeZone);
  win.label("The time comes from this computer's own clock.", 44, 76, 265, 14, "plain");
  addClock(320, 30, () => new Date(), () => false);

  win.frame("Watch settings", 28, 112, 401, 201);
  const read1 = zone(store.Zone1, "Time zone 1:", 133);
  win.line(44, 217, 371);
  const read2 = zone(store.Zone2, "Time zone 2:", 225);

  win.frame("Send Options", 28, 316, 401, 69);
  const send = win.option("&Send new time and time zones", 44, 337, 250, "send", store.SendTime);
  win.option("&Do not send new time and time zones", 44, 360, 250, "send", !store.SendTime);
  win.okCancelHelp(118, 404, () => { Object.assign(store, { Zone1: read1(), Zone2: read2(), SendTime: send.checked }); });

  const refresh = () => clocks.forEach(c => c()), timer = setInterval(refresh, 250);
  win.cleanup.push(() => clearInterval(timer));
  refresh();
  return win.show();

  function addClock(x, y, now, is24) {
    win.label("Time / Date:", x, y - 3, 90);
    const time = win.sunken(x, y + 18, 95, 22), day = win.sunken(x, y + 46, 95, 22);
    clocks.push(() => {
      const t = now(), h = t.getHours();
      time.textContent = `${two(is24() ? h : h % 12 || 12)}: ${two(t.getMinutes())}: ${two(t.getSeconds())}${is24() ? "" : h < 12 ? "  AM" : "  PM"}`;
      day.textContent = `${two(t.getMonth() + 1)} / ${two(t.getDate())} / ${t.getFullYear()}`;
    });
  }

  function zone(z, title, y) {
    win.label(title, 44, y - 4, 120);
    const place = win.combo(45, y + 15, 209, facts.zones.map(t => t.Name), facts.zones.findIndex(t => t.Name === (z.Location || here.Name)));
    const label = win.entry(z.Label || here.Abbreviation, 265, y + 15, 45, 3);
    label.style.textAlign = "center";
    label.oninput = () => label.value = label.value.toUpperCase();
    const daylight = win.check("Currently in daylight savings time", 44, y + 41, 230, z.Location ? z.Daylight : isDaylight());
    const is24 = win.check("Use 24 Hour Format", 44, y + 60, 180, z.Is24Hour);
    place.onchange = () => label.value = facts.zones[place.selectedIndex].Abbreviation;
    addClock(320, y, () => {
      // Shifted so that the usual getHours() and so on give the time at that place.
      const at = new Date(Date.now() + (facts.zones[place.selectedIndex].OffsetMinutes + (daylight.checked ? 60 : 0)) * 60000);
      return new Date(at.getUTCFullYear(), at.getUTCMonth(), at.getUTCDate(), at.getUTCHours(), at.getUTCMinutes(), at.getUTCSeconds());
    }, () => is24.checked);
    return () => ({ Location: place.value, Label: label.value.trim(), Daylight: daylight.checked, Is24Hour: is24.checked });
  }
}

export function wristApps() {
  const apps = facts.wristApps, win = new Win("WristApps", 605, 326, "WristApps");
  let text = store.WristAppText;
  const chosen = win.sunken(14, 22, 209, 23), list = win.list(14, 60, 209, 121, apps.map(a => a.Name));
  const description = win.put(el("div", "sunken label wrap"), 392, 22, 195, 243);
  Object.assign(description.style, { padding: "4px 5px", overflowY: "auto", userSelect: "text" });
  const configure = win.btn("&Input/Configure...", 244, 85, async () => { text = await note(text) ?? text; show(); }, 121);
  win.btn("&WristApp Help...", 244, 53, () => help("WristApps"), 121);

  win.frame("Send Options", 14, 190, 353, 75);
  const send = win.option("&Send Selected WristApp", 30, 211, 209, "send", store.SendWristApp);
  win.option("&Do not send a WristApp", 30, 235, 209, "send", !store.SendWristApp);
  win.okCancelHelp(68, 287, () => { Object.assign(store, { SendWristApp: send.checked && list.selectedIndex >= 0, WristApp: list.value, WristAppText: text }); });

  function show() {
    const app = apps[list.selectedIndex];
    chosen.textContent = app.Name;
    description.textContent = `${app.Name}\n\n${app.Description}\n\nSize: ${call("wristAppSize", store, app.Name, text)} of ${facts.limits.userMemory} bytes`;
    configure.hidden = !app.HasText;
  }
  list.onchange = show;
  list.selectedIndex = Math.max(0, apps.findIndex(a => a.Name === store.WristApp));
  show();
  win.focus = list;
  return win.show();
}

/** The text for the Note WristApp. */
function note(text) {
  const max = facts.limits.wristAppText, win = new Win("Timex Data Link Note", 338, 190, "WristApps");
  win.label("Text to show on the watch:", 16, 14, 250);
  const box = win.area(text, 16, 34, 306, 92), count = win.label("", 16, 130, 306, 14, "plain");
  box.maxLength = max;
  (box.oninput = () => count.textContent = `${box.value.length} of ${max} characters. Leave empty for the standard text.`)();
  win.default(win.btn("&OK", 97, 152, () => win.close(box.value.replace(/\s*\n\s*/g, " ").trim())));
  win.btn("&Cancel", 179, 152, () => win.close());
  win.focus = box;
  return win.show();
}

export function sounds() {
  // Order as in the original's list
  const slots = [["Alarm Beep", "AlarmBeep"], ["Appointment Beep", "AppointmentBeep"], ["Hourly Chime", "HourlyChime"], ["Confirmation", "Confirmation"], ["Button Beep", "ButtonBeep"],
    ["Return To Time", "ReturnToTime"], ["Program Download", "ProgramDownload"], ["Extra", "Extra"], ["Communication Error", "CommunicationError"], ["Communication Done", "CommunicationDone"]];
  const win = new Win("Watch Sounds", 513, 362, "Watch Sounds");
  win.frame("Choose a Sound Theme", 18, 12, 231, 205);
  const name = win.sunken(38, 34, 191, 23), list = win.list(38, 66, 192, 134, facts.themes);
  const from = win.frame("Play sounds from", 264, 12, 229, 205), slot = win.list(288, 36, 183, 135, slots.map(s => s[0]));
  slot.style.background = "var(--face)";
  slot.selectedIndex = 0;
  const playIt = () => play(call("themeSound", list.value, slots[slot.selectedIndex][1], 8));
  const button = win.btn("&Play", 328, 182, playIt, 115);
  slot.ondblclick = playIt;
  list.onchange = () => { name.textContent = list.value; from.caption.textContent = "Play sounds from " + list.value; };
  list.selectedIndex = Math.max(0, facts.themes.indexOf(store.Theme));
  list.onchange();
  list.disabled = slot.disabled = button.disabled = !can().Tunes;

  win.frame("Send Options", 18, 228, 231, 73);
  const send = win.option("&Send Selected Watch Sounds", 34, 250, 209, "send", store.SendSounds);
  win.option("&Do not send Watch Sounds", 34, 274, 209, "send", !store.SendSounds);
  win.frame("Watch Options", 264, 228, 231, 73);
  const chime = win.check("&Enable Hourly Chime", 280, 250, 205, store.HourlyChime), beep = win.check("Enable &Button Beep", 280, 274, 205, store.ButtonBeep);
  win.okCancelHelp(145, 322, () => { Object.assign(store, { Theme: list.value, SendSounds: send.checked, HourlyChime: chime.checked, ButtonBeep: beep.checked }); });
  win.cleanup.push(stop);
  return win.show();
}

// ---- the setup wizard, also opened by File, Advanced ----

export const NoSerial = "This browser cannot reach USB devices. Please open this page in Chrome, Edge or Firefox 151 or newer on a computer.";

/** Asks the user to choose the adapter from the browser's list, unless one is already known. Call it from a click. */
export async function connect() {
  if (!adapter.supported) { await error(NoSerial); return null; }
  try { return await adapter.known() ?? await adapter.choose(); }
  catch (e) { await error("The browser did not give access to the adapter.\n\n" + e.message); return null; }
}

/** A box with pictures to choose from. @param items [value, art, text] */
function picks(win, items, current, choose) {
  const box = win.put(el("div", "sunken picks"), 324, 16, 222, 267);
  const buttons = items.map(([value, picture, text], i) => {
    const b = el("button");
    b.style.top = 2 + 86 * i + "px";
    b.tabIndex = 0;
    b.append(el("span", "", text), picture ? art(picture) : "");
    b.onclick = () => { mark(value); choose(value); };
    box.append(b);
    return b;
  });
  const mark = value => buttons.forEach((b, i) => b.classList.toggle("on", items[i][0] === value));
  mark(current);
  return mark;
}

export function wizard() {
  const first = !store.Device, win = new Win("Timex Data Link Setup Wizard", 564, 365, "Setup");
  let device = store.Device, way = first ? adapter.supported ? "Adapter" : "Monitor" : output(), spacing = store.LineSpacing, at;
  win.line(16, 316, 530);
  win.btn("&Help", 201, 330, () => help("Setup"));
  win.btn("&Cancel", 273, 330, () => win.cancel());
  const back = win.btn("< &Back", 344, 330, () => go(at - 1));
  const next = win.btn("&Next >", 409, 330, () => { if (at === 2 && !device) info("Please click the picture that matches your watch."); else go(at + 1); });
  const finish = win.btn("&Finish", 481, 330, () => { Object.assign(store, { Device: device, LineSpacing: spacing }); setOutput(way); win.close(true); });
  const page = win.put(el("div", "page"), 0, 0);

  const heading = (title, text) => { win.label(title, 16, 18, 278, 24, "bigtitle center"); win.label(text, 17, 55, 288, 84, "wrap"); };
  const pages = [
    () => {
      heading("Welcome to Timex Data Link", "The Timex Data Link Watch comes in several different styles. This page sends data to it with a Timex Notebook Adapter, a Raspberry Pi Pico that takes its place, or a CRT monitor. This wizard will guide you through selecting a watch type and an output type.");
      win.picture("wizard-welcome", 324, 16, true);
    },
    () => {
      heading("Get into COMM MODE", "Before we select the watch type, we must get our watch into COMM MODE.  Press the watch's mode button several times to access COMM MODE.  After a few seconds, the display will switch to COMM READY.");
      win.picture("wizard-comm", 324, 16, true);
    },
    () => {
      heading("Select Device Type", "To select the type of Data Link device you own, click the Communications screen that appears on your device when you put it in COMM Mode.");
      win.label("Current Device:", 17, 122, 200);
      const current = win.sunken(17, 139, 268, 22, device ? facts.models[device].Name : "No Device Selected");
      const choose = m => { device = m; current.textContent = facts.models[m].Name; };
      const mark = picks(win, [["Datalink50_70", "ready-70", "Timex Data\nLink Watch"], ["Datalink150", "ready-150", "Timex Data\nLink 150 Watch"], ["Datalink150s", "ready-150s", "Timex Data\nLink 150s\nWatch"]], device, choose);
      win.btn("&Other Devices...", 380, 287, async () => { const m = await otherDevice(device); if (m) { choose(m); mark(m); } }, 111);
    },
    () => {
      heading("Are you a Road Warrior?", "Any Timex Data Link Watch will work with your PC if you use a Timex Notebook Adapter, or a Raspberry Pi Pico with the DIY_Datalink_Adapter firmware.  Without one, you can use a CRT monitor.");
      const yes = win.option("&Yes, I have an adapter or a Pico", 18, 148, 290, "adapter", way === "Adapter"), no = win.option("N&o, I do not have an adapter", 18, 171, 290, "adapter", way !== "Adapter"), other = way === "Simulated" ? way : "Monitor";
      yes.onchange = no.onchange = () => way = yes.checked ? "Adapter" : other;
      if (!adapter.supported) win.label(NoSerial, 18, 205, 288, 60, "wrap plain");
      win.picture("wizard-adapter", 324, 16, true);
    },
    () => {
      heading("Select Output Type", "To transmit via a CRT monitor, click the monitor on the right. To transmit via the Timex Notebook Adapter or a Pico, click the adapter. A simulated sync only shows what would be sent.");
      const name = win.label("Adapter:", 17, 120, 60), current = win.sunken(17, 136, 268, 22), result = win.label("", 17, 226, 290, 84, "wrap");
      const show = async () => current.textContent = adapter.describe(await adapter.known());
      show();
      const all = win.check("Show all ports (original adapter, Arduino)", 17, 166, 290, adapter.showAllPorts());
      all.onchange = () => { adapter.setShowAllPorts(all.checked); show(); };
      const busy = async work => {
        choose.disabled = test.disabled = true;
        try { await work(); } catch (e) { result.textContent = e.message; } finally { choose.disabled = test.disabled = !adapter.supported; }
      };
      const choose = win.btn("&Choose Adapter...", 17, 192, () => busy(async () => { if (await adapter.choose()) result.textContent = ""; await show(); }), 130);
      const test = win.btn("&Test Adapter", 155, 192, () => busy(async () => {
        const port = await connect();
        await show();
        if (!port) return;
        result.textContent = "Looking for the adapter...";
        await adapter.withAdapter(port, () => result.textContent = "The adapter answered.");
      }), 130);
      if (!adapter.supported) choose.disabled = test.disabled = true;
      const testCrt = win.btn("&Test", 17, 192, async () => {
        try {
          spacing = await testScreen(spacing);
          result.textContent = "Congratulations! You are now ready to enter the world of wireless PC-to-Watch communications.";
        } catch (e) {
          result.textContent = e instanceof adapter.Stopped ? "If the watch did not beep, make sure that it reads COMM READY and try another distance. Then click Test again and change the line spacing with the up and down arrow keys." : e.message;
        }
        testCrt.focus();
      });
      const about = {
        Adapter: adapter.supported ? "" : NoSerial, Simulated: "Nothing is sent. You see what your watch would have received.",
        Monitor: "This needs a real CRT monitor. Flat screens cannot send. A browser's timing is less exact than the Windows app's, so it may take a few tries. Test fills the screen with flashing lines. Do not use it if flickering light can cause you seizures.",
      };
      const choice = v => {
        way = v;
        result.textContent = about[v];
        for (const c of [name, current, all.parentElement, choose, test]) c.hidden = v !== "Adapter";
        testCrt.hidden = v !== "Monitor";
      };
      picks(win, [["Monitor", "output-crt", "CRT\nMonitor"], ["Adapter", "output-adapter", "Notebook\nAdapter or Pico"], ["Simulated", null, "Simulated Sync\n(nothing is sent)"]], way, choice);
      choice(way);
    },
    () => {
      heading("Confirmation", "Your system is configured for the following options:");
      win.label("Watch Type:", 17, 94, 80);
      win.label(facts.models[device].Name, 102, 94, 210);
      win.label("Output Type:", 17, 120, 80);
      win.label(outputName[way], 102, 120, 210);
      win.label("NOTE:  You can change these options at any time through the 'Advanced' dialog (located under the FILE menu) or on the COMM READY dialog just prior to sending.", 17, 200, 290, 60, "wrap");
      win.picture("wizard-welcome", 324, 16, true);
    },
  ];

  function go(to) {
    at = to;
    page.replaceChildren();
    win.into = page;
    pages[at]();
    win.into = win.client;
    back.disabled = at === 0;
    next.disabled = at === pages.length - 1;
    finish.disabled = !next.disabled;
    win.default(next.disabled ? finish : next).focus();
  }
  go(first ? 0 : 2);  // Advanced starts at the device, as in the original
  return win.show();
}

function otherDevice(current) {
  const models = Object.keys(facts.models), win = new Win("Timex Data Link Setup", 353, 133, "Setup");
  win.frame("Select Device", 14, 11, 326, 72, false);
  const box = win.combo(29, 39, 210, models.map(m => facts.models[m].Name), models.indexOf(current ?? model()));
  win.btn("&Device Help", 251, 37, () => help("Your Watch"), 75, 23, false);
  win.default(win.btn("OK", 53, 99, () => win.close(models[box.selectedIndex]), 75, 23, false));
  win.btn("Cancel", 138, 99, () => win.close(), 75, 23, false);
  win.btn("Help", 224, 99, () => help("Setup"), 75, 23, false);
  return win.show();
}
