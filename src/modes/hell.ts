import { SR, rampGain, absSignal, onePoleLowpass, peak, clamp } from "./dsp";
import { HELL_FONT } from "./codecs";
import type { DecodeResult, ModeParam, ModeSpec, ParamValues, Raster } from "./types";

/** Feld Hell: 5x7 glyphs, one column at a time, 14 pixels per column. */
const COLS = 7; // 5 glyph columns + 2 blank between characters
const ROWS = 14; // each of the 7 rows is sent twice
const GLYPH_ROWS = 7;

export function hellEncode(text: string, p: ParamValues): Float32Array {
  const baud = p.baud ?? 122.5; // pixels per second
  const tone = p.tone ?? 1500;
  const pixel = 1 / baud;
  const totalPixels = text.length * COLS * ROWS;
  const perPixel = pixel * SR;
  // A few blank pixels of tail: a receiver that lands late on the pixel clock
  // would otherwise lose the final column and with it the last character.
  const out = new Float32Array(Math.ceil(totalPixels * perPixel) + Math.round(perPixel * 3));
  const ramp = Math.max(2, Math.round(0.0015 * SR));

  let at = 0;
  for (const raw of text.toUpperCase()) {
    const glyph = HELL_FONT[raw] ?? HELL_FONT["?"];
    for (let col = 0; col < COLS; col++) {
      for (let row = 0; row < ROWS; row++) {
        const bit = col < 5 ? (glyph[row >> 1] >> (4 - col)) & 1 : 0;
        const len = Math.round(perPixel);
        if (bit) {
          for (let i = 0; i < len && at + i < out.length; i++) {
            const g = rampGain(i, len, ramp);
            out[at + i] = 0.75 * g * Math.sin((2 * Math.PI * tone * i) / SR);
          }
        }
        at += len;
      }
    }
  }
  return out;
}

/** Match each 7-column cell against the font; returns the best-scoring offset. */
function ocr(raster: Raster): string {
  const cells = Math.floor(raster.width / COLS);
  if (cells === 0) return "";

  const glyphs = Object.entries(HELL_FONT);
  let bestText = "";
  let bestScore = Infinity;

  for (let shift = 0; shift < COLS; shift++) {
    // Only offsets that still hold every cell may compete, otherwise a
    // truncated read scores better simply by having fewer cells to average.
    if (Math.floor((raster.width - shift) / COLS) < cells) continue;
    let text = "";
    let total = 0;
    let used = 0;
    for (let c = 0; c < cells; c++) {
      const x0 = shift + c * COLS;
      let bestCh = "?";
      let bestD = Infinity;
      for (const [ch, glyph] of glyphs) {
        let d = 0;
        for (let r = 0; r < GLYPH_ROWS; r++) {
          for (let col = 0; col < 5; col++) {
            const px = raster.data[r * 2 * raster.width + x0 + col] > 100 ? 1 : 0;
            const bit = (glyph[r] >> (4 - col)) & 1;
            if (px !== bit) d++;
          }
        }
        if (d < bestD) {
          bestD = d;
          bestCh = ch;
        }
      }
      total += bestD;
      used++;
      text += bestD <= 9 ? bestCh : "?";
    }
    if (used === 0) continue;
    const score = total / used;
    if (score < bestScore) {
      bestScore = score;
      bestText = text;
    }
  }
  return bestText;
}

export function hellDecode(audio: Float32Array, p: ParamValues): DecodeResult {
  if (audio.length === 0) return { text: "" };
  const baud = p.baud ?? 122.5;
  const period = SR / baud;
  const env = onePoleLowpass(absSignal(audio), 900, SR, 2);
  const top = peak(env);
  if (top < 0.01) return { text: "" };

  // Pick the sampling phase with the most contrast between ink and paper.
  let bestOffset = 0;
  let bestVar = -1;
  for (let off = 0; off < Math.ceil(period); off++) {
    let sum = 0;
    let sum2 = 0;
    let n = 0;
    for (let k = 0; off + k * period + period / 2 < env.length; k++) {
      const v = env[Math.round(off + k * period + period / 2)];
      sum += v;
      sum2 += v * v;
      n++;
    }
    if (n < 40) continue;
    const mean = sum / n;
    const variance = sum2 / n - mean * mean;
    if (variance > bestVar) {
      bestVar = variance;
      bestOffset = off;
    }
  }

  const vals: number[] = [];
  for (let k = 0; bestOffset + k * period + period / 2 < env.length; k++) {
    vals.push(env[Math.round(bestOffset + k * period + period / 2)]);
  }
  const width = Math.floor(vals.length / ROWS);
  if (width === 0) return { text: "" };

  const data = new Uint8Array(width * ROWS);
  const thr = top * 0.35;
  for (let c = 0; c < width; c++) {
    for (let r = 0; r < ROWS; r++) {
      data[r * width + c] = vals[c * ROWS + r] > thr ? 255 : 0;
    }
  }
  const raster: Raster = { width, height: ROWS, data };
  return { text: clamp(ocr(raster).length, 0, 100000) > 0 ? ocr(raster) : "", raster };
}

function makeHell(id: string, name: string, baud: number): ModeSpec {
  const params: ModeParam[] = [
    { key: "tone", label: "Centre", unit: "Hz", min: 300, max: 2500, step: 10, def: 1500 },
    { key: "baud", label: "Pixel rate", unit: "Bd", min: baud, max: baud, step: 1, def: baud },
  ];
  return {
    id,
    name,
    family: "image",
    summary: "On/off keyed 5x7 text, read by eye or by template match",
    bandwidth: Math.round(baud * 2.4),
    baud,
    params,
    encode: hellEncode,
    decode: hellDecode,
  };
}

export const hellModes: ModeSpec[] = [
  makeHell("hell", "Feld Hell", 122.5),
  makeHell("hell80", "Slow Hell", 80),
  makeHell("hell245", "Hell 245", 245),
];
