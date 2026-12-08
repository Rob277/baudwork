/**
 * The mode catalogue.
 *
 * Every mode the workbench knows about lives here: the WSJT-X family, the
 * fldigi keyboard modes, JS8Call, VarAC, the receive-only modes and the
 * picture modes the engine already carries. `nativeId` points at a working
 * modem in src/modes; entries without one are catalogued (and labelled as
 * such in the UI) rather than silently pretending to transmit.
 */

export type ModeFamily =
  | "wsjtx"
  | "keyboard"
  | "hell"
  | "chat"
  | "modern"
  | "rx"
  | "picture";

export type Availability = "native" | "catalog" | "external" | "rx";

export interface AdifMode {
  mode: string;
  submode?: string;
}

export interface ModeInfo {
  id: string;
  name: string;
  family: ModeFamily;
  /** One line for lists and tooltips. */
  summary: string;
  /** Occupied bandwidth, Hz. */
  bandwidth: number;
  /** Symbol rate, Bd. Zero for modes whose timing is frame based. */
  baud: number;
  /** Dial -> centre offset, Hz. Present for every mode; most are zero. */
  offsetHz: number;
  /** Working modem key in src/modes, when this build has one. */
  nativeId?: string;
  /** Transmit period, seconds, for the timed modes. */
  slotSeconds?: number;
  /** ADIF MODE/SUBMODE mapping. */
  adif: AdifMode;
  /** Short note shown in the mode list when there is something to say. */
  note?: string;
}

const info = (
  id: string,
  name: string,
  family: ModeFamily,
  summary: string,
  bandwidth: number,
  baud: number,
  adif: string,
  extra: Partial<ModeInfo> = {},
): ModeInfo => ({
  id,
  name,
  family,
  summary,
  bandwidth,
  baud,
  offsetHz: 0,
  adif: { mode: adif },
  ...extra,
});

/* --------------------------------------------------------------- WSJT-X -- */

const WSJTX: ModeInfo[] = [
  info("ft8", "FT8", "wsjtx", "15 s slots, 8-FSK, LDPC; the busiest mode on HF", 50, 6.25, "FT8", {
    slotSeconds: 15,
  }),
  info("ft4", "FT4", "wsjtx", "7.5 s slots for contest-rate exchanges", 83, 20.83, "FT4", {
    slotSeconds: 7.5,
    note: "Faster cousin of FT8; no modem in this build.",
  }),
  info("jt65", "JT65", "wsjtx", "60 s EME and weak-signal exchanges, 65-tone FSK", 177, 2.69, "JT65", {
    slotSeconds: 60,
  }),
  info("jt9", "JT9", "wsjtx", "Narrow 60 s mode, about 16 Hz wide", 16, 1.46, "JT9", {
    slotSeconds: 60,
    note: "No modem in this build.",
  }),
  info("jt4", "JT4", "wsjtx", "60 s tropospheric scatter with deep FEC", 120, 4.375, "JT4", {
    slotSeconds: 60,
  }),
  info("q65", "Q65", "wsjtx", "QRA64-derived mode for EME and ionoscatter", 60, 2.5, "Q65", {
    slotSeconds: 60,
  }),
  info("msk144", "MSK144", "wsjtx", "15 s meteor-scatter MSK with hard framing", 4000, 2000, "MSK144", {
    slotSeconds: 15,
  }),
  info("wspr", "WSPR", "wsjtx", "2-minute 4-FSK beacons for propagation mapping", 6, 1.46, "WSPR", {
    slotSeconds: 120,
  }),
  info("fst4", "FST4", "wsjtx", "Flexible-length weak-signal mode, 15–300 s periods", 30, 0.33, "FST4", {
    slotSeconds: 15,
  }),
  info("fst4w", "FST4W", "wsjtx", "WSPR-compatible beacons on the FST4 waveform", 30, 0.33, "FST4W", {
    slotSeconds: 120,
  }),
  info("jtty", "JTTY", "wsjtx", "RTTY-style keyboard mode with no fixed time slots", 60, 45.45, "JTTY", {
    note: "New in 2025–26; not in this build yet.",
  }),
];

