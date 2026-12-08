import { SR, clamp, wrapPhase } from "./dsp";
import type { DecodeResult, ModeSpec, Raster } from "./types";

/**
 * Slow-scan television.
 *
 * Timing and colour encoding follow JL Barber N7CXI's "Proposal for SSTV Mode
 * Specifications" (Dayton SSTV forum, 2000): 1200 Hz sync, 1500 Hz black,
 * 2300 Hz white, and the per-mode sync/porch/scan sequence. Robot and PD modes
 * carry Y, R-Y, B-Y per ITU-R BT.601 scaling; Martin and Scottie carry G, B, R.
 */

const SYNC_HZ = 1200;
const BLACK_HZ = 1500;
const WHITE_HZ = 2300;
const VIS_ONE_HZ = 1100;
const VIS_ZERO_HZ = 1300;
const LEADER_HZ = 1900;
/** 800 Hz spread over 255 levels. */
const HZ_PER_LEVEL = (WHITE_HZ - BLACK_HZ) / 255;

type Color = 0 | 1 | 2;

interface Scan {
  offset: number;
  scan: number;
  count: number;
}

type Kind =
  | { type: "rgb"; channels: { offset: number; scan: number; color: Color }[] }
  | { type: "robot36" }
  | { type: "yuv"; y: Scan; ry: Scan; by: Scan };

interface SstvSpec {
  id: string;
  name: string;
  vis: number;
  width: number;
  height: number;
  lineTime: number;
  syncDur: number;
  frameSeconds: number;
  kind: Kind;
}

/* ------------------------------------------------------------- mode table -- */

const scan320 = (offset: number, scan: number, count: number): Scan => ({ offset, scan, count });

const SSTV_MODES: SstvSpec[] = [
  {
    id: "robot36",
    name: "Robot 36",
    vis: 8,
    width: 320,
    height: 240,
    lineTime: 0.15,
    syncDur: 0.009,
    frameSeconds: 36,
    kind: { type: "robot36" },
  },
  {
    id: "robot72",
    name: "Robot 72",
    vis: 12,
    width: 320,
    height: 240,
    lineTime: 0.3,
    syncDur: 0.009,
    frameSeconds: 72,
    kind: {
      type: "yuv",
      y: scan320(0.012, 0.138, 320),
      ry: scan320(0.156, 0.069, 320),
      by: scan320(0.231, 0.069, 320),
    },
  },
  {
    id: "martin1",
    name: "Martin 1",
    vis: 44,
    width: 320,
    height: 256,
    lineTime: 0.446446,
    syncDur: 0.004862,
    frameSeconds: 114.3,
    kind: {
      type: "rgb",
      channels: [
        { offset: 0.005434, scan: 0.146432, color: 1 },
        { offset: 0.152438, scan: 0.146432, color: 2 },
        { offset: 0.299442, scan: 0.146432, color: 0 },
      ],
    },
  },
  {
    id: "martin2",
    name: "Martin 2",
    vis: 40,
    width: 320,
    height: 256,
    lineTime: 0.226798,
    syncDur: 0.004862,
    frameSeconds: 58.06,
    kind: {
      type: "rgb",
      channels: [
        { offset: 0.005434, scan: 0.073216, color: 1 },
        { offset: 0.079222, scan: 0.073216, color: 2 },
        { offset: 0.15301, scan: 0.073216, color: 0 },
      ],
    },
  },
  {
    id: "scottie1",
    name: "Scottie 1",
    vis: 60,
    width: 320,
    height: 256,
    lineTime: 0.42822,
    syncDur: 0.009,
    frameSeconds: 109.6,
    kind: {
      type: "rgb",
      channels: [
        { offset: 0.0105, scan: 0.13824, color: 0 },
        { offset: 0.15024, scan: 0.13824, color: 1 },
        { offset: 0.28998, scan: 0.13824, color: 2 },
      ],
    },
  },
  {
    id: "scottie2",
    name: "Scottie 2",
    vis: 56,
    width: 320,
    height: 256,
    lineTime: 0.277692,
    syncDur: 0.009,
    frameSeconds: 71.1,
    kind: {
      type: "rgb",
      channels: [
        { offset: 0.0105, scan: 0.088064, color: 0 },
        { offset: 0.100064, scan: 0.088064, color: 1 },
        { offset: 0.189628, scan: 0.088064, color: 2 },
      ],
    },
  },
  {
    id: "scottiedx",
    name: "Scottie DX",
    vis: 76,
    width: 320,
    height: 256,
    lineTime: 1.0503,
    syncDur: 0.009,
    frameSeconds: 268.9,
    kind: {
      type: "rgb",
      channels: [
        { offset: 0.0105, scan: 0.3456, color: 0 },
        { offset: 0.3576, scan: 0.3456, color: 1 },
        { offset: 0.7047, scan: 0.3456, color: 2 },
      ],
    },
  },
  {
    id: "pd90",
    name: "PD90",
    vis: 99,
    width: 320,
    height: 256,
    lineTime: 0.36256,
    syncDur: 0.02,
    frameSeconds: 92.8,
    kind: {
      type: "yuv",
      y: scan320(0.02208, 0.17024, 320),
      ry: scan320(0.19232, 0.08512, 160),
      by: scan320(0.27744, 0.08512, 160),
    },
  },
  {
    id: "pd120",
    name: "PD120",
    vis: 95,
    width: 640,
    height: 480,
    lineTime: 0.26528,
    syncDur: 0.02,
    frameSeconds: 127.3,
    kind: {
      type: "yuv",
      y: scan320(0.02208, 0.1216, 640),
      ry: scan320(0.14368, 0.0608, 320),
      by: scan320(0.20448, 0.0608, 320),
    },
  },
  {
    id: "pd180",
    name: "PD180",
    vis: 96,
    width: 640,
    height: 480,
    lineTime: 0.38816,
    syncDur: 0.02,
    frameSeconds: 186.3,
    kind: {
      type: "yuv",
      y: scan320(0.02208, 0.18304, 640),
      ry: scan320(0.20512, 0.09152, 320),
      by: scan320(0.29616, 0.09152, 320),
    },
  },
];

