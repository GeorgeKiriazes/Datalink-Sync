// Play Tunes: a small melody creator that offers only what the watch can do. See TunesForm.cs.
import { ask, clamp, el, error, Win } from "./ui.js";
import { call, facts, play, stop, store } from "./core.js";

const Rest = 0xf, Usage = "Click to add a note; drag right to make it longer. Drag a note to move it. Right-click to remove it. Click a key to hear it.";

// A tune is saved as hex, one byte for each note: the tone's code, then its length in steps.
const toNotes = hex => (hex.match(/../g) ?? []).map(b => ({ code: parseInt(b[0], 16), steps: parseInt(b[1], 16) }));
const toHex = notes => notes.map(n => n.code.toString(16) + n.steps.toString(16)).join("").toUpperCase();

export function tunes() {
  const win = new Win("Play Tunes", 696, 512, "Play Tunes");
  const all = (store.Tunes ?? facts.starterTunes).map(t => ({ ...t }));
  let current = -1;

  win.frame("Melody", 16, 10, 664, 268);
  const roll = new Roll(640), info = win.label(Usage, 28, 256, 640, 14, "plain");
  win.put(roll.element, 28, 30);

  win.frame("Choose a Tune", 16, 284, 216, 178);
  const name = win.entry("", 28, 304, 192, 24), list = win.list(28, 330, 192, 92, all.map(t => t.Name));
  win.btn("&New", 28, 428, () => { add("New Tune", ""); name.focus(); name.select(); }, 60, 23);
  win.btn("De&lete", 92, 428, async () => {
    if (roll.notes.length && !await ask(`Delete the tune "${name.value}"?`)) return;
    all.splice(current, 1);
    list.remove(current);
    if (all.length) select(Math.min(current, all.length - 1)); else add("New Tune", "");
  }, 60, 23);
  win.btn("I&mport...", 156, 428, async () => {
    const tune = await ringtone();
    if (!tune) return;
    add(tune.name || "Ringtone", tune.notes);
    info.textContent = `Imported. On average the notes are ${tune.error.toFixed(1)} semitones off, as the watch only has C, D, F and G#.`;
  }, 64, 23);

  win.frame("Notes", 244, 284, 196, 92);
  win.label("Note length:", 256, 308, 80);
  const length = win.spin(338, 303, 46, 2, 1, 15);
  length.changed = () => roll.newLength = length.value;
  win.label("steps", 390, 308, 44);
  win.btn("&Play", 256, 338, () => { if (roll.notes.length) { play(call("tuneSound", toHex(roll.notes))); roll.startCursor(); } }, 82);
  win.btn("S&top", 346, 338, stopPlaying, 82);

  win.frame("Memory for Sounds", 244, 384, 196, 78);
  const memory = win.gauge(256, 404, 172, 23), memoryText = win.label("", 256, 432, 180, 26, "wrap plain");

  win.frame("Use This Tune For", 452, 284, 228, 92);
  const slots = [["&Alarms", "AlarmBeep"], ["Appoint&ments", "AppointmentBeep"], ["Hourly C&hime", "HourlyChime"], ["Data Recei&ved", "CommunicationDone"]].map(([text, slot], i) => {
    const box = win.check(text, 464 + 104 * (i >> 1), 304 + 20 * (i % 2), i < 2 ? 103 : 110, store.Tunes ? store.TuneSlots.includes(slot) : i === 0);
    box.value = slot;
    box.onchange = showMemory;
    return box;
  });
  win.label("Repeat", 464, 350, 46);
  const repeat = win.spin(512, 345, 46, store.TuneRepeat, 1, 99);
  win.label("times", 564, 350, 60);

  win.frame("Send Options", 452, 384, 228, 78);
  const send = win.option("&Send Selected Tune", 464, 404, 200, "send", store.SendTune);
  win.option("&Do not send a Tune", 464, 428, 200, "send", !store.SendTune);

  const chosen = () => slots.filter(s => s.checked).map(s => s.value);
  const space = () => call("tuneMemory", store, toHex(roll.notes), chosen(), repeat.value);

  win.okCancelHelp(234, 476, async () => {
    if (send.checked) {
      const { used, room } = space(), shared = room < facts.limits.sounds;
      const problem = !roll.notes.length ? "The tune has no notes." : !chosen().length ? "Choose what the tune should be used for."
        : used > room ? `The tune is too long: the sounds need ${used} bytes and there is room for ${room}.\n\nRemove some notes${shared ? ", or choose a smaller WristApp" : ""}.` : null;
      if (problem) { await error(problem); return false; }
    }
    const names = all.map(t => t.Name), same = names.find((n, i) => !n.trim() || names.indexOf(n) !== i);
    if (same !== undefined) { await error(same.trim() ? `Two tunes are called "${same}". Please rename one.` : "Please give every tune a name."); return false; }
    Object.assign(store, { Tunes: all, Tune: name.value, SendTune: send.checked, TuneRepeat: repeat.value, TuneSlots: chosen() });
  });

  roll.changed = () => { all[current].Notes = toHex(roll.notes); showMemory(); };
  roll.hint = text => info.textContent = text;
  name.oninput = () => { all[current].Name = list.options[current].text = name.value; };
  list.onchange = () => select(list.selectedIndex);
  win.cleanup.push(stopPlaying);
  if (all.length) select(Math.max(0, all.findIndex(t => t.Name === store.Tune))); else add("New Tune", "");
  win.focus = roll.element;
  return win.show();

  function stopPlaying() { stop(); roll.stopCursor(); }

  function select(index) {
    if (index < 0) return;
    stopPlaying();
    current = list.selectedIndex = index;
    name.value = all[index].Name;
    roll.load(toNotes(all[index].Notes));
    showMemory();
  }

  function add(wanted, notes) {
    let unique = wanted;
    for (let n = 2; all.some(t => t.Name === unique); n++) unique = `${wanted} ${n}`;
    all.push({ Name: unique, Notes: notes });
    list.add(new Option(unique));
    select(all.length - 1);
  }

  function showMemory() {
    const { used, room } = space(), { sounds, userMemory, stepMs } = facts.limits, seconds = roll.notes.reduce((sum, n) => sum + n.steps, 0) * stepMs / 1000;
    memory.set(used / room, Math.ceil(100 * used / room) + "%");
    memoryText.textContent = `${used} of ${room} bytes${room < sounds ? ` (WristApp: ${userMemory - room})` : ""}\n${roll.notes.filter(n => n.code !== Rest).length} notes, ${seconds.toFixed(1)} seconds`;
  }
}