/* ---------------------------------------------------------------- JS8Call */

const CHAT: ModeInfo[] = [
  info("js8", "JS8Call", "chat", "Keyboard chat over the FT8 waveform, 15 s turns", 50, 6.25, "JS8", {
    slotSeconds: 15,
    note: "Needs the JS8Call protocol layer; no modem in this build.",
  }),
];

/* ------------------------------------------------------------------ VarAC */

const MODERN: ModeInfo[] = [
  info("varac", "VarAC", "modern", "Winlink-style HF chat over the VARA modem", 2300, 0, "VARAC", {
    note: "VARA is a licensed closed modem, so VarAC needs an external modem.",
  }),
];

/* ------------------------------------------------------------ Receive only */

const RX: ModeInfo[] = [
  info("wefax", "WEFAX", "rx", "Weather chart facsimile from shore stations, 120 LPM", 1500, 0, "FAX", {
    note: "Receive only. The facsimile decoder is not in this build.",
  }),
  info("echo", "Echo", "rx", "Lunar echo reception on the WSJT-X Echo waveform", 60, 0, "ECHO", {
    note: "Receive only; no decoder in this build.",
  }),
];

/* ------------------------------------------------------------ Conventional */

const KEYBOARD: ModeInfo[] = [
  info("cw", "CW", "keyboard", "Morse keying with adaptive speed detection", 150, 22, "CW", {
    nativeId: "cw",
  }),
  info("rtty45", "RTTY 45", "keyboard", "ITA2 Baudot RTTY at 45.45 Bd, 170 Hz shift", 340, 45.45, "RTTY", {
    nativeId: "rtty45",
  }),
  info("rtty75", "RTTY 75", "keyboard", "Contest RTTY at 75 Bd, 170 Hz shift", 340, 75, "RTTY", {
    nativeId: "rtty75",
  }),
  info("rtty45w", "RTTY 45 (wide)", "keyboard", "RTTY with a 425 Hz shift for noisy paths", 850, 45.45, "RTTY", {
    nativeId: "rtty45w",
  }),
  info("psk31", "PSK31", "keyboard", "Differential BPSK with Varicode", 81, 31.25, "PSK", {
    nativeId: "psk31",
    adif: { mode: "PSK", submode: "PSK31" },
  }),
  info("psk63", "PSK63", "keyboard", "Double-speed PSK31, same Varicode", 163, 62.5, "PSK", {
    nativeId: "psk63",
    adif: { mode: "PSK", submode: "PSK63" },
  }),
  info("psk125", "PSK125", "keyboard", "PSK at 125 Bd for contest exchanges", 325, 125, "PSK", {
    nativeId: "psk125",
    adif: { mode: "PSK", submode: "PSK125" },
  }),
  info("psk250", "PSK250", "keyboard", "Fast PSK, needs a clean path", 650, 250, "PSK", {
    nativeId: "psk250",
    adif: { mode: "PSK", submode: "PSK250" },
  }),
  info("psk500", "PSK500", "keyboard", "PSK at 500 Bd, short-range only", 1300, 500, "PSK", {
    nativeId: "psk500",
    adif: { mode: "PSK", submode: "PSK500" },
  }),
  info("psk1000", "PSK1000", "keyboard", "PSK at 1000 Bd, wide and fast", 2600, 1000, "PSK", {
    nativeId: "psk1000",
    adif: { mode: "PSK", submode: "PSK1000" },
  }),
  info("qpsk31", "QPSK31", "keyboard", "Quadrature PSK: twice the bits per symbol", 62, 31.25, "QPSK", {
    note: "No QPSK modem in this build.",
  }),
  info("qpsk63", "QPSK63", "keyboard", "Quadrature PSK at 62.5 Bd", 124, 62.5, "QPSK"),
  info("qpsk125", "QPSK125", "keyboard", "Quadrature PSK at 125 Bd", 248, 125, "QPSK"),
  info("qpsk250", "QPSK250", "keyboard", "Quadrature PSK at 250 Bd", 500, 250, "QPSK"),
  info("qpsk500", "QPSK500", "keyboard", "Quadrature PSK at 500 Bd", 1000, 500, "QPSK"),
  info("psk31fec", "PSK31-FEC", "keyboard", "PSK31 with the K=7 convolutional FEC layer", 81, 31.25, "PSK", {
    adif: { mode: "PSK", submode: "PSK31FEC" },
  }),
  info("psk63fec", "PSK63-FEC", "keyboard", "PSK63 with convolutional FEC", 163, 62.5, "PSK", {
    adif: { mode: "PSK", submode: "PSK63FEC" },
  }),
  info("psk125fec", "PSK125-FEC", "keyboard", "PSK125 with convolutional FEC", 325, 125, "PSK", {
    adif: { mode: "PSK", submode: "PSK125FEC" },
  }),
  info("psk31r", "PSK31-R", "keyboard", "Reed-Solomon protected PSK31", 81, 31.25, "PSK", {
    adif: { mode: "PSK", submode: "PSK31R" },
  }),
  info("psk63r", "PSK63-R", "keyboard", "Reed-Solomon protected PSK63", 163, 62.5, "PSK", {
    adif: { mode: "PSK", submode: "PSK63R" },
  }),
  info("8psk125", "8PSK125", "keyboard", "8-phase PSK with a trellis layer", 248, 125, "PSK", {
    adif: { mode: "PSK", submode: "8PSK125" },
  }),
  info("8psk250", "8PSK250", "keyboard", "8PSK at 250 Bd", 500, 250, "PSK", {
    adif: { mode: "PSK", submode: "8PSK250" },
  }),
  info("8psk500", "8PSK500", "keyboard", "8PSK at 500 Bd", 1000, 500, "PSK", {
    adif: { mode: "PSK", submode: "8PSK500" },
  }),
  info("8psk1000", "8PSK1000", "keyboard", "8PSK at 1000 Bd", 2000, 1000, "PSK", {
    adif: { mode: "PSK", submode: "8PSK1000" },
  }),
  info("dominoex4", "DominoEX 4", "keyboard", "Incremental FSK, 4 Bd, no sync word needed", 66, 4, "DOMINOEX", {
    adif: { mode: "DOMINOEX", submode: "DOMINOEX4" },
  }),
  info("dominoex8", "DominoEX 8", "keyboard", "Incremental FSK at 8 Bd", 130, 8, "DOMINOEX", {
    adif: { mode: "DOMINOEX", submode: "DOMINOEX8" },
  }),
  info("dominoex11", "DominoEX 11", "keyboard", "The everyday DominoEX speed, 18 tones", 262, 10.77, "DOMINOEX", {
    adif: { mode: "DOMINOEX", submode: "DOMINOEX11" },
  }),
  info("dominoex16", "DominoEX 16", "keyboard", "DominoEX with a wider tone set", 380, 15.63, "DOMINOEX", {
    adif: { mode: "DOMINOEX", submode: "DOMINOEX16" },
  }),
  info("dominoex22", "DominoEX 22", "keyboard", "Fastest DominoEX, for a quiet band", 524, 21.53, "DOMINOEX", {
    adif: { mode: "DOMINOEX", submode: "DOMINOEX22" },
  }),
  info("mfsk16", "MFSK16", "keyboard", "16-tone MFSK with deep interleaving", 316, 15.63, "MFSK", {
    adif: { mode: "MFSK", submode: "MFSK16" },
    note: "No MFSK modem in this build.",
  }),
  info("mfsk32", "MFSK32", "keyboard", "Fast MFSK for good conditions", 630, 31.25, "MFSK", {
    adif: { mode: "MFSK", submode: "MFSK32" },
  }),
  info("mt63_500", "MT63-500", "keyboard", "64-tone OFDM, 5 s interleave, very robust", 500, 10, "MT63", {
    adif: { mode: "MT63", submode: "MT63-500" },
    note: "No MT63 modem in this build.",
  }),
  info("mt63_1k", "MT63-1K", "keyboard", "Wide MT63 for traffic nets", 1000, 20, "MT63", {
    adif: { mode: "MT63", submode: "MT63-1K" },
  }),
  info("mt63_2k", "MT63-2K", "keyboard", "The widest MT63 at 2 kHz", 2000, 40, "MT63", {
    adif: { mode: "MT63", submode: "MT63-2K" },
  }),
  info("olivia4_125", "Olivia 4/125", "keyboard", "4 tones, 125 Hz, Walsh FEC", 125, 31.25, "OLIVIA", {
    nativeId: "olivia4_125",
    adif: { mode: "OLIVIA", submode: "OLIVIA 4/125" },
  }),
  info("olivia8_250", "Olivia 8/250", "keyboard", "8 tones, 250 Hz, Walsh FEC", 250, 31.25, "OLIVIA", {
    nativeId: "olivia8_250",
    adif: { mode: "OLIVIA", submode: "OLIVIA 8/250" },
  }),
  info("olivia8_500", "Olivia 8/500", "keyboard", "8 tones over 500 Hz, quick and sturdy", 500, 62.5, "OLIVIA", {
    nativeId: "olivia8_500",
    adif: { mode: "OLIVIA", submode: "OLIVIA 8/500" },
  }),
  info("olivia16_500", "Olivia 16/500", "keyboard", "16 tones, 500 Hz; the classic Olivia", 500, 31.25, "OLIVIA", {
    nativeId: "olivia16_500",
    adif: { mode: "OLIVIA", submode: "OLIVIA 16/500" },
  }),
  info("olivia16_1000", "Olivia 16/1000", "keyboard", "16 tones over 1 kHz, more speed", 1000, 62.5, "OLIVIA", {
    nativeId: "olivia16_1000",
    adif: { mode: "OLIVIA", submode: "OLIVIA 16/1000" },
  }),
  info("olivia32_1000", "Olivia 32/1000", "keyboard", "32 tones over 1 kHz, the fast format", 1000, 31.25, "OLIVIA", {
    nativeId: "olivia32_1000",
    adif: { mode: "OLIVIA", submode: "OLIVIA 32/1000" },
  }),
  info("thor8", "THOR 8", "keyboard", "DominoEX modulation with heavier FEC", 200, 8, "THOR", {
    adif: { mode: "THOR", submode: "THOR8" },
  }),
  info("thor16", "THOR 16", "keyboard", "THOR at 16 Bd", 420, 16, "THOR", {
    adif: { mode: "THOR", submode: "THOR16" },
  }),
  info("thor22", "THOR 22", "keyboard", "THOR at 22 Bd", 524, 22, "THOR", {
    adif: { mode: "THOR", submode: "THOR22" },
  }),
  info("throb1", "Throb 1", "keyboard", "Pulse-based MFSK, 1 Bd, extremely narrow", 90, 1, "THROB"),
  info("throbx2", "ThrobX 2", "keyboard", "Throb with dual pulses and a sync tone", 120, 2, "THROBX"),
  info("hell80", "Feld Hell 80", "hell", "5x7 glyphs keyed at 80 Bd, readable by eye", 245, 80, "HELL", {
    nativeId: "hell80",
    adif: { mode: "HELL", submode: "HELL80" },
  }),
  info("hell", "Feld Hell 122", "hell", "The standard 122.5 Bd Feld Hell", 294, 122.5, "HELL", {
    nativeId: "hell",
    adif: { mode: "HELL", submode: "HELL122" },
  }),
  info("hell245", "Feld Hell 245", "hell", "Fast Hell for strong signals", 588, 245, "HELL", {
    nativeId: "hell245",
    adif: { mode: "HELL", submode: "HELL245" },
  }),
  info("fsq", "FSQ", "keyboard", "Fast simple QSO: directed, off-grid text with no turnaround", 200, 2, "FSQ", {
    note: "No FSQ modem in this build.",
  }),
  info("ifkp", "IFKP", "keyboard", "Feld Hell's keyboard cousin, with FEC and pictures", 300, 122.5, "IFKP", {
    note: "No IFKP modem in this build.",
  }),
];

