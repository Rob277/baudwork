import { SR } from "./dsp";
import type { DecodeResult, ModeParam, ModeSpec, ParamValues } from "./types";

/**
 * Olivia MFSK, after the draft specification by Pawel Jalocha SP9VRC.
 *
 *   - MFSK layer: 2^k orthogonal tones, spaced 1/baud apart. The tone spacing
 *     *is* the baud rate (31.25 Hz / 31.25 Bd for the 31.25 baud formats).
 *   - FEC layer: a block is 64 symbols. Each of the k bit planes of the block
 *     is a 64-bit Walsh function carrying one 7-bit character: 6 bits select
 *     the Walsh function, the 7th inverts it (rate 7/64).
 *   - The planes are diagonally interleaved and each is scrambled with a
 *     rotation of the 64-bit sequence below, so one bad symbol damages one bit
 *     of each character rather than all of one.
 *
 * Reference: ARRL "Draft Specification For The Olivia HF Transmission System".
 */

const BLOCK = 64;
const SCRAMBLE = 0xe257e6d0291574ecn;
const MASK64 = (1n << 64n) - 1n;

function popcount(x: number): number {
  let n = 0;
  for (let v = x; v; v &= v - 1) n++;
  return n;
}

function rotateRight(x: bigint, by: number): bigint {
  const n = BigInt(((by % 64) + 64) % 64);
  if (n === 0n) return x;
  return ((x >> n) | (x << (64n - n))) & MASK64;
}

function gray(v: number): number {
  return v ^ (v >> 1);
}

function grayInverse(v: number): number {
  let n = v;
  for (let shift = 1; shift < 32; shift <<= 1) n ^= n >> shift;
  return n;
}

/** k characters -> 64 tone numbers. */
function encodeBlock(codes: number[], k: number): number[] {
  const words: bigint[] = [];
  for (let j = 0; j < k; j++) {
    const code = codes[j] & 0x7f;
    const index = code & 63;
    const invert = (code & 64) !== 0;
    let bits = 0n;
    for (let i = 0; i < BLOCK; i++) {
      const b = (popcount(index & i) & 1) ^ (invert ? 1 : 0);
      if (b) bits |= 1n << BigInt(i);
    }
    words.push(bits ^ rotateRight(SCRAMBLE, 13 * j));
  }

  // Diagonal interleave: symbol i carries bit m of character (m - i) mod k.
  const tones: number[] = new Array(BLOCK);
  for (let i = 0; i < BLOCK; i++) {
    let value = 0;
    for (let m = 0; m < k; m++) {
      const j = ((m - i) % k + k) % k;
      if ((words[j] >> BigInt(i)) & 1n) value |= 1 << m;
    }
    tones[i] = gray(value);
  }
  return tones;
}

/** Correlation of a 64-bit word against the Walsh functions; returns 7 bits. */
function decodeWord(word: bigint): { ch: number; quality: number } {
  const v = new Float64Array(BLOCK);
  for (let i = 0; i < BLOCK; i++) {
    v[i] = (word >> BigInt(i)) & 1n ? -1 : 1;
  }
  // Fast Walsh-Hadamard transform: v[u] becomes the correlation with function u.
  for (let len = 1; len < BLOCK; len <<= 1) {
    for (let base = 0; base < BLOCK; base += len << 1) {
      for (let j = 0; j < len; j++) {
        const a = v[base + j];
        const b = v[base + j + len];
        v[base + j] = a + b;
        v[base + j + len] = a - b;
      }
    }
  }
  let best = 0;
  let index = 0;
  for (let i = 0; i < BLOCK; i++) {
    const m = Math.abs(v[i]);
    if (m > best) {
      best = m;
      index = i;
    }
  }
  return { ch: v[index] >= 0 ? index : index + 64, quality: best / BLOCK };
}

interface Demodulated {
  tones: number[];
  conf: Float32Array;
}

/** One tone decision per symbol, plus how dominant the winning tone was. */
function demodulate(
  audio: Float32Array,
  first: number,
  spacing: number,
  nTones: number,
  symLen: number,
  shiftHz: number,
): Demodulated {
  const nSym = Math.floor(audio.length / symLen);
  const tones: number[] = new Array(Math.max(0, nSym));
  const conf = new Float32Array(Math.max(0, nSym));

  const cosT: Float32Array[] = [];
  const sinT: Float32Array[] = [];
  for (let t = 0; t < nTones; t++) {
    const f = first + t * spacing + shiftHz;
    const c = new Float32Array(symLen);
    const s = new Float32Array(symLen);
    for (let j = 0; j < symLen; j++) {
      const ph = (2 * Math.PI * f * j) / SR;
      c[j] = Math.cos(ph);
      s[j] = Math.sin(ph);
    }
    cosT.push(c);
    sinT.push(s);
  }

  for (let sym = 0; sym < nSym; sym++) {
    const start = sym * symLen;
    let best = -1;
    let bestTone = 0;
    let sum = 0;
    for (let t = 0; t < nTones; t++) {
      const c = cosT[t];
      const s = sinT[t];
      let re = 0;
      let im = 0;
      for (let j = 0; j < symLen; j++) {
        const x = audio[start + j];
        re += x * c[j];
        im += x * s[j];
      }
      const power = re * re + im * im;
      sum += power;
      if (power > best) {
        best = power;
        bestTone = t;
      }
    }
    tones[sym] = bestTone;
    const mean = sum / nTones;
    conf[sym] = best > 1e-18 ? (best - mean) / best : 0;
  }
  return { tones, conf };
}

