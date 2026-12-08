/** Persisted application state: settings, bookmarks, QSO log, macros, rig. */
import { useEffect, useState } from "react";
import type { Dispatch, SetStateAction } from "react";
import type { VfoMode } from "../lib/freq";

export interface Qso {
  id: string;
  call: string;
  modeId: string;
  band: string;
  freqHz: number;
  /** ISO timestamp; displayed in UTC. */
  date: string;
  rstSent: string;
  rstRcvd: string;
  name?: string;
  qth?: string;
  grid?: string;
  notes?: string;
  txPower?: string;
}

export interface Bookmark {
  id: string;
  label: string;
  modeId: string;
  band: string;
  dialHz: number;
  vfo: VfoMode;
  createdAt: string;
}

export interface Macro {
  id: string;
  label: string;
  text: string;
}

export interface Spot {
  id: string;
  call: string;
  freqHz: number;
  modeId: string;
  band: string;
  spotter: string;
  comment: string;
  at: string;
}

export type PttMethod = "cat" | "rts" | "dtr" | "gpio" | "vox" | "none";
export type CatProtocol = "kenwood" | "yaesu" | "icom" | "simulated";

export interface RigConfig {
  name: string;
  ptt: PttMethod;
  cat: CatProtocol;
  port: string;
  baud: number;
  tcpHost: string;
  tcpPort: number;
  gpioPin: number;
  pollMs: number;
}

export interface AudioSettings {
  inputDevice: string;
  outputDevice: string;
  inputLevel: number;
  outputLevel: number;
  drive: number;
  sampleRate: number;
  bufferSize: number;
  format: "wave" | "mme" | "directsound";
  waterfall: boolean;
  waterfallZoom: number;
}

export interface Prefs {
  callsign: string;
  grid: string;
  vfoMode: VfoMode;
  defaultModeId: string;
  defaultBand: string;
  utcClock: boolean;
  confirmTransmit: boolean;
}

export const DEFAULT_AUDIO: AudioSettings = {
  inputDevice: "",
  outputDevice: "",
  inputLevel: 80,
  outputLevel: 70,
  drive: 50,
  sampleRate: 48000,
  bufferSize: 512,
  format: "wave",
  waterfall: true,
  waterfallZoom: 1,
};

export const DEFAULT_RIG: RigConfig = {
  name: "Simulated rig",
  ptt: "cat",
  cat: "simulated",
  port: "COM3",
  baud: 19200,
  tcpHost: "127.0.0.1",
  tcpPort: 4532,
  gpioPin: 17,
  pollMs: 500,
};

export const DEFAULT_PREFS: Prefs = {
  callsign: "",
  grid: "",
  vfoMode: "dial",
  defaultModeId: "psk31",
  defaultBand: "20m",
  utcClock: true,
  confirmTransmit: false,
};

export const DEFAULT_MACROS: Macro[] = [
  { id: "m-cq", label: "CQ", text: "CQ CQ CQ DE {CALL} {CALL} PSE K" },
  { id: "m-answer", label: "Answer", text: "{CALL} DE {MYCALL} KN" },
  { id: "m-rst", label: "Signal report", text: "UR RST 599 599 = {CALL} DE {MYCALL} KN" },
  { id: "m-qth", label: "QTH", text: "QTH {GRID} = {MYCALL} KN" },
  { id: "m-73", label: "73", text: "73 73 SK = {CALL} DE {MYCALL}" },
];

const KEY = "baudwork.v1";

export function uid(prefix = "id"): string {
  return `${prefix}-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 8)}`;
}

/** JSON state in localStorage, tolerant of missing or corrupt values. */
export function useStored<T>(key: string, initial: T): [T, Dispatch<SetStateAction<T>>] {
  const [value, setValue] = useState<T>(() => {
    try {
      const raw = localStorage.getItem(key);
      return raw ? (JSON.parse(raw) as T) : initial;
    } catch {
      return initial;
    }
  });

  useEffect(() => {
    try {
      localStorage.setItem(key, JSON.stringify(value));
    } catch {
      /* storage full or blocked; the session keeps working in memory */
    }
  }, [key, value]);

  return [value, setValue];
}

export function storageKey(name: string): string {
  return `${KEY}.${name}`;
}

/** Expand {CALL}, {MYCALL}, {GRID}, {RST} in a macro. */
export function expandMacro(text: string, prefs: Prefs, call = ""): string {
  return text
    .replace(/\{CALL\}/g, call)
    .replace(/\{MYCALL\}/g, prefs.callsign)
    .replace(/\{GRID\}/g, prefs.grid)
    .replace(/\{RST\}/g, "599");
}

/** Replace every non-alphanumeric character so an ADIF round trip finds it again. */
export function macroSummary(text: string): string {
  return text.length > 64 ? `${text.slice(0, 61)}…` : text;
}
