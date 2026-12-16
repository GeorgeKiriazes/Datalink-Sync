// Windows and controls with the Windows 95 look. The helpers have the same names and arguments as those in the Windows
// app's Retro.cs (text, x, y, width, height), so a window's code can be compared line by line.

export function el(tag, className = "", text) {
  const e = document.createElement(tag);
  e.className = className;
  if (text !== undefined) e.textContent = text;
  return e;
}

/** Text in which "&" underlines the next letter. */
function mnemonic(e, text) {
  const at = text.indexOf("&");
  if (at < 0) e.textContent = text;
  else e.replaceChildren(text.slice(0, at), el("u", "", text[at + 1]), text.slice(at + 2));
  return e;
}

export function art(name) {
  const img = el("img");
  img.src = `art/${name}.png`;
  img.alt = "";
  img.draggable = false;
  return img;
}

export const clamp = (v, min, max) => Math.min(max, Math.max(min, v));
let openHelp = () => {};
export function onHelp(open) { openHelp = open; }

export class Win {
  /** @param help the help page F1 opens */
  constructor(title, w, h, help = "Overview") {
    Object.assign(this, { title, help, cleanup: [] });
    this.element = el("div", "window");
    this.bar = el("div", "title");
    const icon = el("img");
    icon.src = "art/app.ico";
    icon.alt = "";
    this.closeButton = el("button", "", "×");
    this.closeButton.type = "button";
    this.closeButton.setAttribute("aria-label", "Close");
    this.closeButton.onclick = () => this.cancel();
    this.bar.append(icon, el("span", "", title), this.closeButton);
    this.client = this.into = el("div", "client");
    this.element.append(this.bar, this.client);
    this.size(w, h);
  }

  size(w, h) { this.client.style.width = w + "px"; this.client.style.height = h + "px"; }

  // ---- opening and closing ----

  /** Shows the window above the others. The promise gives whatever close() is called with; nothing if it was cancelled. */
  show() {
    const dialog = this.dialog = el("dialog");
    dialog.setAttribute("aria-label", this.title);
    dialog.append(this.element);
    document.body.append(dialog);
    dialog.addEventListener("cancel", e => { if (e.target === dialog) { e.preventDefault(); this.cancel(); } });
    dialog.addEventListener("keydown", e => {
      if (e.key === "F1") { e.preventDefault(); openHelp(this.help); }
      if (e.key === "Enter" && !e.defaultPrevented && !/^(BUTTON|TEXTAREA)$/.test(e.target.tagName)) { e.preventDefault(); this.accept?.click(); }
    });
    this.makeMovable(dialog);
    dialog.showModal();
    (this.focus ?? this.accept ?? this.closeButton).focus();
    return new Promise(resolve => this.resolve = resolve);
  }

  cancel() { this.close(); }

  close(result) {
    if (!this.dialog) return;
    this.cleanup.forEach(c => c());
    this.dialog.close();
    this.dialog.remove();
    this.dialog = null;
    this.resolve(result);
  }

  makeMovable(dialog) {
    let x = 0, y = 0;
    this.bar.onpointerdown = e => {
      if (e.target.closest("button")) return;
      const zoom = dialog.getBoundingClientRect().width / dialog.offsetWidth, from = { x: e.clientX, y: e.clientY, left: x, top: y };
      this.bar.setPointerCapture(e.pointerId);
      this.bar.onpointermove = m => {
        x = from.left + (clamp(m.clientX, 0, innerWidth) - from.x) / zoom;
        y = from.top + (clamp(m.clientY, 0, innerHeight) - from.y) / zoom;
        dialog.style.transform = `translate(${x}px, ${y}px)`;
      };
      this.bar.onpointerup = this.bar.onpointercancel = () => this.bar.onpointermove = null;
    };
  }