/* --------------------------------------------------------------- Picture -- */

const PICTURE: ModeInfo[] = [
  info("robot36", "Robot 36", "picture", "12 s SSTV frame, Y/C colour", 1200, 0, "SSTV", {
    nativeId: "robot36",
    note: "Picture mode, outside the data-mode list; kept because the modem works.",
  }),
  info("robot72", "Robot 72", "picture", "24 s SSTV frame, Y/C colour", 1200, 0, "SSTV", {
    nativeId: "robot72",
  }),
  info("martin1", "Martin 1", "picture", "114 s SSTV frame, G-B-R", 1200, 0, "SSTV", {
    nativeId: "martin1",
  }),
  info("martin2", "Martin 2", "picture", "58 s SSTV frame, G-B-R", 1200, 0, "SSTV", {
    nativeId: "martin2",
  }),
  info("scottie1", "Scottie 1", "picture", "110 s SSTV frame, G-B-R", 1200, 0, "SSTV", {
    nativeId: "scottie1",
  }),
  info("scottie2", "Scottie 2", "picture", "71 s SSTV frame, G-B-R", 1200, 0, "SSTV", {
    nativeId: "scottie2",
  }),
  info("scottiedx", "Scottie DX", "picture", "269 s SSTV frame, G-B-R", 1200, 0, "SSTV", {
    nativeId: "scottiedx",
  }),
  info("pd90", "PD90", "picture", "93 s PD frame, Y/C colour", 1200, 0, "SSTV", {
    nativeId: "pd90",
  }),
  info("pd120", "PD120", "picture", "127 s PD frame, Y/C colour", 1200, 0, "SSTV", {
    nativeId: "pd120",
  }),
  info("pd180", "PD180", "picture", "186 s PD frame, Y/C colour", 1200, 0, "SSTV", {
    nativeId: "pd180",
  }),
];