function decodeAt(
  tones: number[],
  conf: Float32Array,
  k: number,
  offset: number,
  maxBlocks: number,
): { codes: number[]; quality: number } {
  const available = Math.floor((tones.length - offset) / BLOCK);
  const blocks = Math.min(available, maxBlocks);
  const codes: number[] = [];
  let quality = 0;
  let words = 0;

  for (let b = 0; b < blocks; b++) {
    const base = offset + b * BLOCK;
    let symbolConf = 0;
    for (let i = 0; i < BLOCK; i++) symbolConf += conf[base + i];
    if (symbolConf / BLOCK < 0.45) continue;

    const values: number[] = new Array(BLOCK);
    for (let i = 0; i < BLOCK; i++) values[i] = grayInverse(tones[base + i]);

    for (let j = 0; j < k; j++) {
      let word = 0n;
      for (let i = 0; i < BLOCK; i++) {
        if ((values[i] >> ((i + j) % k)) & 1) word |= 1n << BigInt(i);
      }
      const result = decodeWord(word ^ rotateRight(SCRAMBLE, 13 * j));
      quality += result.quality;
      words++;
      if (result.ch >= 8 && result.ch < 127) codes.push(result.ch);
    }
  }
  return { codes, quality: words ? quality / words : 0 };
}

export function oliviaEncode(
  text: string,
  p: ParamValues,
  nTones: number,
  bandwidth: number,
): Float32Array {
  const k = Math.round(Math.log2(nTones));
  const spacing = bandwidth / nTones;
  const symLen = Math.round(SR / spacing);
  const centre = p.tone ?? 1500;

  const codes: number[] = [];
  for (const ch of text) {
    const c = ch.charCodeAt(0);
    codes.push(c > 126 ? 46 : c);
  }
  while (codes.length % k !== 0) codes.push(0);
  if (codes.length === 0) return new Float32Array(0);

  const tones: number[] = [];
  for (let b = 0; b < codes.length / k; b++) {
    tones.push(...encodeBlock(codes.slice(b * k, b * k + k), k));
  }

  const first = centre - bandwidth / 2 + spacing / 2;
  const out = new Float32Array(tones.length * symLen);
  const taper = Math.max(4, Math.round(symLen * 0.15));
  let phase = 0;

  for (let s = 0; s < tones.length; s++) {
    const inc = (2 * Math.PI * (first + tones[s] * spacing)) / SR;
    for (let j = 0; j < symLen; j++) {
      phase += inc;
      let g = 1;
      if (j < taper) g = 0.5 - 0.5 * Math.cos((Math.PI * j) / taper);
      else if (j > symLen - taper) g = 0.5 - 0.5 * Math.cos((Math.PI * (symLen - j)) / taper);
      out[s * symLen + j] = 0.75 * g * Math.sin(phase);
    }
  }
  return out;
}

export function oliviaDecode(
  audio: Float32Array,
  p: ParamValues,
  nTones: number,
  bandwidth: number,
): DecodeResult {
  if (audio.length === 0) return { text: "" };
  const k = Math.round(Math.log2(nTones));
  const spacing = bandwidth / nTones;
  const symLen = Math.round(SR / spacing);
  const nSym = Math.floor(audio.length / symLen);
  if (nSym < BLOCK) return { text: "" };

  const first = (p.tone ?? 1500) - bandwidth / 2 + spacing / 2;

  let picked: Demodulated | null = null;
  let bestOffset = 0;
  let bestScore = 0;

  // Block sync and a little tuning slack: Olivia signals arrive mistuned, and
  // the block boundary is invisible until the Walsh layer agrees.
  for (const shiftHz of [-spacing / 4, 0, spacing / 4]) {
    const d = demodulate(audio, first, spacing, nTones, symLen, shiftHz);
    for (let offset = 0; offset < BLOCK; offset++) {
      if (Math.floor((nSym - offset) / BLOCK) < 1) continue;
      const score = decodeAt(d.tones, d.conf, k, offset, 2).quality;
      if (score > bestScore) {
        bestScore = score;
        bestOffset = offset;
        picked = d;
      }
    }
  }

  if (!picked || bestScore < 0.45) return { text: "" };

  const full = decodeAt(picked.tones, picked.conf, k, bestOffset, Number.POSITIVE_INFINITY);
  let text = "";
  for (const code of full.codes) text += String.fromCharCode(code);
  return { text: text.trim() };
}

function makeOlivia(
  id: string,
  name: string,
  nTones: number,
  bandwidth: number,
): ModeSpec {
  const spacing = bandwidth / nTones;
  const params: ModeParam[] = [
    { key: "tone", label: "Centre", unit: "Hz", min: 300, max: 2500, step: 5, def: 1500 },
  ];
  return {
    id,
    name,
    family: "keyboard",
    summary: `${nTones} tones over ${bandwidth} Hz, Walsh FEC`,
    bandwidth,
    baud: spacing,
    params,
    cadence: 900,
    encode: (text, p) => oliviaEncode(text, p, nTones, bandwidth),
    decode: (audio, p) => oliviaDecode(audio, p, nTones, bandwidth),
  };
}

/** The six Olivia formats that are actually in use on the air. */
export const oliviaModes: ModeSpec[] = [
  makeOlivia("olivia4_125", "Olivia 4/125", 4, 125),
  makeOlivia("olivia8_250", "Olivia 8/250", 8, 250),
  makeOlivia("olivia8_500", "Olivia 8/500", 8, 500),
  makeOlivia("olivia16_500", "Olivia 16/500", 16, 500),
  makeOlivia("olivia16_1000", "Olivia 16/1000", 16, 1000),
  makeOlivia("olivia32_1000", "Olivia 32/1000", 32, 1000),
];
