// Send to Watch: the COMM READY window, the tutorial and the transmission. See SendForms.cs.
import { art, ask, el, error, info, Win } from "./ui.js";
import { call, model, output, outputName, play, save, setOutput, stop, store } from "./core.js";
import { known, Stopped, withAdapter } from "./adapter.js";
import { sendOnScreen } from "./screen.js";
import { connect } from "./settings.js";
import { help } from "./misc.js";

/** The whole sending sequence. @param sample sends one example of everything instead of the user's data */
export async function send(sample) {
  let plan;
  try { plan = call("build", store, sample, "Simulated", 0, 60); } catch (e) { return error(e.message); }
  if (plan.empty) return info("No data to send.");
  if (plan.mayOverwriteWristApp && !await ask("The WristApp already in your watch and your sounds together need more memory than the watch has, " +
    "so the WristApp may stop working. You can send it again later with a shorter tune.\n\nSend anyway?")) return;

  if (!await ready()) return;
  save();
  if (store.ShowTutorial && !await tutorial(true)) return;
  if (!await transmit(sample) || output() === "Simulated" || !plan.wristApp) return;
  store.WristAppOnWatch = plan.wristApp;
  save();
}

const CrtWarning = "This needs a real CRT monitor. Flat screens cannot send.\n\nTIMING: every picture must appear at exactly the right moment, and a browser cannot " +
  "always manage that. If the watch reports an error, close other tabs and programs and try again, or use the Windows app, which is more exact.\n\n" +
  "The whole screen will flicker. Do not continue if flickering light can cause you seizures.\n\nContinue?";

const readyArt = () => ({ Datalink150: "ready-150", Datalink150s: "ready-150s" })[model()] ?? "ready-70";

/** "Timex Data Link Send Data": shows what the watch must display and how the data will be sent. */
function ready() {
  const win = new Win("Timex Data Link Send Data", 276, 250, "Sending Data");
  win.picture(readyArt(), 21, 18);
  win.label("This EXACT message must appear on the device before continuing.", 141, 24, 125, 65, "wrap plain");
  win.frame("", 11, 102, 255, 62);
  win.label("Send Using:", 26, 128, 68, 16, "plain");
  const mode = win.combo(95, 125, 161, Object.values(outputName), Object.keys(outputName).indexOf(output()));
  mode.style.font = "var(--plain)";
  const show = win.check("Show Tutorial", 18, 180, 200, store.ShowTutorial);
  let busy = false;
  win.default(win.btn("Send", 11, 213, async () => {
    if (busy) return;
    busy = true;
    const chosen = Object.keys(outputName)[mode.selectedIndex];
    // The browser only shows its list of devices right after a click.
    if (chosen === "Adapter" ? await connect() : chosen === "Monitor" ? await ask(CrtWarning) : true) {
      setOutput(chosen);
      store.ShowTutorial = show.checked;
      win.close(true);
    }
    busy = false;
  }, 75, 23, false));
  win.btn("Cancel", 101, 213, () => win.cancel(), 75, 23, false);
  win.btn("Help", 191, 213, () => help("Sending Data"), 75, 23, false);
  return win.show();
}

