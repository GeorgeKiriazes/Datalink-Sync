// Sends with the flashing lines of a CRT monitor, like ScreenLink.cs. The lines come from the shared ScreenFrames.cs, and
// the screens and their texts are those of the original's CRT program.
import { el } from "./ui.js";
import { call } from "./core.js";
import { Stopped } from "./adapter.js";

const CalibrationSeconds = 2;
const Touch = matchMedia("(pointer: coarse)").matches;  // no keyboard: a tap works like Enter

/** The browser shows each drawing on the next refresh, if the page is not too late. Gives the time of that refresh. */
const nextFrame = () => new Promise(requestAnimationFrame);

/**
 * Sends the data. Call it right after a click, or the browser will not allow the full screen. It then uses the page instead.
 * @param prepare called after the calibration with the height in pixels and the refresh rate; gives { frames, lineHeight }
 * @returns what went wrong with the timing, or nothing
 */
export const sendOnScreen = (prepare, stopping) => withScreen(stopping, async screen => {
  const { frames, lineHeight } = prepare(screen.height, screen.rate), times = [];
  let percent, text;
  for (const [i, lines] of frames.entries()) {
    const now = Math.floor(i * 100 / frames.length);
    // The text changes only in the pauses between packets, where a late refresh does no harm.
    if (now !== percent && (i === 0 || !lines.length && !frames[i - 1].length)) text = ["Timex Data Link Transmission", Touch ? "Tap the screen to abort" : "Press <ENTER> to abort", `${percent = now}% Sent`];
    times.push(await nextFrame());
    if (screen.keys.includes("Enter")) throw new Stopped();
    screen.draw(lines, lineHeight, text);
  }
  times.push(await nextFrame());
  screen.draw([], 0);
  times.push(await nextFrame());
  if (!screen.full) return "The browser did not allow the full screen,\nso a watch could not have read the lines.";
  // Each drawing is shown one refresh after the time noted with it. Only pictures with lines must not stay too long.
  const late = frames.reduce((sum, lines, i) => sum + (lines.length ? Math.max(0, Math.round((times[i + 1] - times[i]) * screen.rate / 1000) - 1) : 0), 0);
  if (late) return `The screen was late ${late} time${late === 1 ? "" : "s"}. If the watch shows an error,\nclick Retry, or use the Windows app.`;
});

/** Shows the synchronizing signal until Enter is pressed. @returns the line spacing chosen with the arrow keys, in percent */
export const testScreen = adjust => withScreen(() => false, async screen => {
  for (;;) {
    const { frames, lineHeight, limit } = call("syncLines", screen.height, screen.rate, adjust);
    const text = ["Timex Data Link Synchronization", Touch ? "Tap the screen when the watch beeps" : "Press <ENTER> when the watch beeps, <ESC> to cancel, <UP/DOWN> to adjust", `${Math.round(screen.rate)} Hz ${adjust < 0 ? "" : "+"}${adjust}%`];
    for (const before = adjust; before === adjust;) {
      for (const lines of frames) {
        await nextFrame();
        screen.draw(lines, lineHeight, text);
      }
      for (const key of screen.keys.splice(0)) {
        if (key === "Enter") return adjust;
        adjust = Math.max(-limit, Math.min(limit, adjust + (key === "ArrowUp" ? 1 : key === "ArrowDown" ? -1 : 0)));
      }
    }
  }
});

/** Fills the screen, or the page where there is no full screen (iPhones), measures how often it refreshes, and does the work. Esc or leaving the full screen stops it. */
async function withScreen(stopping, work) {
  const dialog = el("dialog", "screen"), canvas = el("canvas"), keys = [];
  dialog.append(canvas);
  document.body.append(dialog);
  dialog.addEventListener("cancel", e => e.preventDefault());
  let closed = false;
  const changed = () => { if (!document.fullscreenElement) closed = true; };
  const pressed = e => { e.preventDefault(); e.stopPropagation(); if (!e.repeat) keys.push(e.key); if (e.key === "Escape") closed = true; };
  dialog.addEventListener("pointerdown", e => { if (e.pointerType === "touch") keys.push("Enter"); });
  addEventListener("keydown", pressed, true);
  try {
    dialog.showModal();
    let full = true;
    try { await canvas.requestFullscreen({ navigationUI: "hide" }); } catch { full = false; }
    if (full) document.addEventListener("fullscreenchange", changed);
    await nextFrame(); await nextFrame();
    const size = canvas.getBoundingClientRect();
    canvas.width = Math.round(size.width * devicePixelRatio);  // real pixels, whatever the page's zoom
    canvas.height = Math.round(size.height * devicePixelRatio);
    const g = canvas.getContext("2d", { alpha: false }), { width, height } = canvas;

    /** @param text title, keys and a note on the right; left out if the lines begin too high */
    function draw(lines, lineHeight, text) {
      if (closed || stopping()) throw new Stopped();
      g.fillStyle = "#000";
      g.fillRect(0, 0, width, height);
      g.fillStyle = "#fff";
      for (const y of lines) g.fillRect(0, y, width, lineHeight);
      if (!text || screen.first < height * 0.07) return;
      const unit = Math.min(width, height * 4 / 3) / 1280;  // the text is as wide as on a screen of the usual shape
      g.font = `bold ${27 * unit}px Consolas, monospace`;
      g.textAlign = "center";
      g.fillText(text[0], width / 2, 25 * unit);
      g.fillText(text[1], width / 2, 57 * unit);
      g.textAlign = "right";
      g.fillText(text[2] ?? "", width / 2 + 624 * unit, 25 * unit);
    }

    const screen = { full, height, keys, draw, rate: 60, first: height }, intervals = [], start = performance.now();
    for (let last = 0; performance.now() - start < CalibrationSeconds * 1000;) {
      draw([], 0, ["Timex Data Link Auto Calibration", "Please wait while the monitor is calibrated"]);
      const now = await nextFrame();
      if (last > start + 300) intervals.push(now - last);  // the first moments are uneven
      last = now;
    }
    // Some refreshes may have been missed, so they are counted with the help of the usual interval.
    const usual = intervals.toSorted((a, b) => a - b)[intervals.length >> 1], total = list => list.reduce((sum, t) => sum + t, 0);
    if (usual) screen.rate = 1000 * total(intervals.map(t => Math.round(t / usual))) / total(intervals);
    if (!full && (screen.rate < 50 || screen.rate > 170)) screen.rate = 60;  // only shown, such as on a phone saving power
    screen.first = call("syncLines", height, screen.rate, 0).frames[0][0];
    keys.length = 0;
    return await work(screen);
  } finally {
    removeEventListener("keydown", pressed, true);
    document.removeEventListener("fullscreenchange", changed);
    if (document.fullscreenElement) await document.exitFullscreen().catch(() => {});
    dialog.close();
    dialog.remove();
  }
}