/* ------------------------------------------------------------- colour math -- */

function rgbToYuv(r: number, g: number, b: number): [number, number, number] {
  const y = 16.0 + 0.003906 * (65.738 * r + 129.057 * g + 25.064 * b);
  const ry = 128.0 + 0.003906 * (112.439 * r - 94.154 * g - 18.285 * b);
  const by = 128.0 + 0.003906 * (-37.945 * r - 74.494 * g + 112.439 * b);
  return [y, ry, by];
}

function yuvToRgb(y: number, ry: number, by: number): [number, number, number] {
  const yy = y - 16;
  const rr = ry - 128;
  const bb = by - 128;
  return [
    clamp(0.003906 * (298.082 * yy + 408.583 * rr), 0, 255),
    clamp(0.003906 * (298.082 * yy - 100.291 * bb - 208.12 * rr), 0, 255),
    clamp(0.003906 * (298.082 * yy + 516.411 * bb), 0, 255),
  ];
}

/* ------------------------------------------------------------------ writer -- */

interface Writer {
  tone(freq: number, seconds: number): void;
  scan(values: Float32Array, seconds: number): void;
  done(): Float32Array;
}

function makeWriter(totalSeconds: number): Writer {
  const buf = new Float32Array(Math.ceil(totalSeconds * SR) + SR);
  let at = 0;
  let phase = 0;

  return {
    tone(freq: number, seconds: number) {
      const n = Math.round(seconds * SR);
      const inc = (2 * Math.PI * freq) / SR;
      for (let i = 0; i < n && at < buf.length; i++) {
        phase += inc;
        buf[at++] = 0.7 * Math.sin(phase);
      }
    },
    scan(values: Float32Array, seconds: number) {
      const n = Math.round(seconds * SR);
      const count = values.length;
      if (count === 0) return;
      for (let i = 0; i < n && at < buf.length; i++) {
        const j = Math.min(count - 1, Math.floor((i * count) / n));
        phase += (2 * Math.PI * (BLACK_HZ + values[j] * HZ_PER_LEVEL)) / SR;
        buf[at++] = 0.7 * Math.sin(phase);
      }
    },
    done() {
      return buf.subarray(0, at);
    },
  };
}

