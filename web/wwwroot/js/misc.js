// Help, About, Import, Print and backup files. See MiscForms.cs.
import { ask, error, info, Win } from "./ui.js";
import { call, can, dateText, deleteAll, facts, output, outputName, replaceStore, store, timeText } from "./core.js";
import { describe, forgetPorts, known, supported } from "./adapter.js";

const Topics = ["Overview", "Setup", "Sending Data", "Appointments", "Anniversaries", "Phone Numbers", "Make a List", "Time Settings", "Alarms", "WristApps", "Watch Sounds", "Play Tunes", "Import", "Your Watch"];

export function help(topic) {
  const win = new Win("Timex Data Link Help", 600, 400);
  const list = win.list(12, 12, 140, 346, Topics), title = win.label("", 166, 12, 420, 22, "heading"), text = win.area("", 164, 38, 424, 320, true);
  text.style.font = "var(--plain)";
  list.onchange = () => { title.textContent = list.value; text.value = facts.help[list.value]; text.scrollTop = 0; };
  list.selectedIndex = Math.max(0, Topics.indexOf(topic));
  list.onchange();
  win.default(win.btn("&Close", 268, 366, () => win.close()));
  win.focus = list;
  return win.show();
}

export function about() {
  const win = new Win("About Timex Data Link", 462, 217);
  win.picture("app", 16, 16);
  win.label(`Timex Data Link for the web, Version ${facts.version}`, 56, 20, 390);
  win.label("A recreation of Timex Data Link 2.1d", 56, 35, 390);
  win.line(16, 55, 428);
  win.label("Original software jointly developed by\nTimex Corporation and Microsoft Corporation", 16, 66, 428, 30, "center");
  win.line(16, 106, 428);
  win.label("Not made or endorsed by Timex or Microsoft. The watch protocol comes from timex_datalink_client (MIT license). " +
    "The Pico firmware is a separate project, DIY_Datalink_Adapter by famiclone6502. See Licenses, below this window.", 16, 119, 310, 84, "wrap plain");
  win.default(win.btn("&OK", 346, 141, () => win.close(), 98));
  win.btn("&System Info...", 346, 173, systemInfo, 98);
  return win.show();
}

async function systemInfo() {
  const rows = [
    ["Timex Data Link version:", facts.version], ["Device type:", can().Name], ["Output type:", outputName[output()]],
    ["Browser can reach USB devices:", supported ? "Yes" : "No"], ["Adapter:", describe(await known())],
    ["Sound themes:", facts.themes.length], ["WristApps:", facts.wristApps.length],
  ];
  const win = new Win("Timex Data Link System Information", 441, 179);
  rows.forEach(([name, value], i) => { win.label(name, 11, 12 + 17 * i, 190, 14, "plain"); win.label(value, 210, 12 + 17 * i, 220, 14, "plain"); });
  win.default(win.btn("OK", 355, 145, () => win.close(), 75, 23, false));
  return win.show();
}

export function contact() {
  const win = new Win("Contact Information", 575, 417);
  win.frame("", 18, 16, 535, 381);
  win.picture("logo-timex-flat", 34, 12);
  win.picture("logo-datalink-flat", 34, 40);
  win.picture("contact-icon", 488, 34);
  win.label("For answers to technical questions\nplease check the Timex Data Link\nHelp Information first.", 34, 92, 230, 42);
  win.label("The support addresses below are the original ones from 1997. They are shown for history only.", 34, 142, 230, 42, "wrap plain");
  win.picture("contact", 34, 230, true);
  win.label("To locate your nearest Timex Data Link\nwatch retailer or for other Timex Sales\nand Customer Service questions,\ncontact:", 302, 92, 240, 56);
  win.label("Timex Data Link\nPO Box 2740\nLittle Rock, AR 72203-9725", 302, 164, 230, 42);
  const phones = [["USA", "1 800 367 8463 or 1 501 372 1111"], ["Canada", "1 800 263 0981"], ["Europe", "44 171 630 8180"], ["France", "33 1 47 29 11 60"], ["Germany", "49 89 3605210"]];
  phones.forEach(([place, number], i) => {
    win.label(place, 302, 228 + 16 * i, 56, 14, "plain");
    win.label(number, 362, 228 + 16 * i, 180, 14, "plain").style.color = "var(--navy)";
  });
  win.default(win.btn("&OK", 440, 361, () => win.close(), 93, 23));
  return win.show();
}

