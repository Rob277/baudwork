/** The shared workbench API: one context object the pages read from. */
import { createContext, useContext } from "react";
import type { Dispatch, SetStateAction } from "react";
import type { RadioEngine } from "../audio/engine";
import type { ModeInfo } from "../data/modes";
import type { ModeSpec, ParamValues, Raster } from "../modes";
import type { VfoMode } from "../lib/freq";
import type {
  AudioSettings,
  Bookmark,
  Macro,
  Prefs,
  Qso,
  RigConfig,
} from "./store";

export type Page =
  | "home"
  | "modes"
  | "operate"
  | "log"
  | "dx"
  | "rig"
  | "tools"
  | "setup";

export interface Workbench {
  engine: RadioEngine;
  page: Page;
  go: (page: Page, anchor?: string) => void;

  /* mode and parameters */
  modeInfo: ModeInfo;
  spec: ModeSpec | null;
  params: ParamValues;
  setParam: (key: string, value: number) => void;
  chooseMode: (id: string) => void;

  /* frequency */
  dialHz: number;
  centerHz: number;
  setDialHz: (hz: number) => void;
  band: string;
  setBand: (id: string) => void;
  vfoMode: VfoMode;
  setVfoMode: (v: VfoMode) => void;

  /* settings */
  audio: AudioSettings;
  setAudio: Dispatch<SetStateAction<AudioSettings>>;
  prefs: Prefs;
  setPrefs: Dispatch<SetStateAction<Prefs>>;
  rig: RigConfig;
  setRig: Dispatch<SetStateAction<RigConfig>>;

  /* bookmarks and log */
  bookmarks: Bookmark[];
  addBookmark: (label: string) => void;
  removeBookmark: (id: string) => void;
  restoreBookmark: (bookmark: Bookmark) => void;
  qsos: Qso[];
  addQso: (qso: Omit<Qso, "id">) => void;
  removeQso: (id: string) => void;
  importQsos: (rows: Qso[]) => void;
  macros: Macro[];
  setMacros: Dispatch<SetStateAction<Macro[]>>;
  resetData: (what: "log" | "bookmarks" | "macros") => void;

  /* audio and transmit state */
  listening: boolean;
  txing: boolean;
  pttActive: boolean;
  level: number;
  outLevel: number;
  snr: number;
  error: string | null;
  setError: (message: string | null) => void;
  toggleListen: () => Promise<void>;
  transmit: (text?: string) => Promise<void>;
  transmitPicture: (raster: Raster) => Promise<void>;
  stopTransmit: () => void;
  draft: string;
  setDraft: (text: string) => void;
  received: string;
  raster: Raster | null;
  clearRx: () => void;
  hardwareRate: number;
  source: Raster | null;
  sourceName: string;
  loadSource: (raster: Raster | null, name: string) => void;

  /* rig */
  rigConnected: boolean;
  rigBusy: boolean;
  rigMessage: string;
  connectRig: () => Promise<void>;
  disconnectRig: () => Promise<void>;
  sendFrequencyToRig: () => Promise<void>;
  testPtt: () => Promise<void>;
  pttTesting: boolean;
}

export const WorkbenchContext = createContext<Workbench | null>(null);

export function useWorkbench(): Workbench {
  const value = useContext(WorkbenchContext);
  if (!value) throw new Error("useWorkbench must be used inside the workbench provider");
  return value;
}