export const MODE_INFOS: ModeInfo[] = [
  ...WSJTX,
  ...CHAT,
  ...MODERN,
  ...RX,
  ...KEYBOARD,
  ...PICTURE,
];

const BY_ID = new Map(MODE_INFOS.map((m) => [m.id, m]));

export function modeInfoById(id: string): ModeInfo {
  return BY_ID.get(id) ?? (BY_ID.get("psk31") as ModeInfo);
}

export function isNative(m: ModeInfo): boolean {
  return m.nativeId !== undefined;
}

export function availability(m: ModeInfo): Availability {
  if (m.nativeId) return "native";
  if (m.family === "rx") return "rx";
  if (m.family === "modern") return "external";
  return "catalog";
}

export const FAMILY_META: Record<ModeFamily, { name: string; blurb: string }> = {
  wsjtx: {
    name: "WSJT-X family",
    blurb: "Timed weak-signal modes: fixed slots, machine decode.",
  },
  keyboard: {
    name: "Keyboard modes",
    blurb: "The fldigi family — type and read, character by character.",
  },
  hell: {
    name: "Hellschreiber",
    blurb: "Glyphs keyed as tones, readable by eye on the waterfall.",
  },
  chat: {
    name: "JS8Call",
    blurb: "Keyboard chat and store-and-forward over the FT8 waveform.",
  },
  modern: {
    name: "New 2025–26",
    blurb: "Recently adopted HF data modes.",
  },
  rx: {
    name: "Receive only",
    blurb: "Modes with no transmit path in this build.",
  },
  picture: {
    name: "Picture (extra)",
    blurb: "SSTV, outside the data-mode list but fully implemented here.",
  },
};

/** Modes in the catalogue with a working modulator/demodulator here. */
export const NATIVE_INFOS: ModeInfo[] = MODE_INFOS.filter(isNative);

/**
 * The only source of mode counts in the app. Every screen reads these values,
 * so the sidebar, dashboard and catalogue cannot drift apart again.
 */
export const MODE_TOTALS = {
  total: MODE_INFOS.length,
  data: MODE_INFOS.filter((m) => m.family !== "picture").length,
  picture: MODE_INFOS.filter((m) => m.family === "picture").length,
  nativeTotal: NATIVE_INFOS.length,
  nativeData: NATIVE_INFOS.filter((m) => m.family !== "picture").length,
  nativePicture: NATIVE_INFOS.filter((m) => m.family === "picture").length,
} as const;
