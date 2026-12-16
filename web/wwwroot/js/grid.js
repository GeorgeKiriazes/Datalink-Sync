// The original's spreadsheet. Every cell holds text; ticks are "1" or empty. Works like Grid.cs.
import { art, clamp, el, error } from "./ui.js";
import { pickDate, pickTime } from "./pickers.js";

const pictures = { check: "check-", audible: "sound-" }, HeadHeight = 27;

export class Grid {
  /**
   * @param columns {title, width, kind: text|choice|check|audible|date|time, right, choices, max}
   * @param tidy given a column and typed text, returns the text to keep or throws an Error with a message
   */
  constructor(rows, rowHeight, numberWidth, columns, tidy = (c, s) => s) {
    Object.assign(this, { columns, tidy, row: 0, column: 0, from: { row: 0, column: 0 } });
    this.values = Array.from({ length: rows }, () => this.emptyRow());
    const e = this.element = el("div", "sunken grid");
    e.tabIndex = 0;
    const head = el("div", "row head"), corner = el("div");
    corner.style.width = numberWidth + "px";
    head.append(corner, ...columns.map(c => {
      const picture = { date: "calendar", time: "clock" }[c.kind], h = el("div", c.width < 60 ? "small" : "", c.title);
      if (picture) h.replaceChildren(art(picture));
      h.style.width = c.width + "px";
      return h;
    }));
    e.append(head);
    this.cells = this.values.map((_, r) => {
      const line = el("div", "row"), number = el("div", "number", r + 1);
      line.style.height = rowHeight + "px";
      number.style.width = numberWidth + "px";
      const cells = columns.map((c, i) => {
        const cell = el("div");
        cell.style.width = c.width + "px";
        cell.onpointerdown = event => this.press(event, r, i);
        cell.onpointerenter = event => { if (event.buttons === 1 && this.dragging) this.select(r, i, true); };
        cell.ondblclick = () => { if (this.typed(i)) this.edit(); };
        return cell;
      });
      line.append(number, ...cells);
      e.append(line);
      return cells;
    });
    e.onkeydown = event => this.key(event);
    e.onpointerup = () => this.dragging = false;
    e.oncopy = event => this.clip(event, false);
    e.oncut = event => this.clip(event, true);
    e.onpaste = event => {
      const text = event.clipboardData.getData("text/plain");
      if (this.editor && !/[\t\n]/.test(text.trim())) return;  // plain text goes into the cell being typed in
      event.preventDefault();
      if (this.editor) this.endEdit();
      this.paste(text);
    };
    this.paint();
  }

  emptyRow() { return this.columns.map(c => c.kind === "choice" ? c.choices[0] : ""); }
  /** True for columns that are typed in or chosen from a list. */
  typed(column) { return ["text", "choice", undefined].includes(this.columns[column].kind); }
  isText(column) { return (this.columns[column].kind ?? "text") === "text"; }
  set(row, ...values) { this.values[row] = values; }
  /** True if nothing has been typed in the row. */
  isBlank(row) { return this.columns.every((c, i) => !this.isText(i) || this.values[row][i] === ""); }

  // ---- appearance ----

  range() {
    const { row: a, column: b } = this.from, { row: c, column: d } = this;
    return { top: Math.min(a, c), bottom: Math.max(a, c), left: Math.min(b, d), right: Math.max(b, d) };
  }

  paint() {
    const s = this.range(), many = s.top !== s.bottom || s.left !== s.right;
    this.cells.forEach((line, r) => line.forEach((cell, i) => {
      const c = this.columns[i], text = this.values[r][i], picture = pictures[c.kind], names = ["cell"];
      if (c.right) names.push("end");
      if (picture) names.push("mid");
      if (c.kind === "date" || c.kind === "time") { names.push("press"); if (r === this.row) names.push("here"); }
      if (r >= s.top && r <= s.bottom && i >= s.left && i <= s.right && (many || text)) names.push("sel");
      if (r === this.row && i === this.column) names.push("now");
      const name = names.join(" ");
      if (cell.className !== name) cell.className = name;
      if (this.editor?.parentNode === cell) return;
      const shown = picture ? picture + (text === "1" ? "on" : "off") : c.kind === "choice" && this.isBlank(r) ? "" : text;
      if (cell.shown === shown) return;
      cell.shown = shown;
      if (picture) cell.replaceChildren(art(shown)); else cell.textContent = shown;
    }));
  }

