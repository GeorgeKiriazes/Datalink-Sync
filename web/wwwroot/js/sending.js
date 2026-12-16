// Send to Watch: the COMM READY window, the tutorial and the transmission. See SendForms.cs.
import { ask, error, info, Win } from "./ui.js";
import { call, model, play, save, stop, store } from "./core.js";
import { known, Stopped, withAdapter } from "./adapter.js";
import { connect } from "./settings.js";
import { help } from "./misc.js";

/** The whole sending sequence. @param sample sends one example of everything instead of the user's data */
export async function send(sample) {
  let plan;
  try { plan = call("build", store, sample, false); } catch (e) { return error(e.message); }
  if (plan.empty) return info("No data to send.");
  if (plan.mayOverwriteWristApp && !await ask("The WristApp already in your watch and your sounds together need more memory than the watch has, " +
    "so the WristApp may stop working. You can send it again later with a shorter tune.\n\nSend anyway?")) return;

  if (!await ready()) return;
  save();
  if (store.ShowTutorial && !await tutorial(true)) return;
  if (!await transmit(sample) || !store.UseAdapter || !plan.wristApp) return;
  store.WristAppOnWatch = plan.wristApp;
  save();
}

/** "Timex Data Link Send Data": shows what the watch must display and how the data will be sent. */
function ready() {
  const win = new Win("Timex Data Link Send Data", 276, 250, "Sending Data");
  win.picture({ Datalink150: "ready-150", Datalink150s: "ready-150s" }[model()] ?? "ready-70", 21, 18);
  win.label("This EXACT message must appear on the device before continuing.", 141, 24, 125, 65, "wrap plain");
  win.frame("", 11, 102, 255, 62);
  win.label("Send Using:", 26, 128, 68, 16, "plain");
  const mode = win.combo(95, 125, 161, ["Timex Notebook Adapter", "Simulated Sync (no adapter)"], store.UseAdapter ? 0 : 1);
  mode.style.font = "var(--plain)";
  const show = win.check("Show Tutorial", 18, 180, 200, store.ShowTutorial);
  let busy = false;
  win.default(win.btn("Send", 11, 213, async () => {
    if (busy) return;
    busy = true;
    const adapter = mode.selectedIndex === 0;
    if (!adapter || await connect()) {  // the browser only shows its list of devices right after a click
      Object.assign(store, { UseAdapter: adapter, ShowTutorial: show.checked });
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
  const adapter = store.UseAdapter;
  const win = new Win(adapter ? "Timex Notebook Adapter Transmission" : "Simulated Sync", 352, 176, "Sending Data");
  const status = win.label("", 16, 18, 320, 32, "wrap center"), detail = win.label("", 16, 54, 320, 30, "wrap center plain"), gauge = win.gauge(40, 90, 272, 23);
  const retry = win.btn("&Retry", 47, 134, () => run(), 80), details = win.btn("&Details...", 136, 134, () => packetList(plan), 80), cancel = win.btn("&Cancel", 225, 134, () => win.cancel(), 80);
  let busy = false, stopping = false, done = false, plan = null;

  win.cancel = () => { if (busy) stopping = true; else win.close(done); };  // stays open to show that it stopped
  const leaving = e => { if (busy && adapter) e.preventDefault(); };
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
    try {
      if (adapter) {
        status.textContent = "Looking for the Timex Notebook Adapter...";
        const port = await known() ?? await connect();
        if (!port) throw new Error("Timex Notebook Adapter not found.\nPlease check connection to PC.");
        await withAdapter(port, async link => {
          if (stopping) throw new Stopped();
          plan = call("build", store, sample, true);  // reads the clock, so as late as possible
          await link.send(plan.packets, progress, () => stopping);
        });
      } else {
        plan = call("build", store, sample, false);
        await simulate();
      }
      done = true;
      gauge.set(1, "100%");
      status.textContent = "Transmission completed.";
      detail.textContent = adapter ? "The watch should show COMM DONE, DATA OK.\nIf it shows an error, click Retry." : "Nothing was sent. Click Details to see what your watch would have received.";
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

/** The tutorial, with text and picture side by side. True if it was finished. */
export function tutorial(sending) {
  const sound = (slot, repeats) => () => call("themeSound", "", slot, repeats);
  const pages = [
    ["Setup", "tutorial-adapter", "To send data to a Timex Data Link Watch you need the Timex Notebook Adapter (shown), or a Raspberry Pi Pico that takes its place.\n\nData travels from your PC through the red LED in the adapter directly into the sensor of the watch."],
    ["Setup", "tutorial-connect", "Connect the adapter to your PC.\n\nAn original adapter plugs into a 9 pin serial port, as shown. A Pico plugs into any USB port."],
    ["Get Ready", "tutorial-watch", "Press the watch's MODE button repeatedly to enter into COMM mode. After a couple of seconds, the display will read COMM READY, and you will be ready to send data."],
    ["Position", "tutorial-position", "Position the LED in front of the watch. It should be more than 1/4 inch (7 mm), but no more than 2 inches (5 cm), from the watch sensor."],
    ["Sending Data", "tutorial-progress", "When data transmission begins, the watch will beep periodically to show that data is being received. This steady beeping (click Sample Tone) means the watch is in the right position.", () => call("steadySound")],
    ["Sending Data", "tutorial-error", "If an error occurs, a different tone will sound (click Sample Tone) and an error message will appear on the watch.\n\n- Make sure the watch is positioned properly\n- Send again", sound("CommunicationError", 10)],
    ["Sending Data", "tutorial-done", "When all data has been received, the watch will sound one long beep (click Sample Tone) and display COMM DONE, DATA OK.\n\nPress MODE repeatedly to see the information you have just sent.", sound("CommunicationDone", 32)],
  ];
  if (sending) pages.push(["Ready to Send", "tutorial-position", "Click Finish and the adapter will transmit to your watch.\n\nNOTE: You will have at least 5 to 6 seconds to place the watch in the correct position."]);

  const win = new Win("Timex Data Link Tutorial", 590, 341, "Sending Data");
  win.frame("", 15, 6, 562, 290);
  const title = win.label("", 35, 29, 215, 21, "heading center"), text = win.label("", 35, 55, 222, 235, "wrap body"), picture = win.picture("tutorial-adapter", 277, 31, true);
  let at;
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
    back.disabled = at === 0;
    next.disabled = at === pages.length - 1;
    sample.hidden = !pages[at][3];
    win.default(next.disabled ? finish : next).focus();
  }
  go(0);
  return win.show();
}
