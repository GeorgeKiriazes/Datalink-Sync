// The Notebook Adapter, or a Pico or Arduino standing in for it, reached through the browser's Web Serial interface.
// It works like AdapterLink.cs: the adapter echoes every byte, and the echo is checked.

const ByteTime = 25, PacketTime = 250;  // milliseconds; the watch needs these pauses to keep up
const OpenTime = 5000;                   // some Bluetooth ports take much longer to open; they are not adapters
/** USB vendor numbers of the boards that can stand in for the adapter. The browser's list shows only these at first. */
const Boards = { 0x2e8a: "Raspberry Pi Pico", 0x1b4f: "SparkFun Pro Micro", 0x2341: "Arduino", 0x2a03: "Arduino" };
const AllPortsKey = "datalink-sync-all-ports";
const NotFound = "Timex Notebook Adapter not found. Please check the cable, or choose another device in File, Advanced.";

export const supported = "serial" in navigator;
export class Stopped extends Error {}

const worker = new Worker(new URL("timer.js", import.meta.url)), waiting = new Map();
let nextId = 0;
worker.onmessage = ({ data }) => { waiting.get(data)(); waiting.delete(data); };
const pause = ms => new Promise(resolve => { waiting.set(++nextId, resolve); worker.postMessage({ id: nextId, ms }); });

/** Whether to offer every serial port, for an original Timex adapter or any other board. */
export const showAllPorts = () => localStorage.getItem(AllPortsKey) === "1";
/** Takes back the permission to use the devices chosen before. */
export async function forgetPorts() { for (const port of await navigator.serial?.getPorts() ?? []) await port.forget?.().catch(() => {}); }
export const setShowAllPorts = on => localStorage.setItem(AllPortsKey, on ? "1" : "0");

const vendor = port => port.getInfo().usbVendorId;
/** The port that answered last, or else the one the user has just chosen. */
let best, answered = false;

/** The connected ports the user has allowed this page to use, the likeliest adapter first. */
export async function known() {
  if (!supported) return [];
  const rank = port => port === best ? 0 : vendor(port) === 0x2e8a ? 1 : vendor(port) in Boards ? 2 : 3;
  return (await navigator.serial.getPorts()).sort((a, b) => rank(a) - rank(b));
}

/** Opens the browser's list of devices. Must be called from a click. Null if the user closed it. */
export async function choose() {
  const filters = Object.keys(Boards).map(id => ({ usbVendorId: Number(id) }));
  try { best = await navigator.serial.requestPort(showAllPorts() ? {} : { filters }); }
  catch (e) { if (e.name === "NotFoundError") return null; throw e; }
  answered = false;
  return best;
}

/** @param ports from known() */
export function describe(ports) {
  if (!ports.length) return "None chosen yet";
  const name = port => Boards[vendor(port)] ?? "Serial port";
  return answered && ports[0] === best ? `Adapter found (${name(best)})` : [...new Set(ports.map(name))].join(", ");
}

class AdapterLink {
  received = [];

  constructor(port) { this.port = port; }

  async open() {
    let late;
    const opening = this.port.open({ baudRate: 9600 });
    try { await Promise.race([opening, new Promise((_, reject) => late = setTimeout(reject, OpenTime))]); }
    catch { opening.then(() => this.port.close()).catch(() => {}); throw new Error("The adapter could not be opened. Check the USB cable, and close other programs or tabs that may be using it."); }
    finally { clearTimeout(late); }
    await this.port.setSignals({ dataTerminalReady: true, requestToSend: true }).catch(() => {});  // some ports have none
    this.writer = this.port.writable.getWriter();
    this.reader = this.port.readable.getReader();
    this.reading = this.readAll();
  }

  async readAll() {
    try {
      for (;;) {
        const { value, done } = await this.reader.read();
        if (done) break;
        this.received.push(...value);
        this.wake?.();
      }
    } catch { /* unplugged */ }
    this.ended = true;
    this.wake?.();
  }

  /** The next byte, or -1 if none comes within a second. */
  async readByte() {
    const end = performance.now() + 1000;
    while (!this.received.length) {
      const left = end - performance.now();
      if (this.ended || left <= 0) return -1;
      let timer;
      await new Promise(resolve => { this.wake = resolve; timer = setTimeout(resolve, left); });
      clearTimeout(timer);
    }
    return this.received.shift();
  }

  write(byte) { return this.writer.write(new Uint8Array([byte])); }

  /** The original's check: "x" is echoed, then "?" is echoed and followed by the adapter's identity. */
  async answers() {
    try {
      await pause(1100);  // the adapter only identifies itself after a second of quiet
      this.received = [];
      await this.write(0x78);
      if (await this.readByte() !== 0x78) return false;
      await pause(1100);
      await this.write(0x3f);
      if (await this.readByte() !== 0x3f) return false;
      await pause(300);
      return String.fromCharCode(...this.received.splice(0)).includes("M764");
    } catch { return false; }
  }

  /** @param stopped asked before every byte; true ends the transmission */
  async send(packets, progress, stopped) {
    const total = packets.reduce((sum, p) => sum + p.bytes.length, 0);
    let sent = 0;
    for (const { description, bytes } of packets) {
      progress(sent / total, description);
      for (const b of bytes) {
        if (stopped()) throw new Stopped();
        const wait = pause(ByteTime);
        let echo = -1;
        try { await this.write(b); echo = await this.readByte(); } catch { /* reported below */ }
        if (echo < 0) throw new Error("The connection to the adapter was lost. Check the USB cable and send again.");
        if (echo !== b) throw new Error("The adapter did not receive the data correctly. Please send again.");
        if (++sent % 8 === 0) progress(sent / total, description);
        await wait;
      }
      await pause(PacketTime);
    }
  }

  async close() {
    try { await this.reader?.cancel(); } catch { /* already gone */ }
    await this.reading;
    if (!this.reader) return;  // was never opened
    try { this.reader.releaseLock(); this.writer.releaseLock(); await this.port.close(); } catch { /* already gone */ }
  }
}

/** Finds the adapter by asking every allowed port, and hands it to use(). The ports are always closed again. */
export async function withAdapter(use) {
  const links = (await known()).map(port => new AdapterLink(port));
  const checks = links.map(async link => { await link.open(); return link.answers(); });  // all at once: each takes over two seconds
  checks.forEach(check => check.catch(() => {}));  // reported below
  let problem;
  try {
    for (const [i, link] of links.entries()) {
      try { if (!await checks[i]) continue; } catch (e) { problem ??= e; continue; }
      [best, answered] = [link.port, true];
      return await use(link);
    }
    answered = false;
    throw problem ?? new Error(NotFound);
  } finally {
    await Promise.allSettled(checks);
    await Promise.all(links.map(link => link.close()));
  }
}
