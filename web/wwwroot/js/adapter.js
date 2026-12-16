// The Notebook Adapter, or a Pico or Arduino standing in for it, reached through the browser's Web Serial interface.
// It works like AdapterLink.cs: the adapter echoes every byte, and the echo is checked.

const ByteTime = 25, PacketTime = 250;  // milliseconds; the watch needs these pauses to keep up
const Pico = 0x2e8a;                    // Raspberry Pi's USB vendor number
const AllPortsKey = "datalink-sync-all-ports";

export const supported = "serial" in navigator;
export class Stopped extends Error {}

const worker = new Worker(new URL("timer.js", import.meta.url)), waiting = new Map();
let nextId = 0;
worker.onmessage = ({ data }) => { waiting.get(data)(); waiting.delete(data); };
const pause = ms => new Promise(resolve => { waiting.set(++nextId, resolve); worker.postMessage({ id: nextId, ms }); });

/** Whether to offer every serial port, for an original Timex adapter or an Arduino. Otherwise only a Pico. */
export const showAllPorts = () => localStorage.getItem(AllPortsKey) === "1";
export const setShowAllPorts = on => localStorage.setItem(AllPortsKey, on ? "1" : "0");

const isPico = port => port.getInfo().usbVendorId === Pico;
let chosen;

/** The adapter the user has allowed this page to use, if it is connected. */
export async function known() {
  if (!supported) return null;
  const ports = await navigator.serial.getPorts();
  return ports.includes(chosen) ? chosen : ports.find(isPico) ?? (showAllPorts() ? ports[0] : null) ?? null;
}

/** Opens the browser's list of devices. Must be called from a click. Null if the user closed it. */
export async function choose() {
  try { return chosen = await navigator.serial.requestPort(showAllPorts() ? {} : { filters: [{ usbVendorId: Pico }] }); }
  catch (e) { if (e.name === "NotFoundError") return null; throw e; }
}

export const describe = port => !port ? "None chosen yet" : isPico(port) ? "Raspberry Pi Pico" : "Serial port";

class AdapterLink {
  received = [];

  constructor(port) { this.port = port; }

  async open() {
    try { await this.port.open({ baudRate: 9600 }); }
    catch { throw new Error("The adapter could not be opened. Check the USB cable, and close other programs or tabs that may be using it."); }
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
    try { this.reader?.releaseLock(); this.writer?.releaseLock(); await this.port.close(); } catch { /* already gone */ }
  }
}

/** Connects, checks that the adapter answers, and hands it to use(). The port is always closed again. */
export async function withAdapter(port, use) {
  const link = new AdapterLink(port);
  try {
    await link.open();
    if (!await link.answers()) throw new Error("Timex Notebook Adapter not found.\nPlease check connection to PC.");
    return await use(link);
  } finally { await link.close(); }
}