/** Imports a ringtone in the RTTTL text format that old phones used; many are found on the web. */
function ringtone() {
  const win = new Win("Import Ringtone", 420, 210, "Play Tunes");
  win.label("Paste a ringtone in RTTTL format, for example:", 16, 14, 380);
  win.label("Charge:d=8,o=5,b=160:c,f,a,4c6,a,2c6", 16, 32, 380, 14, "plain").style.userSelect = "text";
  const box = win.area("", 16, 52, 388, 80);
  box.style.font = "var(--plain)";
  win.label("The watch only has the notes C, D, F and G#. The tune is moved to the key that fits best, and other notes become the nearest one.", 16, 138, 388, 28, "wrap plain");
  win.default(win.btn("&OK", 137, 174, () => { try { win.close(call("ringtone", box.value)); } catch (e) { error(e.message); } }));
  win.btn("&Cancel", 219, 174, () => win.close());
  win.focus = box;
  return win.show();
}

const KeyWidth = 46, RowHeight = 14, StepWidth = 10, Ruler = 8, MaxSteps = 960, Bottom = Ruler + 14 * RowHeight, Height = Bottom + 1 + 17;

/**
 * The note grid: time runs to the right, one row for each of the watch's tones, with piano keys on the left.
 * Draw a note with the left button, drag it to move it, and remove it with the right button.
 */