/** Opens the browser's window for choosing a file. Gives nothing if it is closed. */
function chooseFile(accept) {
  return new Promise(resolve => {
    const input = document.createElement("input");
    input.type = "file";
    input.accept = accept;
    input.onchange = () => resolve(input.files[0]);
    input.oncancel = () => resolve();
    input.click();
  });
}

/** Imports a comma-separated (CSV) file. The columns are described on the Import help page. */
export function importFile() {
  const win = new Win("Import File", 508, 300, "Import");
  let file;
  win.label("File &Name:".replace("&", ""), 17, 14, 120);
  const name = win.sunken(17, 32, 386, 21);
  win.btn("&Browse...", 420, 30, async () => { const f = await chooseFile(".csv,text/csv,text/plain"); if (f) { file = f; name.textContent = f.name; } }, 72);
  win.frame("Database", 16, 70, 165, 121);
  const kinds = ["&Appointments", "Anniver&saries", "&Phone Book", "&List"].map((t, i) => win.option(t, 32, 94 + 24 * i, 130, "kind", i === 0));
  win.frame("Import Type", 200, 70, 205, 121);
  win.option("Merge with &Existing Data", 216, 94, 180, "how", true);
  const replace = win.option("&Replace Existing Data", 216, 118, 180, "how");
  win.label("Each line is one entry. Appointments: date, time, text.\nAnniversaries: date, text.  Phone book: name, number, type.\nList: text, priority.", 17, 204, 400, 44, "plain");
  win.default(win.btn("&Import", 140, 260, async () => {
    if (!file) return error("Import file has not been specified!");
    let text;
    try { text = await file.text(); } catch { return error("The file could not be read. File may be in use by another application."); }
    const { added, skipped, store: next } = call("import", store, text, kinds.findIndex(k => k.checked), replace.checked);
    if (added === 0) return error("Import file format is invalid!");
    replaceStore(next);
    await info(`${added} records imported.` + (skipped ? `\n\nSome (or all) records have not been imported!\n${skipped} lines were left out because a field was blank or invalid.` : ""));
    win.close(true);
  }, 72));
  win.btn("&Cancel", 222, 260, () => win.cancel(), 72);
  win.btn("&Help", 304, 260, () => help("Import"), 72);
  return win.show();
}

export function print() {
  const win = new Win("Print Database", 220, 203);
  win.frame("Database type", 31, 16, 165, 129);
  const [appointments, anniversaries, phones, lists] = ["&Appointments", "A&nniversaries", "Phone &Book", "&List"].map((t, i) => win.check(t, 47, 40 + 24 * i, 130));
  win.default(win.btn("&Print", 40, 164, () => {
    const lines = [], section = (box, title, rows) => { if (box.checked) lines.push(title, "-".repeat(title.length), ...rows, ""); };
    section(appointments, "Appointments", store.Appointments.map(a => `${dateText(a.Date).padEnd(12)}${timeText(a.Time).padEnd(10)}${a.Message}`));
    section(anniversaries, "Anniversaries", store.Anniversaries.map(a => `${dateText(a.Date).padEnd(12)}${a.Text}`));
    section(phones, "Phone Book", store.Phones.map(p => `${p.Name.padEnd(32)}${p.Number.padEnd(14)}${p.Type}`));
    section(lists, "List", store.Lists.map(l => `${l.Priority || "-"}  ${l.Text}`));
    if (!lines.length) return error("Database type has not been specified!");
    win.close();
    document.getElementById("print").textContent = lines.join("\n");
    window.print();
  }));
  win.btn("&Cancel", 121, 164, () => win.cancel());
  return win.show();
}

/** Starts again as if the page had never been used. */
export async function reset() {
  if (!await ask("This deletes everything you have entered and all settings, and starts the page again as if it were new. It cannot be undone.\n\nContinue?")) return;
  deleteAll();
  await forgetPorts();
  location.reload();
}

// ---- backups: the same file as the Windows app's data.json ----

export function saveBackup() {
  const link = document.createElement("a"), url = URL.createObjectURL(new Blob([JSON.stringify(store, null, 2)], { type: "application/json" }));
  link.href = url;
  link.download = "data.json";
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 10000);
}

export async function openBackup() {
  const file = await chooseFile(".json,application/json");
  if (!file) return;
  let loaded;
  try {
    const text = await file.text(), json = JSON.parse(text);
    if (!("Device" in json && "Appointments" in json && "Phones" in json)) throw new Error();  // some other JSON file
    loaded = call("load", text);
    if (loaded.damaged) throw new Error();
  } catch { return error("This is not a backup of Timex Data Link data."); }
  if (await ask("This replaces everything you have entered on this page with the data in the file.\n\nContinue?")) replaceStore(loaded.store);
}
