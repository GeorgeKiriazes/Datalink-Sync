// The shared C# code (Bridge.cs), and the user's data, which is kept in this browser.
import { dotnet } from "../_framework/dotnet.js";

let exports;
/** Asks the C# code for something. Throws an Error with a readable message if the request was not valid. */
export function call(what, ...args) {
  const answer = JSON.parse(exports.Datalink.Web.Bridge.Call(what, JSON.stringify(args)));
  if (answer.error !== undefined) throw new Error(answer.error);
  return answer.result;
}

const Key = "datalink-sync", DamagedKey = "datalink-sync-damaged";
/** What never changes: watch models, time zones, sound themes, WristApps, tones, help pages. */
export let facts;
/** The user's data, with the same names as in the Windows app's data.json. */
export let store;

export async function start() {
  const { getAssemblyExports, getConfig, runMain } = await dotnet.create();
  await runMain();
  exports = await getAssemblyExports(getConfig().mainAssemblyName);
  facts = call("start");
  const saved = localStorage.getItem(Key) ?? "";
  const { store: loaded, damaged } = call("load", saved);
  if (damaged) localStorage.setItem(DamagedKey, saved);  // keep what may be rescued by hand
  store = loaded;
}

export function save() { localStorage.setItem(Key, JSON.stringify(store)); }
/** Deletes everything this page has saved. Other pages of the same site keep theirs. */
export function deleteAll() { for (const key of Object.keys(localStorage)) if (key.startsWith(Key)) localStorage.removeItem(key); }
export function replaceStore(next) { store = next; save(); }

/** How data gets to the watch: "Adapter" or "Monitor". */
export const output = () => store.UseAdapter ? "Adapter" : "Monitor";
export const setOutput = to => Object.assign(store, { UseAdapter: to === "Adapter", UseMonitor: to === "Monitor" });
export const outputName = { Adapter: "Timex Notebook Adapter", Monitor: "CRT Monitor" };

export const model = () => store.Device ?? "Datalink150";
export const can = () => facts.models[model()];

/** "2026-12-24" as 12/24/2026, and "18:30:00" as 6:30 PM: the original's way of writing them. */
export function dateText(iso) { const [y, m, d] = iso.split("-").map(Number); return `${m}/${d}/${y}`; }
export function timeText(iso) { const [h, m] = iso.split(":"); return `${h % 12 || 12}:${m} ${h < 12 ? "AM" : "PM"}`; }

// ---- sounds ----

let playing;
export function play(wav) { stop(); playing = new Audio("data:audio/wav;base64," + wav); playing.play().catch(() => {}); }
export function stop() { playing?.pause(); playing = null; }
