// "Choose a Date" and "Set Time", opened by the small buttons in a row.
import { el, Win } from "./ui.js";
import { call } from "./core.js";

/** @returns the date as 12/24/2026, or nothing if cancelled */
export function pickDate(current) {
  const now = new Date(), today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  let date = today;
  try {
    const { iso } = call("date", current);
    if (iso) { const [y, m, d] = iso.split("-"); date = new Date(y, m - 1, d); }
  } catch { /* start at today */ }
  let shown = new Date(date.getFullYear(), date.getMonth(), 1);

  const win = new Win("Choose a Date", 236, 232);
  const title = win.label("", 48, 18, 140, 14, "center"), days = win.put(el("div", "sunken calendar"), 15, 38);
  const text = d => `${d.getMonth() + 1}/${d.getDate()}/${d.getFullYear()}`;
  const go = step => { shown = new Date(shown.getFullYear(), shown.getMonth() + step, 1); show(); };
  win.btn("<", 15, 13, () => go(-1), 28, 21);
  win.btn(">", 193, 13, () => go(1), 28, 21);

  function show() {
    title.textContent = shown.toLocaleDateString("en-US", { month: "long", year: "numeric" });
    days.replaceChildren(...[..."SMTWTFS"].map(d => el("b", "", d)));
    for (let i = 0; i < 42; i++) {
      const d = new Date(shown.getFullYear(), shown.getMonth(), 1 - shown.getDay() + i), b = el("button", "", d.getDate());
      b.classList.toggle("other", d.getMonth() !== shown.getMonth());
      b.classList.toggle("today", +d === +today);
      b.classList.toggle("on", +d === +date);
      b.tabIndex = 0;
      b.onclick = e => { date = d; if (e.detail > 1) win.close(text(d)); else show(); };
      days.append(b);
    }
  }
  show();
  win.default(win.btn("&OK", 45, 197, () => win.close(text(date))));
  win.btn("&Cancel", 126, 197, () => win.close());
  return win.show();
}

/** @returns the time as 6:30 PM, or nothing if cancelled */
export function pickTime(current) {
  let h = 0, m = 0;
  try { const { iso } = call("time", current, 1); if (iso) [h, m] = iso.split(":").map(Number); } catch { /* start at midnight */ }
  const win = new Win("Set Time", 201, 137);
  win.frame("Enter desired time", 16, 12, 169, 68);
  const hour = win.spin(28, 40, 42, h % 12 || 12, 1, 12);
  win.label(":", 73, 44, 6);
  const minute = win.spin(80, 40, 42, m, 0, 59), half = win.combo(128, 41, 48, ["AM", "PM"], h < 12 ? 0 : 1);
  win.default(win.btn("&OK", 28, 96, () => win.close(`${hour.value}:${String(minute.value).padStart(2, "0")} ${half.value}`)));
  win.btn("&Cancel", 108, 96, () => win.close());
  return win.show();
}
