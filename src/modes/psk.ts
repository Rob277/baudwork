import { SR, absSignal, onePoleLowpass, peak, wrapPhase } from "./dsp";
import { VARICODE, VARICODE_REVERSE } from "./codecs";
import type { DecodeResult, ModeParam, ModeSpec, ParamValues } from "./types";

/** Varicode text -> bit stream (code bits then the "00" separator). */
export function varicodeBits(text: string): number[] {
  const bits: number[] = [];
  for (const ch of text) {
    const code = VARICODE[ch.charCodeAt(0)] ?? VARICODE[0x3f];
    for (const b of code) bits.push(b === "1" ? 1 : 0);
    bits.push(0, 0);
  }
  return bits;
}

export function varicodeText(bits: number[]): string {
  let text = "";
  let acc = "";
  for (const bit of bits) {
    acc += bit ? "1" : "0";
    if (acc.endsWith("00")) {
      const code = acc.slice(0, -2);
      if (code.length > 0 && code.length <= 10) {
        const ch = VARICODE_REVERSE[code];
        if (ch) text += ch;
      }
      acc = "";
    }
    if (acc.length > 12) acc = "";
  }
  return text;
}

export function pskEncode(text: string, p: ParamValues): Float32Array {
  const baud = p.baud ?? 31.25;
  const tone = p.tone ?? 1500;
  // A short idle carrier ahead of the data. A differential detector needs a
  // reference symbol to compare the first bit against, and real PSK31
  // transmitters key up into a run of zeros for exactly this reason.
  const bits = [...new Array<number>(8).fill(0), ...varicodeBits(text)];
  const sps = SR / baud;
  const out = new Float32Array(Math.ceil(bits.length * sps + sps));
  let phase = 0;

  for (let k = 0; k < bits.length; k++) {
    if (bits[k]) phase += Math.PI; // differential BPSK: 180 deg on a 1
    const start = Math.round(k * sps);
    const len = Math.round((k + 1) * sps) - start;
    for (let j = 0; j < len && start + j < out.length; j++) {
      // Cosine-shaped amplitude: the envelope passes through zero between
      // symbols, which is what keeps PSK31 narrow despite the phase jumps.
      const shape = Math.sin((Math.PI * (j + 0.5)) / len);
      const carrier = Math.cos((2 * Math.PI * tone * (start + j)) / SR + phase);
      out[start + j] = 0.85 * shape * carrier;
    }
  }
  return out;
}

function symbolPhases(
  audio: Float32Array,
  tone: number,
  sps: number,
  offset: number,
  count: number,
): number[] {
  const phases: number[] = [];
  const cosT: number[] = [];
  const sinT: number[] = [];
  // Correlate over the middle of the symbol: the cosine envelope is near zero
  // at the edges, which would otherwise dominate at high baud rates.
  const inset = Math.max(0, Math.floor(sps * 0.15));
  const len = Math.max(2, Math.round(sps) - inset * 2);
  for (let j = 0; j < len; j++) {
    cosT.push(Math.cos((2 * Math.PI * tone * j) / SR));
    sinT.push(Math.sin((2 * Math.PI * tone * j) / SR));
  }
  for (let k = 0; k < count; k++) {
    const start = Math.round(offset + k * sps) + inset;
    let i = 0;
    let q = 0;
    for (let j = 0; j < len; j++) {
      const idx = start + j;
      if (idx < 0 || idx >= audio.length) break;
      i += audio[idx] * cosT[j];
      q += audio[idx] * sinT[j];
    }
    phases.push(Math.atan2(q, i));
  }
  return phases;
}

export function pskDecode(audio: Float32Array, p: ParamValues): DecodeResult {
  if (audio.length === 0) return { text: "" };
  const baud = p.baud ?? 31.25;
  const tone = p.tone ?? 1500;
  const sps = SR / baud;

  const env = onePoleLowpass(absSignal(audio), 120, SR);
  const top = peak(env);
  if (top < 0.01) return { text: "" };

  let start = 0;
  while (start < env.length && env[start] < top * 0.05) start++;
  let end = env.length - 1;
  while (end > start && env[end] < top * 0.05) end--;
  const span = end - start;
  if (span < sps * 4) return { text: "" };
  const count = Math.floor(span / sps);

  let bestText = "";
  let bestScore = -1e9;

  for (let step = 0; step < 16; step++) {
    const offset = start + (step / 16) * sps;
    const phases = symbolPhases(audio, tone, sps, offset, count);
    const bits: number[] = [];
    for (let k = 1; k < phases.length; k++) {
      const d = Math.abs(wrapPhase(phases[k] - phases[k - 1]));
      bits.push(d > Math.PI / 2 ? 1 : 0);
    }
    const text = varicodeText(bits);
    // Reward readable copy, punish runs of unparseable code words.
    const score = text.length * 3 - Math.max(0, bits.length / 8 - text.length);
    if (score > bestScore) {
      bestScore = score;
      bestText = text;
    }
  }
  return { text: bestText.trim() };
}

function makePsk(id: string, name: string, baud: number, defaultTone = 1500): ModeSpec {
  const params: ModeParam[] = [
    { key: "tone", label: "Carrier", unit: "Hz", min: 300, max: 2800, step: 10, def: defaultTone },
    { key: "baud", label: "Speed", unit: "Bd", min: baud, max: baud, step: 1, def: baud },
  ];
  return {
    id,
    name,
    family: "keyboard",
    summary: "Differential BPSK with Varicode",
    bandwidth: Math.round(baud * 2.6),
    baud,
    params,
    encode: pskEncode,
    decode: pskDecode,
  };
}

export const pskModes: ModeSpec[] = [
  makePsk("psk31", "PSK31", 31.25),
  makePsk("psk63", "PSK63", 62.5),
  makePsk("psk125", "PSK125", 125),
  makePsk("psk250", "PSK250", 250),
  makePsk("psk500", "PSK500", 500),
  // 1000 Bd needs a carrier of an integer number of cycles per symbol; at
  // 1500 Hz (1.5 cycles) a differential detector cannot resolve the phase.
  makePsk("psk1000", "PSK1000", 1000, 2000),
];