class Roll {
  tones = [...facts.tones].reverse();  // highest at the top
  cells = [];                          // {start, length, row}
  notes = [];
  newLength = 2;
  selected = null;
  moving = null;
  stretching = false;
  keyDown = -1;
  changed = () => {};
  hint = () => {};

  constructor(width) {
    this.width = width;
    this.element = el("div", "roll");
    this.element.tabIndex = 0;
    this.element.style.cssText = `width:${width}px;height:${Height}px`;
    this.canvas = el("canvas");
    this.canvas.style.cssText = `width:${width}px;height:${Bottom + 18}px`;
    this.bar = el("div", "bar");
    this.bar.style.width = width - KeyWidth + "px";
    const inside = el("div");
    inside.style.width = MaxSteps * StepWidth + "px";
    this.bar.append(inside);
    this.element.append(this.canvas, this.bar);
    this.bar.onscroll = () => this.paint();
    this.canvas.onpointerdown = e => this.down(e);
    this.canvas.onpointermove = e => this.move(e);
    this.canvas.onpointerup = this.canvas.onpointercancel = () => this.up();
    this.canvas.oncontextmenu = e => e.preventDefault();
    this.element.onkeydown = e => this.key(e);
    this.element.onfocus = this.element.onblur = () => this.paint();
  }

  get visible() { return Math.floor((this.width - KeyWidth - 1) / StepWidth); }
  get scroll() { return Math.round(this.bar.scrollLeft / StepWidth); }
  set scroll(step) { this.bar.scrollLeft = step * StepWidth; }
  xOf(step) { return KeyWidth + (step - this.scroll) * StepWidth; }
  stepAt(x) { return Math.max(0, Math.floor((x - KeyWidth) / StepWidth) + this.scroll); }
  rowAt(y) { return clamp(Math.floor((y - Ruler) / RowHeight), 0, 13); }
  cellAt(step, row) { return this.cells.find(c => c.row === row && step >= c.start && step < c.start + c.length); }

  /** Where the mouse is in the grid's own pixels, whatever size the page is shown at. */
  point(e) {
    const r = this.canvas.getBoundingClientRect();
    return { x: (e.clientX - r.left) * this.width / r.width, y: (e.clientY - r.top) * (Bottom + 18) / r.height };
  }

  // ---- conversion between the grid and the watch's list of notes ----

  load(notes) {
    this.cells = [];
    let at = 0;
    for (const n of notes) {
      const row = this.tones.findIndex(t => t.Code === n.code);
      if (row >= 0) this.cells.push({ start: at, length: n.steps, row });
      at += n.steps;
    }
    this.selected = null;
    this.scroll = 0;
    this.notes = notes;
    this.paint();
  }

  /** The grid as notes, with rests of at most 15 steps in the gaps. */
  update() {
    this.cells.sort((a, b) => a.start - b.start);
    this.notes = [];
    let at = 0;
    for (const c of this.cells) {
      for (let gap = c.start - at; gap > 0; gap -= 15) this.notes.push({ code: Rest, steps: Math.min(15, gap) });
      this.notes.push({ code: this.tones[c.row].Code, steps: c.length });
      at = c.start + c.length;
    }
    this.paint();
    this.changed();
  }

  /** The watch plays one tone at a time, so a placed note pushes aside whatever it covers. */
  makeRoom(kept) {
    const end = kept.start + kept.length;
    this.cells = this.cells.filter(c => {
      const cEnd = c.start + c.length;
      if (c === kept || cEnd <= kept.start || c.start >= end) return true;
      if (c.start < kept.start) c.length = kept.start - c.start;
      else if (cEnd > end) { c.length = cEnd - end; c.start = end; }
      else return false;
      return true;
    });
  }

  // ---- mouse and keyboard ----