/** Sends the data and shows progress. True if everything was sent. */
function transmit(sample) {
  const way = output(), adapter = way === "Adapter", simulated = way === "Simulated";
  const win = new Win(outputName[way] + (simulated ? "" : " Transmission"), 352, 176, "Sending Data");
  const status = win.label("", 16, 18, 320, 32, "wrap center"), detail = win.label("", 16, 54, 320, 30, "wrap center plain"), gauge = win.gauge(40, 90, 272, 23);
  const retry = win.btn("&Retry", 47, 134, () => run(), 80), details = win.btn("&Details...", 136, 134, () => packetList(plan), 80), cancel = win.btn("&Cancel", 225, 134, () => win.cancel(), 80);
  let busy = false, stopping = false, done = false, plan = null;

  win.cancel = () => { if (busy) stopping = true; else win.close(done); };  // stays open to show that it stopped
  const leaving = e => { if (busy && !simulated) e.preventDefault(); };
  addEventListener("beforeunload", leaving);
  win.cleanup.push(() => removeEventListener("beforeunload", leaving));

  function progress(fraction, step) {
    status.textContent = fraction === 0 || step.startsWith("Sync") ? "Synchronizing\nHold the watch in front of the LED" : "Sending data";
    detail.textContent = step;
    gauge.set(fraction, Math.round(fraction * 100) + "%");
  }

  async function simulate() {
    const total = plan.packets.reduce((sum, p) => sum + p.bytes.length, 0);
    let sent = 0;
    for (const p of plan.packets) {
      if (stopping) throw new Stopped();
      progress(sent / total, p.description);
      await new Promise(resolve => setTimeout(resolve, Math.min(150, Math.max(20, 1500 / plan.packets.length))));
      sent += p.bytes.length;
    }
  }

  async function run() {
    busy = true;
    stopping = done = false;
    retry.disabled = details.disabled = true;
    cancel.textContent = "Cancel";
    gauge.set(0, "");
    detail.textContent = "";
    let problem;
    try {
      if (adapter) {
        status.textContent = "Looking for the Timex Notebook Adapter...";
        const port = await known() ?? await connect();
        if (!port) throw new Error("Timex Notebook Adapter not found.\nPlease check connection to PC.");
        await withAdapter(port, async link => {
          if (stopping) throw new Stopped();
          plan = call("build", store, sample, way, 0, 60);  // reads the clock, so as late as possible
          await link.send(plan.packets, progress, () => stopping);
        });
      } else if (way === "Monitor") {
        status.textContent = "Preparing";
        problem = await sendOnScreen((height, rate) => plan = call("build", store, sample, way, height, rate), () => stopping);
      } else {
        plan = call("build", store, sample, way, 0, 60);
        await simulate();
      }
      done = true;
      gauge.set(1, "100%");
      status.textContent = "Transmission completed.";
      detail.textContent = problem ?? (!simulated ? "The watch should show COMM DONE, DATA OK.\nIf it shows an error, click Retry." : "Nothing was sent. Click Details to see what your watch would have received.");
    } catch (e) {
      status.textContent = e instanceof Stopped ? "Transmission aborted." : e.message;
      detail.textContent = e instanceof Stopped ? "" : "Transmission aborted.";
    }
    busy = false;
    retry.disabled = false;
    details.disabled = !plan;
    cancel.textContent = done ? "OK" : "Close";
    cancel.focus();
  }

  win.focus = cancel;
  const result = win.show();
  run();
  return result;
}

/** Every packet with its bytes. */
function packetList({ packets, text }) {
  const win = new Win("Data for the Watch", 600, 420, "Sending Data");
  win.label(`${packets.length} packets, ${packets.reduce((sum, p) => sum + p.bytes.length, 0)} bytes`, 16, 14, 400);
  win.area(text, 16, 34, 568, 336, true).style.font = "var(--fixed)";
  win.btn("&Copy", 216, 382, () => navigator.clipboard.writeText(text).catch(() => error("The browser did not allow copying.")), 80);
  win.default(win.btn("&OK", 304, 382, () => win.close(), 80));
  return win.show();
}

/** The lines on the tutorial's monitor: their heights at the left and right edge of its screen. */
const ScreenLines = [[94, 88], [98, 93], [102, 98], [106, 103], [110, 108], [122, 123], [126, 128], [130, 133], [134, 138], [138, 143]];
function screenLine([left, right]) {
  const line = el("i");
  line.style.top = left + 1 + "px";
  line.style.transform = `skewY(${Math.atan((right - left) / 71)}rad)`;
  return line;
}