  /** menus([["&File", ["&Open...", open], null, ["Greyed out", null], ["Copy", copy, "Ctrl+C"]]]) */
  menus(list) {
    const menu = el("div", "menu");
    const closeAll = () => menu.querySelectorAll(".open").forEach(o => o.classList.remove("open"));
    for (const [name, ...items] of list) {
      const top = el("div"), button = mnemonic(el("button"), name), box = el("div", "items");
      button.onclick = () => { const was = top.classList.contains("open"); closeAll(); if (!was) top.classList.add("open"); };
      button.onpointerenter = () => { if (menu.querySelector(".open") && !top.classList.contains("open")) { closeAll(); top.classList.add("open"); } };
      for (const item of items) {
        if (!item) { box.append(el("hr")); continue; }
        const entry = el("button");
        entry.append(mnemonic(el("span"), item[0]));
        if (item[2]) entry.append(el("span", "", item[2]));
        entry.disabled = !item[1];
        entry.onclick = () => { closeAll(); item[1](); };
        box.append(entry);
      }
      top.append(button, box);
      menu.append(top);
    }
    const outside = e => { if (!menu.contains(e.target)) closeAll(); };
    document.addEventListener("pointerdown", outside, true);
    this.cleanup.push(() => document.removeEventListener("pointerdown", outside, true));
    this.client.before(menu);
  }

  // ---- controls ----

  put(e, x, y, w, h) {
    e.style.left = x + "px";
    e.style.top = y + "px";
    if (w !== undefined) e.style.width = w + "px";
    if (h !== undefined) e.style.height = h + "px";
    this.into.append(e);
    return e;
  }

  btn(text, x, y, click, w = 65, h = 25, bold = true) {
    const b = mnemonic(el("button", "button" + (bold ? "" : " plain")), text);
    b.type = "button";
    b.onclick = click;
    return this.put(b, x, y, w, h);
  }

  /** Enter presses this button. */
  default(button) {
    this.accept?.classList.remove("default");
    button.classList.add("default");
    return this.accept = button;
  }

  frame(text, x, y, w, h, bold = true) {
    const f = el("div", "frame" + (bold ? "" : " plain"));
    f.caption = el("span", "", text);
    if (text) f.append(f.caption);
    return this.put(f, x, y + 6, w, h - 6);
  }

  choice(type, text, x, y, w, on, name) {
    const label = el("label", "choice"), input = el("input");
    input.type = type;
    input.checked = on;
    if (name) input.name = name;
    label.append(input, mnemonic(el("span"), text));
    this.put(label, x, y, w, 17);
    return input;
  }
  /** Options with the same group name exclude each other. */
  option(text, x, y, w, group, on = false) { return this.choice("radio", text, x, y, w, on, group); }
  check(text, x, y, w, on = false) { return this.choice("checkbox", text, x, y, w, on); }

  /** @param style any of: plain, center, wrap, heading, bigtitle, body */
  label(text, x, y, w, h = 14, style = "") { return this.put(el("div", "label " + style, text), x, y, w, h); }

  sunken(x, y, w, h, text = "") { return this.put(el("div", "sunken box", text), x, y, w, h); }

  /** The memory gauge: set(0 to 1, text). The text turns white where the bar covers it; a full gauge turns dark red. */
  gauge(x, y, w, h) {
    const g = el("div", "sunken gauge"), under = el("span"), bar = el("div"), over = el("span");
    under.style.width = over.style.width = w - 2 + "px";
    bar.append(over);
    g.append(under, bar);
    g.set = (fill, text) => {
      under.textContent = over.textContent = text;
      bar.className = fill > 1 ? "full" : "";
      bar.style.width = (fill <= 0 ? 0 : clamp(Math.round((w - 2) * fill), 1, w - 2)) + "px";
    };
    g.set(0, "");
    return this.put(g, x, y, w, h);
  }

  combo(x, y, w, items, selected) {
    const s = el("select");
    s.append(...items.map(i => new Option(i)));
    s.selectedIndex = clamp(selected, 0, items.length - 1);
    return this.put(s, x, y, w, 21);
  }

  list(x, y, w, h, items) {
    const s = el("select");
    s.size = Math.max(2, Math.floor(h / 14));
    s.append(...items.map(i => new Option(i)));
    return this.put(s, x, y, w, h);
  }

  entry(text, x, y, w, maxLength = 255) {
    const e = el("input", "entry");
    e.value = text;
    e.maxLength = maxLength;
    e.autocomplete = "off";
    e.spellcheck = false;
    return this.put(e, x, y, w, 21);
  }