  down(e) {
    const { x, y } = this.point(e), row = this.rowAt(y), step = this.stepAt(x);
    e.preventDefault();
    this.element.focus({ preventScroll: true });
    if (y >= Bottom) return;
    this.canvas.setPointerCapture(e.pointerId);
    if (x < KeyWidth) { this.keyDown = row; this.sound(row, 4); this.paint(); return; }
    const hit = this.cellAt(step, row);
    if (e.button === 2) {
      const gone = hit ?? this.cells.find(c => step >= c.start && step < c.start + c.length);
      if (!gone) return;
      this.cells = this.cells.filter(c => c !== gone);
      if (this.selected === gone) this.selected = null;
      this.update();
      return;
    }
    if (e.button !== 0 || step >= MaxSteps) return;
    if (hit) {
      this.selected = hit;
      // The right-hand end of a longer note stretches it; the rest moves it.
      if (hit.length > 1 && x >= this.xOf(hit.start + hit.length) - 4) this.stretching = true; else this.moving = { x, start: hit.start };
      this.paint();
    } else {
      this.selected = { start: step, length: Math.min(this.newLength, MaxSteps - step), row };
      this.cells.push(this.selected);
      this.makeRoom(this.selected);
      this.stretching = true;
      this.update();
    }
    this.sound(row, this.selected.length);
    this.describe(row, step);
  }

  move(e) {
    const { x, y } = this.point(e), row = this.rowAt(y), step = this.stepAt(x), s = this.selected;
    this.describe(row, x < KeyWidth ? -1 : step);
    if (!s) return;
    if (this.stretching && (step >= s.start + s.length || step < s.start + s.length - 1 && step >= s.start + this.newLength - 1)) {
      const length = clamp(step - s.start + 1, 1, Math.min(15, MaxSteps - s.start));
      if (length === s.length) return;
      s.length = length;
      this.makeRoom(s);
      this.update();
    } else if (this.moving) {
      const start = clamp(this.moving.start + Math.round((x - this.moving.x) / StepWidth), 0, MaxSteps - s.length);
      if (start === s.start && row === s.row) return;
      if (row !== s.row) this.sound(row, 2);
      Object.assign(s, { start, row });  // other notes are only pushed aside when the note is let go
      this.paint();
    }
  }

  up() {
    if (this.moving && this.selected) { this.makeRoom(this.selected); this.update(); }
    this.moving = null;
    this.stretching = false;
    this.keyDown = -1;
    this.paint();
  }

  key(e) {
    const s = this.selected, step = { ArrowRight: 1, ArrowLeft: -1 }[e.key], rise = { ArrowUp: -1, ArrowDown: 1 }[e.key];
    if (!step && !rise && e.key !== "Delete") return;
    e.preventDefault();
    if (!s) { if (step && this.cells.length) { this.selected = this.cells[0]; this.paint(); } return; }
    const index = this.cells.indexOf(s);
    if (e.key === "Delete") { this.cells.splice(index, 1); this.selected = this.cells[Math.min(index, this.cells.length - 1)] ?? null; }
    else if (rise) { s.row = clamp(s.row + rise, 0, 13); this.sound(s.row, s.length); }
    else if (e.shiftKey) { s.length = clamp(s.length + step, 1, Math.min(15, MaxSteps - s.start)); this.makeRoom(s); }
    else if (e.ctrlKey) { s.start = clamp(s.start + step, 0, MaxSteps - s.length); this.makeRoom(s); }
    else { this.selected = this.cells[clamp(index + step, 0, this.cells.length - 1)]; this.paint(); return; }
    this.update();
  }

  sound(row, steps) { play(call("tuneSound", toHex([{ code: this.tones[row].Code, steps }]))); }

  describe(row, step) {
    const tone = this.tones[row], c = step < 0 ? null : this.cellAt(step, row);
    this.hint(step < 0 ? `${tone.Name}, about ${tone.Frequency} Hz. Click to hear it.`
      : c ? `${tone.Name}, ${c.length} step${c.length === 1 ? "" : "s"}. Drag to move, drag its right end to change the length, right-click to remove.` : Usage);
  }

  // ---- playing ----