function writeVis(w: Writer, code: number): void {
  w.tone(LEADER_HZ, 0.3);
  w.tone(SYNC_HZ, 0.01);
  w.tone(LEADER_HZ, 0.3);
  w.tone(SYNC_HZ, 0.03);
  let ones = 0;
  for (let i = 0; i < 7; i++) {
    const bit = (code >> i) & 1;
    ones += bit;
    w.tone(bit ? VIS_ONE_HZ : VIS_ZERO_HZ, 0.03);
  }
  w.tone(ones % 2 ? VIS_ONE_HZ : VIS_ZERO_HZ, 0.03); // even parity
  w.tone(SYNC_HZ, 0.03);
}

/* ------------------------------------------------------------- source image -- */

interface Planes {
  r: Float32Array;
  g: Float32Array;
  b: Float32Array;
}

function toPlanes(image: Raster, w: number, h: number): Planes {
  const r = new Float32Array(w * h);
  const g = new Float32Array(w * h);
  const b = new Float32Array(w * h);
  const ch = image.channels ?? 1;
  for (let y = 0; y < h; y++) {
    const sy = Math.min(image.height - 1, Math.floor((y * image.height) / h));
    for (let x = 0; x < w; x++) {
      const sx = Math.min(image.width - 1, Math.floor((x * image.width) / w));
      const at = y * w + x;
      if (ch === 3) {
        const s = (sy * image.width + sx) * 3;
        r[at] = image.data[s];
        g[at] = image.data[s + 1];
        b[at] = image.data[s + 2];
      } else {
        const v = image.data[sy * image.width + sx];
        r[at] = v;
        g[at] = v;
        b[at] = v;
      }
    }
  }
  return { r, g, b };
}

function toYuvPlanes(image: Raster, w: number, h: number) {
  const { r, g, b } = toPlanes(image, w, h);
  const y = new Float32Array(w * h);
  const ry = new Float32Array(w * h);
  const by = new Float32Array(w * h);
  for (let i = 0; i < w * h; i++) {
    const [yy, rr, bb] = rgbToYuv(r[i], g[i], b[i]);
    y[i] = yy;
    ry[i] = rr;
    by[i] = bb;
  }
  return { y, ry, by };
}

/* ------------------------------------------------------------------ encode -- */

export function sstvEncode(image: Raster, spec: SstvSpec): Float32Array {
  const total = 0.94 + spec.height * spec.lineTime + 0.05;
  const wr = makeWriter(total);
  writeVis(wr, spec.vis);

  const W = spec.width;
  const H = spec.height;
  const rgb = toPlanes(image, W, H);

  if (spec.kind.type === "rgb") {
    const channels = [...spec.kind.channels].sort((a, b) => a.offset - b.offset);
    for (let y = 0; y < H; y++) {
      let cursor = 0;
      wr.tone(SYNC_HZ, spec.syncDur);
      cursor = spec.syncDur;
      for (const ch of channels) {
        if (ch.offset > cursor) wr.tone(BLACK_HZ, ch.offset - cursor);
        const plane = ch.color === 0 ? rgb.r : ch.color === 1 ? rgb.g : rgb.b;
        wr.scan(plane.subarray(y * W, (y + 1) * W), ch.scan);
        cursor = ch.offset + ch.scan;
      }
      if (cursor < spec.lineTime) wr.tone(BLACK_HZ, spec.lineTime - cursor);
    }
    return wr.done();
  }

  if (spec.kind.type === "robot36") {
    const { y: yp, ry, by } = toYuvPlanes(image, W, H);
    for (let y = 0; y < H; y++) {
      const even = y % 2 === 0;
      wr.tone(SYNC_HZ, spec.syncDur);
      wr.tone(BLACK_HZ, 0.003);
      wr.scan(yp.subarray(y * W, (y + 1) * W), 0.088);
      wr.tone(even ? BLACK_HZ : WHITE_HZ, 0.0045);
      wr.tone(LEADER_HZ, 0.0015);
      const chroma = even ? ry : by;
      wr.scan(chroma.subarray(y * W, (y + 1) * W), 0.044);
    }
    return wr.done();
  }

  // Robot 72 and the PD family: Y, R-Y, B-Y within one line.
  const spec2 = spec.kind;
  const luma = toYuvPlanes(image, W, H);
  const chroma = toYuvPlanes(image, spec2.ry.count, H);

  for (let y = 0; y < H; y++) {
    wr.tone(SYNC_HZ, spec.syncDur);
    wr.tone(BLACK_HZ, spec2.y.offset - spec.syncDur);
    wr.scan(luma.y.subarray(y * W, (y + 1) * W), spec2.y.scan);

    if (spec.id === "robot72") {
      wr.tone(BLACK_HZ, 0.0045);
      wr.tone(LEADER_HZ, 0.0015);
    }
    const cw = spec2.ry.count;
    wr.scan(
      chroma.ry.subarray(y * cw, (y + 1) * cw),
      spec2.ry.scan,
    );
    if (spec.id === "robot72") {
      wr.tone(WHITE_HZ, 0.0045);
      wr.tone(LEADER_HZ, 0.0015);
    }
    wr.scan(
      chroma.by.subarray(y * cw, (y + 1) * cw),
      spec2.by.scan,
    );
  }
  return wr.done();
}

