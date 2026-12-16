// The windows with a spreadsheet: appointments, anniversaries, phone numbers, lists and alarms. See EditorForms.cs.
import { error, Win } from "./ui.js";
import { Grid } from "./grid.js";
import { call, can, dateText, store, timeText } from "./core.js";

const Rows = 255;  // the most the watch can hold of one kind
const date = text => call("date", text), time = (text, step = 1) => call("time", text, step);

function menus(win, grid, sorts) {
  win.menus([
    ["&Edit", ["Cu&t", () => grid.copy(true), "Ctrl+X"], ["&Copy", () => grid.copy(false), "Ctrl+C"], ["&Paste", () => grid.pasteFromMenu(false), "Ctrl+V"],
      ["&Insert Paste", () => grid.pasteFromMenu(true)], null, ["I&nsert Row", () => grid.insertRow()], ["&Delete Row", () => grid.deleteRows()]],
    ["&View", ...sorts.map(([text, key]) => [text, () => grid.sortBy(key)])],
  ]);
}

/** Fills the grid from saved rows, with at most as many as there is room for. */
function fill(grid, rows, values) {
  rows.slice(0, grid.values.length).forEach((row, r) => grid.set(r, ...values(row)));
  grid.paint();
}

/** The filled-in rows, or null if something is missing, with that row selected. */
async function readRows(grid, read) {
  if (!await grid.finish()) return null;
  const rows = [];
  for (let r = 0; r < grid.values.length; r++) {
    if (grid.isBlank(r)) continue;
    try { rows.push(read(grid.values[r])); }
    catch (e) {
      grid.select(r, 0);
      await error(`Row ${r + 1}: ${e.message}`);
      return null;
    }
  }
  return rows;
}

function required(text, name) { if (!text) throw new Error(`The ${name} is missing.`); return text; }

export function appointments() {
  const win = new Win("Appointments", 549, 375, "Appointments");
  const grid = new Grid(Rows, 21, 30, [{ title: "Date", width: 89 }, { kind: "date", width: 18 }, { title: "Time", width: 80 }, { kind: "time", width: 18 }, { title: "Message", width: 256, max: 31 }],
    (c, s) => c === 0 ? date(s).text : c === 2 ? time(s, 15).text : s);  // the watch stores quarter hours
  win.put(grid.element, 23, 24, 511, 196);
  fill(grid, store.Appointments, a => [dateText(a.Date), "", timeText(a.Time), "", a.Message]);

  win.frame("", 23, 214, 509, 105);
  const send = win.option("&Send Appointments for next", 39, 224, 180, "send", store.SendAppointments);
  const days = win.spin(221, 221, 47, store.AppointmentDays, 1, 365);
  const through = win.label("", 276, 226, 220);
  days.changed = () => { const d = new Date(); d.setDate(d.getDate() + days.value); through.textContent = `days, through ${d.getMonth() + 1}/${d.getDate()}/${d.getFullYear()}`; };
  days.changed();
  win.label("Watch pre-notification beep:", 63, 254, 168);
  const notice = win.combo(233, 250, 233, ["No beep", "At time of appointments", ...[5, 10, 15, 20, 25, 30].map(m => `${m} minutes before appointments`)], store.AppointmentNotice);
  win.option("&Do not send Appointments", 39, 285, 180, "send", !store.SendAppointments);

  win.okCancelHelp(163, 339, async () => {
    const rows = await readRows(grid, v => ({ Date: date(required(v[0], "date")).iso, Time: time(required(v[2], "time")).iso, Message: v[4] }));
    if (!rows) return false;
    Object.assign(store, { Appointments: rows, SendAppointments: send.checked, AppointmentDays: days.value, AppointmentNotice: notice.selectedIndex });
  });
  menus(win, grid, [["Sort by &Date", v => date(v[0]).iso + time(v[2]).iso], ["Sort by &Message", v => v[4]]]);
  win.focus = grid.element;
  return win.show();
}

export function anniversaries() {
  const win = new Win("Anniversaries", 457, 379, "Anniversaries");
  const grid = new Grid(Rows, 21, 30, [{ title: "Date", width: 89 }, { kind: "date", width: 18 }, { title: "Anniversary", width: 257, max: 31 }], (c, s) => c === 0 ? date(s).text : s);
  win.put(grid.element, 24, 24, 413, 206);
  fill(grid, store.Anniversaries, a => [dateText(a.Date), "", a.Text]);

  win.frame("Send Options", 24, 233, 411, 79);
  const send = win.option("&Send Anniversaries occurring within:", 40, 253, 231, "send", store.SendAnniversaries);
  const range = win.combo(279, 251, 108, ["Two weeks", "One month", "Three months", "Six months", "One year"], store.AnniversaryRange);
  win.option("&Do not send Anniversaries", 40, 277, 200, "send", !store.SendAnniversaries);
  win.okCancelHelp(117, 335, async () => {
    const rows = await readRows(grid, v => ({ Date: date(required(v[0], "date")).iso, Text: v[2] }));
    if (!rows) return false;
    Object.assign(store, { Anniversaries: rows, SendAnniversaries: send.checked, AnniversaryRange: range.selectedIndex });
  });
  menus(win, grid, [["Sort by &Date", v => date(v[0]).iso], ["Sort by &Anniversary", v => v[2]]]);
  win.focus = grid.element;
  return win.show();
}

const digits = s => s.replace(/[-() ./]/g, "");