/** The tutorial, with text and picture side by side. True if it was finished. */
export function tutorial(sending) {
  const sound = (slot, repeats) => () => call("themeSound", "", slot, repeats);
  const crt = output() === "Monitor", pages = crt ? [
    ["Setup", "tutorial-crt-lines", "Timex Data Link technology transmits data to your watch by flashing lines on your monitor.\n\nThis needs a real CRT monitor, the kind with a glass tube. Flat screens cannot send. Open this page on the CRT.\n\nThe whole screen will flicker. Do not use it if flickering light can cause you seizures."],
    ["Sending Data", "tutorial-crt-watch", "Press the watch's MODE button, repeatedly, to enter COMM MODE.\n\nAfter a couple of seconds, the display will read COMM READY and you will be ready to receive data."],
    ["Sending Data", "tutorial-crt-position", `After clicking ${sending ? "Finish" : "Send"}, hold the watch 10 to 16 inches (25 to 40 centimeters) from the center of the monitor. The watch can be held at any angle, as long as the sensor is pointed toward the screen.`],
    ["Sending Data", "tutorial-crt-position", "Immediately before transmission, a series of static, white lines will appear on the screen. This synchronization pattern helps you position the watch in front of the screen. Steady beeping (click Sample Tone) indicates the watch is in the proper position.", () => call("steadySound")],
    ["Sending Data", "tutorial-crt-position", "Once synchronization is complete, the white lines begin to flash and data transmission begins. The watch will beep periodically, indicating data is being received. If an error occurs, a special tone (click Sample Tone), similar to a European siren, will sound and an error message will be displayed on the watch.", sound("CommunicationError", 10)],
    ["Sending Data", "tutorial-crt-watch", "When all data has been received, the watch will sound one long beep (click Sample Tone) and display COMM DONE." + (sending ? "\n\nClick Finish to send. Press ENTER to abort." : ""), sound("CommunicationDone", 32)],
  ] : [
    ["Setup", "tutorial-adapter", "To send data to a Timex Data Link Watch you need the Timex Notebook Adapter (shown), or a Raspberry Pi Pico that takes its place.\n\nData travels from your PC through the red LED in the adapter directly into the sensor of the watch."],
    ["Setup", "tutorial-connect", "Connect the adapter to your PC.\n\nAn original adapter plugs into a 9 pin serial port, as shown. A Pico plugs into any USB port."],
    ["Get Ready", "tutorial-watch", "Press the watch's MODE button repeatedly to enter into COMM mode. After a couple of seconds, the display will read COMM READY, and you will be ready to send data."],
    ["Position", "tutorial-position", "Position the LED in front of the watch. It should be more than 1/4 inch (7 mm), but no more than 2 inches (5 cm), from the watch sensor."],
    ["Sending Data", "tutorial-progress", "When data transmission begins, the watch will beep periodically to show that data is being received. This steady beeping (click Sample Tone) means the watch is in the right position.", () => call("steadySound")],
    ["Sending Data", "tutorial-error", "If an error occurs, a different tone will sound (click Sample Tone) and an error message will appear on the watch.\n\n- Make sure the watch is positioned properly\n- Send again", sound("CommunicationError", 10)],
    ["Sending Data", "tutorial-done", "When all data has been received, the watch will sound one long beep (click Sample Tone) and display COMM DONE, DATA OK.\n\nPress MODE repeatedly to see the information you have just sent.", sound("CommunicationDone", 32)],
  ];
  if (sending && !crt) pages.push(["Ready to Send", "tutorial-position", "Click Finish and the adapter will transmit to your watch.\n\nNOTE: You will have at least 5 to 6 seconds to place the watch in the correct position."]);

  const win = new Win("Timex Data Link Tutorial", 590, 341, "Sending Data");
  win.frame("", 15, 6, 562, 290);
  const title = win.label("", 35, 29, 215, 21, "heading center"), text = win.label("", 35, 55, 222, 235, "wrap body"), picture = win.picture("tutorial-adapter", 277, 31, true);
  const over = win.put(el("div", "over"), 277, 31);
  let at;
  const flash = setInterval(() => { if (crt && at === 4) for (const line of over.children) line.hidden = Math.random() < 0.5; }, 150);
  win.cleanup.push(() => clearInterval(flash));
  const sample = win.btn("&Sample Tone", 57, 304, () => play(pages[at][3]()), 87, 23, false);
  win.btn("&Cancel", 249, 304, () => win.cancel(), 75, 23, false);
  const back = win.btn("< &Back", 333, 304, () => go(at - 1), 75, 23, false), next = win.btn("&Next >", 408, 304, () => go(at + 1), 75, 23, false);
  const finish = win.btn("&Finish", 492, 304, () => win.close(true), 75, 23, false);
  win.cleanup.push(stop);

  function go(to) {
    stop();
    at = to;
    [title.textContent, , text.textContent] = pages[at];
    picture.src = `art/${pages[at][1]}.png`;
    over.replaceChildren(...!crt ? [] : at === 1 ? [art(readyArt())] : at === 5 ? [art("lcd-done")] : at === 3 || at === 4 ? ScreenLines.map(screenLine) : []);
    back.disabled = at === 0;
    next.disabled = at === pages.length - 1;
    sample.hidden = !pages[at][3];
    win.default(next.disabled ? finish : next).focus();
  }
  go(0);
  return win.show();
}
