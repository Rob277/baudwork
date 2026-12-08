/**
 * CAT link for rig control.
 *
 * Kenwood and Yaesu radios share the five-byte "FA" frequency command and the
 * "TX;"/"RX;" PTT commands, so one small serial writer covers both. Icom CI-V
 * is binary and model-specific, so it is left to the desktop build's Hamlib
 * bridge; selecting it here reports that plainly instead of sending garbage.
 *
 * The browser exposes Web Serial only in a secure context and only after the
 * operator picks a port, so `connect()` must be called from a user gesture.
 */

export interface SerialPortHandle {
  open(options: { baudRate: number; dataBits?: number; stopBits?: number; parity?: string }): Promise<void>;
  close(): Promise<void>;
  writable: WritableStream<Uint8Array> | null;
}

interface SerialApi {
  requestPort(): Promise<SerialPortHandle>;
}

function serialApi(): SerialApi | null {
  const nav = navigator as Navigator & { serial?: SerialApi };
  return nav.serial ?? null;
}

export function serialSupported(): boolean {
  return serialApi() !== null;
}

export type CatStatus = "idle" | "connecting" | "connected" | "error";

export class CatLink {
  private isConnected: boolean = false;
  private listeners: {
    onDisconnect: (() => void) | null;
    onError: ((error: Error) => void) | null;
  } = {
    onDisconnect: null,
    onError: null,
  };

  private simulated = false;
  private port: SerialPortHandle | null = null;
  private writer: WritableStreamDefaultWriter<Uint8Array> | null = null;

  get connected(): boolean {
    return this.simulated || this.port !== null;
  }

  /** `simulated` keeps the whole PTT path testable without radios or ports. */
  async connect(baud: number, protocol: "kenwood" | "yaesu" | "icom" | "simulated"): Promise<void> {
    await this.disconnect();

    if (protocol === "simulated") {
      this.simulated = true;
      return;
    }
    if (protocol === "icom") {
      throw new Error("CI-V needs binary framing; use the Hamlib bridge for Icom rigs.");
    }

    const api = serialApi();
    if (!api) throw new Error("This browser has no Web Serial support, so CAT is unavailable.");

    const port = await api.requestPort();
    await port.open({ baudRate: baud, dataBits: 8, stopBits: 1, parity: "none" });
    this.port = port;
    this.writer = port.writable?.getWriter() ?? null;
  }

  private async send(text: string): Promise<void> {
    if (!this.writer) return;
    await this.writer.write(new TextEncoder().encode(text));
  }

  /** Kenwood/Yaesu: FA + 9 digits + ';' in Hz. */
  async setFrequency(hz: number): Promise<void> {
    if (!this.connected) return;
    const rounded = Math.max(0, Math.min(999_999_999, Math.round(hz)));
    await this.send(`FA${String(rounded).padStart(9, "0")};`);
  }

  async setPtt(transmit: boolean): Promise<void> {
    if (!this.connected) return;
    await this.send(transmit ? "TX;" : "RX;");
  }

  /** Ask for the current VFO frequency; the reply is parsed by the caller. */
  async pollFrequency(): Promise<void> {
    if (!this.connected) return;
    await this.send("FA;");
  }

  async disconnect(): Promise<void> {
    this.simulated = false;
    try {
      this.writer?.releaseLock();
    } catch {
      /* already released */
    }
    this.writer = null;
    if (this.port) {
      try {
        await this.port.close();
      } catch {
        /* port already gone */
      }
    }
    this.port = null;
  }
}

/** Split a CAT reply buffer into complete ';'-terminated sentences. */
export function catSentences(buffer: string): string[] {
  return buffer
    .split(";")
    .map((s) => s.trim())
    .filter(Boolean);
}