  area(text, x, y, w, h, readOnly = false) {
    const t = el("textarea");
    t.value = text;
    t.readOnly = readOnly;
    t.spellcheck = false;
    return this.put(t, x, y, w, h);
  }

  /** A number box with arrows. Read .value; set .changed to be told of changes. */
  spin(x, y, w, value, min, max) {
    const s = el("div", "sunken spin"), input = el("input"), up = el("button"), down = el("button");
    let timer;
    const set = (v, typed) => {
      v = clamp(v, min, max);
      if (!typed) input.value = v;
      if (v === s.value) return;
      s.value = v;
      s.changed?.();
    };
    const release = () => { clearTimeout(timer); clearInterval(timer); };
    input.inputMode = "numeric";
    input.oninput = () => { const v = Number(input.value); if (/^\d+$/.test(input.value) && v >= min && v <= max) set(v, true); };
    input.onblur = () => input.value = s.value;
    input.onkeydown = e => { if (e.key === "ArrowUp" || e.key === "ArrowDown") { e.preventDefault(); set(s.value + (e.key === "ArrowUp" ? 1 : -1)); } };
    for (const [button, step, name] of [[up, 1, "More"], [down, -1, "Less"]]) {
      button.type = "button";
      button.tabIndex = -1;
      button.setAttribute("aria-label", name);
      button.onpointerdown = e => {
        e.preventDefault();
        button.setPointerCapture(e.pointerId);
        release();
        set(s.value + step);
        timer = setTimeout(() => timer = setInterval(() => set(s.value + step), 60), 350);
      };
      button.onpointerup = button.onpointercancel = button.onlostpointercapture = release;
    }
    this.cleanup.push(release);
    s.append(input, up, down);
    s.value = input.value = clamp(value, min, max);
    return this.put(s, x, y, w, 23);
  }

  picture(name, x, y, sunken = false) {
    const p = art(name);
    if (sunken) { p.className = "sunken"; p.style.boxSizing = "content-box"; }
    return this.put(p, x, y);
  }

  line(x, y, w) { this.put(el("div", "line"), x, y, w); }

  /** A large button with a picture; setCount() shows text at the right. */
  pictureButton(text, name, x, y, w, h, click, large = false) {
    const b = el("button", "picture" + (large ? " large" : "")), words = el("span"), count = el("i");
    words.append(mnemonic(el("i"), text), count);
    b.append(art(name), words);
    b.onclick = click;
    b.setCount = c => count.textContent = c;
    return this.put(b, x, y, w, h);
  }

  /** The usual row. save() may be asynchronous and returns false to keep the window open. */
  okCancelHelp(x, y, save) {
    let saving = false;
    this.default(this.btn("&OK", x, y, async () => {
      if (saving) return;
      saving = true;
      try { if (await save() !== false) this.close(true); } finally { saving = false; }
    }));
    this.btn("&Cancel", x + 82, y, () => this.cancel());
    this.btn("&Help", x + 164, y, () => openHelp(this.help));
  }
}

// ---- message boxes ----

function message(text, sign, buttons) {
  const probe = el("div", "label wrap plain", text);
  probe.style.cssText = "position:absolute;visibility:hidden;width:max-content;max-width:330px";
  document.body.append(probe);
  const width = Math.max(150, probe.offsetWidth + 2), lines = probe.offsetHeight, height = Math.max(32, lines);
  probe.remove();
  const w = width + 76, win = new Win("Timex Data Link", w, height + 66);
  win.put(el("div", "sign" + (sign === "!" ? " warn" : ""), sign), 14, 14);
  win.label(text, 60, 14 + Math.max(0, (32 - lines) / 2), width, height, "wrap plain");
  buttons.forEach(([name, result], i) => {
    const b = win.btn(name, Math.round(w / 2 - buttons.length * 40 + i * 80 + 2), height + 32, () => win.close(result), 75, 23, false);
    if (i === 0) win.default(b);
  });
  return win.show();
}
export const error = text => message(text, "!", [["OK"]]);
export const info = text => message(text, "i", [["OK"]]);
export const ask = text => message(text, "?", [["&Yes", true], ["&No", false]]);
