// The main window. Everything sits at the Windows app's pixel positions. See MainForm.cs.
import { art, clamp, el, error, onHelp, Win } from "./ui.js";
import { call, can, save, start, store } from "./core.js";
import { alarms, anniversaries, appointments, lists, phones } from "./editors.js";
import { sounds, timeSettings, wizard, wristApps } from "./settings.js";
import { tunes } from "./tunes.js";
import { send, tutorial } from "./sending.js";
import { about, contact, help, importFile, openBackup, print, reset, saveBackup } from "./misc.js";

const Width = 702, Height = 536;  // of the largest window, Play Tunes

/** Windows keep their pixel layout and are shown larger on large screens, in half steps so that they stay sharp. */
function fit() {
  const room = Math.min(innerWidth / Width, innerHeight / Height), ratio = devicePixelRatio;
  const zoom = room >= 1 ? Math.max(1, Math.floor(clamp(room, 1, 3) * ratio * 2) / 2 / ratio) : Math.max(0.4, Math.min(1, innerWidth / Width));
  document.documentElement.style.setProperty("--zoom", zoom);
  document.documentElement.style.setProperty("--pictures", Number.isInteger(zoom * ratio) ? "pixelated" : "auto");
}

/** Phones lay the page out so wide that the largest window fits, also when held sideways, and scale it to the screen. */
let width;
function fitPhone() {
  if (innerWidth === width) return;  // only the height changed, by the keyboard or the browser's toolbar
  document.querySelector("meta[name=viewport]").content = `width=${Math.ceil(Math.max(Width + 16, (Height + 16) * innerWidth / innerHeight))}`;
  width = innerWidth;
}

function mainWindow() {
  const win = new Win("Timex Data Link", 636, 382);
  win.closeButton.remove();
  const open = async form => {
    try { if (await form()) save(); } catch (e) { await error("Something went wrong:\n\n" + e.message); }
    showCounts();
  };
  win.menus([
    ["&File", ["&Send Sample Data", () => open(() => send(true))], ["&Import...", () => open(importFile)], ["&Print...", () => open(print)], null,
      ["&Open Backup...", () => open(openBackup)], ["Save &Backup...", saveBackup], null, ["&Advanced...", () => open(wizard)], ["&Reset...", () => open(reset)]],
    // Microsoft Schedule+ 1.0 no longer exists, so these are greyed out, as in the original without it.
    ["&Options", ["Get &Appts from Microsoft Schedule+ 1.0", null], ["Get &Tasks from Microsoft Schedule+ 1.0", null], ["Get &Schedule+ 1.0 Data on Every Send", null]],
    ["&Help", ["Timex Data Link &Software Help", () => help("Overview")], ["Timex Data Link &Watch Help...", () => help("Your Watch")], ["Timex Data &Link WristApp Help...", () => help("WristApps")],
      ["&Play Tunes Help...", () => help("Play Tunes")], null, ["&Tutorial on Sending Data", () => tutorial(false)], ["&Contact Information", contact], ["&About Timex Data Link...", about]],
  ]);

  // The etched frame, with gaps for the logo and the Send button
  for (const [x, y, w, h] of [[24, 27, 226, 2], [388, 27, 220, 2], [24, 345, 372, 2], [589, 345, 20, 2], [24, 27, 2, 320], [607, 27, 2, 320]]) {
    const line = win.put(el("div"), x, y, w, h);
    line.style.background = `linear-gradient(to ${h === 2 ? "bottom" : "right"}, #808080 50%, #fff 50%)`;
  }
  win.picture("logo-timex", 258, 13);
  win.picture("logo-datalink", 207, 40);
  win.put(watchFace(), 259, 98, 119, 172);

  const big = (text, picture, x, y, form) => win.pictureButton(text, picture, x, y, 201, 43, () => open(form));
  const buttons = {
    appointments: big("A&ppointments", "icon-appointments", 39, 84, appointments),
    anniversaries: big("Anni&versaries", "icon-anniversaries", 39, 130, anniversaries),
    phones: big("Phone &Numbers", "icon-phone", 39, 176, phones),
    lists: big("Make a &List", "icon-list", 39, 222, lists),
    time: big("T&ime Settings", "icon-time", 390, 84, timeSettings),
    alarms: big("Ala&rms", "icon-alarms", 390, 130, alarms),
    wristApps: big("&WristApps", "icon-wristapps", 390, 176, wristApps),
    sounds: big("Watch So&unds", "icon-sounds", 390, 222, sounds),
    tunes: big("Play &Tunes", "icon-tunes", 390, 268, tunes),
  };
  const memory = win.gauge(40, 279, 199, 23), device = win.label("", 40, 304, 340);
  win.pictureButton("&Send to Watch", "icon-send", 404, 324, 177, 43, () => open(() => send(false)), true);

  function showCounts() {
    const has = can(), n = call("status", store);
    const set = (name, supported, count) => { buttons[name].disabled = !supported; buttons[name].setCount(`(${count})`); };
    set("appointments", has.Appointments, n.appointments);
    set("anniversaries", has.Anniversaries, n.anniversaries);
    set("phones", true, n.phones);
    set("lists", has.Lists, n.lists);
    set("time", true, store.SendTime ? 1 : 0);
    set("alarms", has.Alarms > 0, n.alarms);
    set("wristApps", has.WristApps, store.SendWristApp && has.WristApps ? 1 : 0);
    set("sounds", has.SoundOptions, store.SendSounds && has.SoundOptions ? 1 : 0);
    set("tunes", has.Tunes, store.SendTune && has.Tunes ? 1 : 0);
    memory.set(n.memory, Math.ceil(n.memory * 100) + "%");
    device.textContent = has.Name;
  }
  showCounts();
  document.addEventListener("keydown", e => { if (e.key === "F1" && !e.defaultPrevented) { e.preventDefault(); help("Overview"); } });
  return { element: win.element, setup: () => open(wizard) };
}

/** The watch in the middle of the window, showing the live date and time. */
function watchFace() {
  const face = el("div");
  face.append(art("watch"));
  const line = y => {
    const digits = el("div");
    digits.style.cssText = `position:absolute;right:${119 - 32 - 54}px;top:${y}px;display:flex;align-items:flex-start`;  // lines up on the right
    face.append(digits);
    let shown;
    return text => {
      if (text === shown) return;
      shown = text;
      digits.replaceChildren(...[...text].map(c => art("lcd-" + ({ "-": "dash", ":": "colon", ".": "dot" }[c] ?? c))));
    };
  };
  const day = line(69), time = line(85), two = n => String(n).padStart(2, "0");
  const show = () => {
    const t = new Date();
    day(`${two(t.getMonth() + 1)}-${two(t.getDate())}-${two(t.getFullYear() % 100)}`);
    time(`${t.getHours() % 12 || 12}:${two(t.getMinutes())}.${two(t.getSeconds())}`);
  };
  show();
  setInterval(show, 200);
  return face;
}

fitPhone();
fit();
addEventListener("resize", () => { fitPhone(); fit(); });
onHelp(help);
const desktop = document.getElementById("desktop");
try {
  await start();
  const main = mainWindow();
  desktop.replaceChildren(main.element);
  if (!store.Device) main.setup();
} catch (e) {
  console.error(e);
  desktop.replaceChildren();
  await error("The page could not start. Please use a current version of Chrome, Edge or Firefox.\n\n" + e.message);
}