  select(row, column, extend = false) {
    this.row = clamp(row, 0, this.values.length - 1);
    this.column = clamp(column, 0, this.columns.length - 1);
    if (!extend) this.from = { row: this.row, column: this.column };
    const line = this.cells[this.row][0].parentNode, box = this.element, bottom = line.offsetTop + line.offsetHeight;
    if (line.offsetTop - HeadHeight < box.scrollTop) box.scrollTop = line.offsetTop - HeadHeight;
    else if (bottom > box.scrollTop + box.clientHeight) box.scrollTop = bottom - box.clientHeight;
    this.paint();
  }

  // ---- mouse and keyboard ----

  async press(event, row, column) {
    if (event.button !== 0 || this.editor?.parentNode === event.currentTarget) return;
    event.preventDefault();
    const extend = event.shiftKey;
    if (this.editor && !await this.finish()) return;
    const again = row === this.row && column === this.column && document.activeElement === this.element;
    this.element.focus({ preventScroll: true });
    this.dragging = this.typed(column);
    this.select(row, column, extend);
    if (!this.typed(column)) this.activate();
    else if ((again || !this.isText(column)) && !extend) this.edit();
  }

  /** Ticks a box, or opens the calendar or clock. */
  async activate() {
    const { row, column } = this, kind = this.columns[column].kind;
    if (pictures[kind]) this.values[row][column] = this.values[row][column] === "1" ? "" : "1";
    else {
      const value = await (kind === "date" ? pickDate : pickTime)(this.values[row][column - 1]);
      if (value) this.accept(row, column - 1, value);
      this.element.focus({ preventScroll: true });
    }
    this.paint();
  }