/* ------------------------------------------------------------------ decode -- */

/** Analytic signal via a short Hilbert FIR, then differentiate the phase. */
function discriminate(audio: Float32Array): Float32Array {
  const N = 21;
  const M = (N - 1) / 2;
  const h = new Float32Array(N);
  for (let k = 0; k < N; k++) {
    const d = k - M;
    const hilbert = d !== 0 && Math.abs(d) % 2 === 1 ? 2 / (Math.PI * d) : 0;
    const window = 0.54 - 0.46 * Math.cos((2 * Math.PI * k) / (N - 1));
    h[k] = hilbert * window;
  }

  const out = new Float32Array(audio.length);
  let prev = 0;
  for (let t = M; t < audio.length - M; t++) {
    let q = 0;
    for (let k = 0; k < N; k++) q += h[k] * audio[t + M - k];
    const phase = Math.atan2(q, audio[t]);
    out[t] = (wrapPhase(phase - prev) * SR) / (2 * Math.PI);
    prev = phase;
  }
  return out;
}

/** Leading edges of sync-frequency runs, in samples. */
function findSyncs(freq: Float32Array): number[] {
  const syncs: number[] = [];
  const threshold = 1380;
  const minSamples = Math.round(0.003 * SR);
  let inSync = false;
  let start = 0;
  for (let i = 22; i < freq.length; i++) {
    const low = freq[i] > 0 && freq[i] < threshold;
    if (low && !inSync) {
      inSync = true;
      start = i;
    } else if (!low && inSync) {
      if (i - start >= minSamples) syncs.push(start);
      inSync = false;
    }
  }
  return syncs;
}

/**
 * The origin is the earliest sync pulse that sits on the line grid the most
 * pulses agree with. The VIS header also emits 1200 Hz pulses, but they never
 * line up with the picture's sync grid, so they cannot win this count.
 */
function pickOrigin(cands: number[], lineSamples: number): number {
  if (cands.length < 3) return -1;
  let bestOrigin = -1;
  let bestScore = 0;
  for (const c of cands) {
    let score = 0;
    for (const other of cands) {
      const k = (other - c) / lineSamples;
      if (Math.abs(k - Math.round(k)) < 0.35) score++;
    }
    if (score > bestScore) {
      bestScore = score;
      bestOrigin = c;
    }
  }
  return bestScore >= 3 ? bestOrigin : -1;
}

function sampleScan(
  freq: Float32Array,
  startSample: number,
  scanSeconds: number,
  count: number,
): Float32Array {
  const out = new Float32Array(count);
  const step = (scanSeconds * SR) / count;
  const half = Math.max(1, Math.min(3, Math.floor(step / 2)));
  for (let j = 0; j < count; j++) {
    const centre = Math.round(startSample + (j + 0.5) * step);
    let sum = 0;
    let n = 0;
    for (let d = -half; d <= half; d++) {
      const idx = centre + d;
      if (idx >= 0 && idx < freq.length) {
        sum += freq[idx];
        n++;
      }
    }
    out[j] = n ? sum / n : 0;
  }
  return out;
}

const toByte = (hz: number): number => clamp((hz - BLACK_HZ) / HZ_PER_LEVEL, 0, 255);

/** Sample a scan window and convert its tones straight to 0-255 levels. */
function scanBytes(
  freq: Float32Array,
  startSample: number,
  scanSeconds: number,
  count: number,
): Float32Array {
  const values = sampleScan(freq, startSample, scanSeconds, count);
  for (let i = 0; i < values.length; i++) values[i] = toByte(values[i]);
  return values;
}