  startCursor() { this.stopCursor(); this.scroll = 0; this.started = performance.now(); this.timer = setInterval(() => this.moveCursor(), 30); }
  stopCursor() { clearInterval(this.timer); this.started = null; this.paint(); }
  get cursor() { return Math.floor((performance.now() - this.started) / facts.limits.stepMs); }

  moveCursor() {
    const step = this.cursor;
    if (step >= this.notes.reduce((sum, n) => sum + n.steps, 0)) { this.stopCursor(); return; }
    if (step >= this.scroll + this.visible) this.scroll = Math.min(step, MaxSteps - this.visible);
    this.paint();
  }

  // ---- drawing ----

  paint() {
    const scale = Math.max(1, Math.ceil(devicePixelRatio * (this.canvas.getBoundingClientRect().width / this.width || 1))), w = this.width, g = this.canvas.getContext("2d");
    if (this.canvas.width !== w * scale) { this.canvas.width = w * scale; this.canvas.height = (Bottom + 18) * scale; }
    g.setTransform(scale, 0, 0, scale, 0, 0);
    const fill = (color, x, y, width, height) => { g.fillStyle = color; g.fillRect(x, y, width, height); }, first = this.scroll, last = first + this.visible + 1;
    fill("#fff", 0, 0, w, Bottom + 18);
    this.tones.forEach((t, r) => {
      const y = Ruler + r * RowHeight;
      if (t.Name.includes("#")) fill("#e8e8e8", KeyWidth, y, w, RowHeight);
      fill("#c0c0c0", KeyWidth, y + RowHeight - 1, w, 1);
    });
    for (let s = first; s <= last; s++) fill(s % 8 ? "#c0c0c0" : "#808080", this.xOf(s), Ruler, 1, Bottom - Ruler);
    for (const c of this.cells) if (c !== this.selected) this.paintNote(fill, c);
    if (this.selected) this.paintNote(fill, this.selected);
    if (this.started) fill("red", this.xOf(this.cursor), Ruler, 2, Bottom - Ruler);

    fill("#c0c0c0", 0, 0, w, Ruler);
    for (let s = first; s <= last; s++) if (s % 8 === 0) fill("#000", this.xOf(s), 3, 1, 4);
    fill("#000", 0, Ruler - 1, w, 1);
    fill("#000", 0, Bottom, w, 1);
    fill("#c0c0c0", 0, Bottom + 1, KeyWidth, 17);
    g.font = 'bold 11px "MS Sans Serif", "Microsoft Sans Serif", Tahoma, Arial, sans-serif';
    g.textAlign = "right";
    g.textBaseline = "middle";
    this.tones.forEach((t, r) => {  // white keys for C, D and F, black ones for G#
      const black = t.Name.includes("#"), y = Ruler + r * RowHeight;
      fill(black ? "#000" : "#fff", 0, y, KeyWidth, RowHeight);
      fill(black ? "#808080" : "#c0c0c0", 0, y + RowHeight - 2, KeyWidth - 1, 1);
      fill("#000", 0, y + RowHeight - 1, KeyWidth, 1);
      fill("#000", KeyWidth - 1, y, 1, RowHeight);
      g.fillStyle = r === this.keyDown ? "red" : black ? "#fff" : "#000";
      g.fillText(t.Name, KeyWidth - 8, y + 6.5);
    });
    if (document.activeElement === this.element) { g.strokeStyle = "#000"; g.setLineDash([1, 1]); g.strokeRect(KeyWidth + 1.5, Ruler + 0.5, w - KeyWidth - 3, Bottom - Ruler - 1); g.setLineDash([]); }
  }

  /** A small raised teal block; the selected one is navy. */
  paintNote(fill, c) {
    const x = this.xOf(c.start), y = Ruler + c.row * RowHeight, w = c.length * StepWidth, h = RowHeight - 1;
    if (x + w < KeyWidth) return;
    fill("#000", x, y, w, h);
    fill("#fff", x + 1, y + 1, w - 2, h - 2);
    fill(c === this.selected ? "#000080" : "#008080", x + 2, y + 2, w - 3, h - 3);
  }
}