  async key(e) {
    const move = { ArrowUp: [-1, 0], ArrowDown: [1, 0], ArrowLeft: [0, -1], ArrowRight: [0, 1], PageUp: [-8, 0], PageDown: [8, 0] }[e.key];
    if (this.editor) {
      const step = e.key === "Enter" || e.key === "Tab", leave = move && move[0] && this.editor.tagName === "INPUT";
      if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); this.endEdit(); }
      else if (step || leave) {
        e.preventDefault();
        const { key, shiftKey } = e;
        if (await this.finish()) { if (step) this.next(key, shiftKey); else this.select(this.row + move[0], this.column); }
      }
      return;
    }
    if (move) { e.preventDefault(); this.select(this.row + move[0], this.column + move[1], e.shiftKey); }
    else if (e.key === "Enter") { e.preventDefault(); this.next(e.key, e.shiftKey); }
    else if (e.key === "Tab") { if (this.canStep(e.shiftKey)) { e.preventDefault(); this.next(e.key, e.shiftKey); } }
    else if (e.key === "Delete" || e.key === "Backspace") { e.preventDefault(); this.clear(); }
    else if (e.key === " " && !this.typed(this.column)) { e.preventDefault(); this.activate(); }
    else if (e.key === "F2" && this.typed(this.column)) { e.preventDefault(); this.edit(); }
    else if (e.key.length === 1 && !e.ctrlKey && !e.metaKey && !e.altKey && this.typed(this.column)) this.edit(true);  // the key goes into the new box
  }

  canStep(back) { return back ? this.row > 0 || this.column > 0 : this.row < this.values.length - 1 || this.column < this.columns.length - 1; }

  next(key, back) {
    if (key === "Enter") return this.select(this.row + (back ? -1 : 1), this.column);
    const width = this.columns.length, at = clamp(this.row * width + this.column + (back ? -1 : 1), 0, this.values.length * width - 1);
    this.select(Math.floor(at / width), at % width);
  }

  // ---- typing in a cell ----

  edit(replace = false) {
    if (this.editor) return;
    const c = this.columns[this.column], cell = this.cells[this.row][this.column], value = this.values[this.row][this.column];
    this.from = { row: this.row, column: this.column };
    this.dragging = false;
    const list = !this.isText(this.column), box = this.editor = el(list ? "select" : "input");
    if (list) {
      box.append(...c.choices.map(x => new Option(x)));
      box.value = value;
      box.onchange = () => this.finish();
    } else {
      box.value = replace ? "" : value;
      box.maxLength = c.max ?? 255;
      box.spellcheck = false;
      box.autocomplete = "off";
    }
    cell.shown = undefined;
    cell.replaceChildren(box);
    box.focus();
    if (!list) box.select();
    else if (!replace) try { box.showPicker(); } catch { /* opens with a click instead */ }
    this.paint();
  }

  endEdit() {
    const box = this.editor;
    this.editor = null;
    box.onchange = null;
    this.element.focus({ preventScroll: true });
    box.remove();
    this.paint();
  }

  /** Finishes typing in a cell. False if it holds something invalid. */
  async finish() {
    if (!this.editor) return true;
    if (this.complaining) return false;
    try { this.accept(this.row, this.column, this.editor.value); }
    catch (e) {
      this.complaining = true;
      await error(e.message);
      this.complaining = false;
      this.editor?.focus();
      return false;
    }
    this.endEdit();
    return true;
  }

  /** Puts a value in a cell after tidying it. Throws an Error if it is not acceptable. */
  accept(row, column, value) {
    const c = this.columns[column], line = this.values[row];
    value = value.trim().slice(0, c.max ?? 255);
    if (pictures[c.kind]) value = value === "1" ? "1" : "";
    else if (!this.typed(column)) return;
    else if (this.isText(column)) value = this.tidy(column, value);
    else value = c.choices.find(x => value && x.toLowerCase().startsWith(value.toLowerCase())) ?? c.choices[0];
    if (this.columns[0].kind === "check" && column === 1 && value && !line[1]) line[0] = "1";  // a new entry is ticked for sending
    line[column] = value;
  }

  // ---- the Edit and View menus ----

  text() {
    const s = this.range();
    return this.values.slice(s.top, s.bottom + 1).map(line => line.slice(s.left, s.right + 1).join("\t")).join("\r\n");
  }

  /** Ctrl+C and Ctrl+X */
  clip(event, cut) {
    if (this.editor) return;
    event.preventDefault();
    event.clipboardData.setData("text/plain", this.text());
    if (cut) this.clear();
  }

  async copy(cut) {
    if (!await this.finish()) return;
    try { await navigator.clipboard.writeText(this.text()); } catch { return error("The browser did not allow copying. Use Ctrl+C instead."); }
    if (cut) this.clear();
  }

  async pasteFromMenu(insert) {
    if (!await this.finish()) return;
    let text;
    try { text = await navigator.clipboard.readText(); } catch { return error("The browser did not allow pasting. Use Ctrl+V instead."); }
    this.paste(text, insert);
  }

  paste(text, insert = false) {
    if (!text) return error("Clipboard buffer does not contain text data!");
    const lines = text.replace(/[\r\n]+$/, "").split("\n"), { top, left } = this.range();
    if (top + lines.length > this.values.length) return error("Clipboard buffer too large for grid!");
    if (insert && !this.insertRows(top, lines.length)) return;
    let all = true;
    lines.forEach((line, r) => line.replace(/\r$/, "").split("\t").forEach((value, c) => {
      if (left + c < this.columns.length) try { this.accept(top + r, left + c, value); } catch { all = false; }
    }));
    this.paint();
    if (!all) error("Invalid/Blank data fields detected.");
  }

  clear() {
    const s = this.range(), empty = this.emptyRow();
    for (let r = s.top; r <= s.bottom; r++) for (let c = s.left; c <= s.right; c++) this.values[r][c] = empty[c];
    this.paint();
  }

  insertRows(row, count) {
    if (this.values.slice(-count).some((_, i) => !this.isBlank(this.values.length - count + i))) { error("Not enough free space in grid!"); return false; }
    this.values.splice(-count);
    this.values.splice(row, 0, ...Array.from({ length: count }, () => this.emptyRow()));
    this.paint();
    return true;
  }

  async insertRow() { if (await this.finish()) this.insertRows(this.row, 1); }

  async deleteRows() {
    if (!await this.finish()) return;
    const s = this.range(), count = s.bottom - s.top + 1;
    this.values.splice(s.top, count);
    this.values.push(...Array.from({ length: count }, () => this.emptyRow()));
    this.paint();
  }

  /** Sorts by a key (text or a number) made from each row's values, with empty rows last. */
  async sortBy(key) {
    if (!await this.finish()) return;
    const rows = this.values.map((line, r) => ({ line, blank: this.isBlank(r), key: key(line) }));
    const compare = (a, b) => typeof a === "string" ? a.localeCompare(b) : a - b;
    this.values = rows.sort((a, b) => a.blank - b.blank || (a.blank ? 0 : compare(a.key, b.key))).map(r => r.line);
    this.paint();
  }
}