export function sstvDecode(audio: Float32Array, spec: SstvSpec): DecodeResult {
  if (audio.length < SR * 2) return { text: "" };
  const freq = discriminate(audio);
  const lineSamples = spec.lineTime * SR;
  const cands = findSyncs(freq);
  const origin = pickOrigin(cands, lineSamples);
  if (origin < 0) return { text: "" };

  const starts = new Map<number, number>();
  for (const c of cands) {
    const index = Math.round((c - origin) / lineSamples);
    if (index >= 0 && index < spec.height && !starts.has(index)) starts.set(index, c);
  }

  const W = spec.width;
  const H = spec.height;
  const data = new Uint8Array(W * H * 3);

  const lineStart = (y: number): number => starts.get(y) ?? origin + y * lineSamples;

  if (spec.kind.type === "rgb") {
    const channels = spec.kind.channels;
    for (let y = 0; y < H; y++) {
      const t = lineStart(y);
      for (const ch of channels) {
        const vals = sampleScan(freq, t + ch.offset * SR, ch.scan, W);
        for (let x = 0; x < W; x++) {
          data[(y * W + x) * 3 + ch.color] = toByte(vals[x]);
        }
      }
    }
    return { text: "", raster: { width: W, height: H, data, channels: 3 } };
  }

  // YUV families: luma every line, chroma per line or alternating (Robot 36).
  const yPlane = new Float32Array(W * H);
  const ryPlane = new Float32Array(W * H);
  const byPlane = new Float32Array(W * H);
  if (spec.kind.type === "robot36") {
    for (let y = 0; y < H; y++) {
      const t = lineStart(y);
      yPlane.set(scanBytes(freq, t + 0.012 * SR, 0.088, W), y * W);
      const chroma = scanBytes(freq, t + 0.106 * SR, 0.044, W);
      if (y % 2 === 0) ryPlane.set(chroma, y * W);
      else byPlane.set(chroma, y * W);
    }
    // Each half of the line pair carries one chroma axis; share it with its
    // partner line, which is what makes Robot 36 4:2:0.
    for (let y = 0; y < H; y++) {
      if (y % 2 === 0) {
        if (y + 1 < H) ryPlane.copyWithin((y + 1) * W, y * W, y * W + W);
      } else {
        byPlane.copyWithin((y - 1) * W, y * W, y * W + W);
      }
    }
  } else {
    const kind = spec.kind;
    for (let y = 0; y < H; y++) {
      const t = lineStart(y);
      yPlane.set(scanBytes(freq, t + kind.y.offset * SR, kind.y.scan, W), y * W);
      const cw = kind.ry.count;
      const ry = scanBytes(freq, t + kind.ry.offset * SR, kind.ry.scan, cw);
      const by = scanBytes(freq, t + kind.by.offset * SR, kind.by.scan, cw);
      for (let x = 0; x < W; x++) {
        const cx = Math.min(cw - 1, Math.floor((x * cw) / W));
        ryPlane[y * W + x] = ry[cx];
        byPlane[y * W + x] = by[cx];
      }
    }
  }

  for (let i = 0; i < W * H; i++) {
    const [r, g, b] = yuvToRgb(yPlane[i], ryPlane[i], byPlane[i]);
    data[i * 3] = r;
    data[i * 3 + 1] = g;
    data[i * 3 + 2] = b;
  }
  return { text: "", raster: { width: W, height: H, data, channels: 3 } };
}

/* -------------------------------------------------------------------- spec -- */

function makeMode(spec: SstvSpec): ModeSpec {
  return {
    id: spec.id,
    name: spec.name,
    family: "image",
    summary: `${spec.width}x${spec.height}, VIS ${spec.vis}${spec.id.startsWith("robot") || spec.id.startsWith("pd") ? ", Y/C" : ", G-B-R"}`,
    bandwidth: 1200,
    baud: 0,
    params: [],
    image: true,
    frameSeconds: spec.frameSeconds,
    windowSeconds: Math.round(spec.frameSeconds) + 4,
    cadence: 3000,
    encode: () => new Float32Array(0),
    decode: (audio) => sstvDecode(audio, spec),
    encodeImage: (image) => sstvEncode(image, spec),
  };
}

export const sstvModes: ModeSpec[] = SSTV_MODES.map(makeMode);
export { SSTV_MODES };
export type { SstvSpec };