/** Shows US numbers as 404-555-5555, like the original. The watch can show digits and C, F, H, P, W. */
function tidyNumber(s) {
  const d = digits(s).toUpperCase().replace(/^\++/, "");
  if (/[^0-9CFHPW]/.test(d)) throw new Error("Invalid phone digit(s) encountered.");
  if (d.length > 12) throw new Error("Phone numbers must be 12 digits or less!");
  return d.length === 10 ? `${d.slice(0, 3)}-${d.slice(3, 6)}-${d.slice(6)}` : d.length === 7 ? `${d.slice(0, 3)}-${d.slice(3)}` : d;
}

export function phones() {
  const types = ["None", "H - Home", "W - Work", "F - Fax", "C - Cellular", "P - Pager"];
  const win = new Win("Phone Numbers", 626, 378, "Phone Numbers");
  const grid = new Grid(Rows, 21, 30, [{ title: "Send", width: 40, kind: "check" }, { title: "Name", width: 261, max: 31 }, { title: "Number", width: 120, right: true, max: 20 }, { title: "Type", width: 115, kind: "choice", choices: types }],
    (c, s) => c === 2 ? tidyNumber(s) : s);
  win.put(grid.element, 24, 24, 586, 223);
  // A number the watch cannot show, from a file made elsewhere, is left as it is until it is edited.
  const shown = n => { try { return tidyNumber(n); } catch { return n; } };
  fill(grid, store.Phones, p => [p.Send ? "1" : "", p.Name, shown(p.Number), types.find(t => p.Type && t.startsWith(p.Type + " ")) ?? types[0]]);

  win.frame("Send Options", 24, 250, 584, 75);
  const send = win.option("&Send selected phone numbers", 39, 272, 220, "send", store.SendPhones);
  win.option("&Do not send phone numbers", 39, 296, 220, "send", !store.SendPhones);
  win.okCancelHelp(202, 342, async () => {
    const rows = await readRows(grid, v => ({ Send: v[0] === "1", Name: v[1], Number: digits(v[2]), Type: v[3].includes("-") ? v[3][0] : "" }));
    if (!rows) return false;
    Object.assign(store, { Phones: rows, SendPhones: send.checked });
  });
  menus(win, grid, [["Sort by &Name", v => v[1]], ["Sort by N&umber", v => digits(v[2])], ["Sort by &Send Option", v => v[0] === "1" ? 0 : 1], ["Sort by &Type", v => types.indexOf(v[3])]]);
  win.focus = grid.element;
  return win.show();
}

export function lists() {
  const priorities = ["None", "1 - Highest", "2 - High", "3 - Medium", "4 - Low", "5 - Lowest"], priority = v => Math.max(0, priorities.indexOf(v[2]));
  const win = new Win("Make a List", 509, 381, "Make a List");
  const grid = new Grid(Rows, 21, 30, [{ title: "Send", width: 39, kind: "check" }, { title: "List Entry", width: 259, max: 31 }, { title: "Priority", width: 121, kind: "choice", choices: priorities }]);
  win.put(grid.element, 24, 25, 469, 228);
  fill(grid, store.Lists, l => [l.Send ? "1" : "", l.Text, priorities[l.Priority] ?? priorities[0]]);

  win.frame("Send Options", 24, 256, 467, 75);
  const send = win.option("&Send selected list entries", 40, 278, 200, "send", store.SendLists);
  win.option("&Do not send list entries", 40, 304, 200, "send", !store.SendLists);
  win.okCancelHelp(143, 345, async () => {
    const rows = await readRows(grid, v => ({ Send: v[0] === "1", Text: v[1], Priority: priority(v) }));
    if (!rows) return false;
    Object.assign(store, { Lists: rows, SendLists: send.checked });
  });
  menus(win, grid, [["Sort by &Priority", v => priority(v) || 9], ["Sort by &List Entry", v => v[1]], ["Sort by &Send Option", v => v[0] === "1" ? 0 : 1]]);
  win.focus = grid.element;
  return win.show();
}

export function alarms() {
  const { Alarms: count, AlarmTextLength: length } = can(), many = count > 5, rowHeight = 25;
  const win = new Win("Alarms", 375, 298, "Alarms");
  const grid = new Grid(count, rowHeight, 30, [{ title: "Audible", width: 56, kind: "audible" }, { title: "Time", width: 82 }, { kind: "time", width: 18 }, { title: "Message", width: 89, max: length }],
    (c, s) => c === 1 ? time(s || "12:00 AM").text : s);
  win.put(grid.element, 24, 21, many ? 293 : 277, 27 + 5 * rowHeight + 2);
  fill(grid, store.Alarms, a => [a.Audible ? "1" : "", timeText(a.Time), "", a.Message]);
  for (let r = 0; r < 5; r++) win.btn("Default", many ? 319 : 303, 49 + rowHeight * r, async () => {
    if (!await grid.finish()) return;
    const at = r + Math.round(grid.element.scrollTop / rowHeight);
    grid.set(at, "", "12:00 AM", "", `ALARM #${at + 1}`);
    grid.paint();
  }, 54, 23);

  win.frame("Send Options", 24, 178, 336, 64);
  const send = win.option("&Send all alarms", 48, 195, 185, "send", store.SendAlarms);
  win.option("&Do not send alarms", 48, 217, 185, "send", !store.SendAlarms);
  win.okCancelHelp(76, 252, async () => {
    if (!await grid.finish()) return false;
    grid.values.forEach((v, r) => store.Alarms[r] = { Audible: v[0] === "1", Time: time(v[1] || "12:00 AM").iso, Message: v[3] });
    store.SendAlarms = send.checked;
  });
  win.focus = grid.element;
  return win.show();
}
