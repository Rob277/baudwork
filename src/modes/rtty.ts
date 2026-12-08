import { SR } from "./dsp";
import {
  BAUDOT_FIGS,
  BAUDOT_LTRS,
  CODE_FIGURES,
  CODE_LETTERS,
  baudotFigure,
  baudotLetter,
} from "./codecs";
import type { DecodeResult, ModeParam, ModeSpec, ParamValues } from "./types";

/** 1.5 stop bits, as standard RTTY sends. */
const STOP_BITS = 1.5;

function charBits(code: number): number[] {
  const bits = [0]; // start bit
  for (let i = 0; i < 5; i++) bits.push((code >> i) & 1); // data, LSB first
  for (let i = 0; i < STOP_BITS; i++) bits.push(1);
  return bits;
}

export function rttyEncode(text: string, p: ParamValues): Float32Array {
  const baud = p.baud ?? 45.45;
  const shift = p.shift ?? 170;
  const tone = p.tone ?? 1500;

  const bits: number[] = [];
  let figures = false;

  for (const ch of text.toUpperCase()) {
    const figuresOnly = ch in CODE_FIGURES && !(ch in CODE_LETTERS);
    if (figuresOnly) {
      if (!figures) {
        bits.push(...charBits(BAUDOT_FIGS));
        figures = true;
      }
      bits.push(...charBits(CODE_FIGURES[ch]));
    } else if (ch in CODE_LETTERS) {
      if (figures) {
        bits.push(...charBits(BAUDOT_LTRS));
        figures = false;
      }
      bits.push(...charBits(CODE_LETTERS[ch]));
    }
  }

  const spb = SR / baud;
  const out = new Float32Array(Math.ceil(bits.length * spb));
  const mark = tone + shift / 2;
  const space = tone - shift / 2;
  let phase = 0;
  for (let i = 0; i < out.length; i++) {
    const bit = bits[Math.min(bits.length - 1, Math.floor(i / spb))];
    phase += (2 * Math.PI * (bit ? mark : space)) / SR;
    out[i] = 0.8 * Math.sin(phase);
  }
  return out;
}

/**
 * Mark-minus-space energy, one value per bit, sampled at the bit centres for a
 * given clock offset. Quadrature mixers at the mark and space tones followed by
 * a one-pole low pass is the classic RTTY discriminator.
 */
function bitLevels(
  audio: Float32Array,
  tone: number,
  shift: number,
  baud: number,
  offset: number,
): Float32Array {
  const mark = tone + shift / 2;
  const space = tone - shift / 2;
  const fc = Math.min(baud * 1.1, shift * 0.4);
  const alpha = 1 - Math.exp((-2 * Math.PI * fc) / SR);
  const spb = SR / baud;
  const nbits = Math.max(0, Math.floor((audio.length - offset) / spb));
  const out = new Float32Array(nbits);
  if (nbits === 0) return out;

  const dm = (2 * Math.PI * mark) / SR;
  const ds = (2 * Math.PI * space) / SR;
  let pmPhase = 0;
  let psPhase = 0;
  let mi = 0, mq = 0, si = 0, sq = 0;

  for (let i = 0; i < audio.length; i++) {
    pmPhase += dm;
    psPhase += ds;
    const x = audio[i];
    mi += alpha * (x * Math.cos(pmPhase) - mi);
    mq += alpha * (x * Math.sin(pmPhase) - mq);
    si += alpha * (x * Math.cos(psPhase) - si);
    sq += alpha * (x * Math.sin(psPhase) - sq);

    const slot = Math.floor((i - offset) / spb);
    if (slot >= 0 && slot < nbits) {
      out[slot] = mi * mi + mq * mq - (si * si + sq * sq);
    }
  }
  return out;
}

function decodeBitStream(levels: Float32Array): number[] {
  const codes: number[] = [];
  let i = 0;
  while (i + 7 < levels.length) {
    if (levels[i] < 0) {
      let code = 0;
      for (let b = 0; b < 5; b++) if (levels[i + 1 + b] > 0) code |= 1 << b;
      if (levels[i + 6] > 0) {
        codes.push(code);
        i += 8;
        continue;
      }
    }
    i++;
  }
  return codes;
}

export function rttyDecode(audio: Float32Array, p: ParamValues): DecodeResult {
  if (audio.length === 0) return { text: "" };
  const baud = p.baud ?? 45.45;
  const shift = p.shift ?? 170;
  const tone = p.tone ?? 1500;
  const spb = SR / baud;

  // Bit clock recovery: the phase that frames the most valid characters wins.
  let best: number[] = [];
  for (let step = 0; step < 16; step++) {
    const codes = decodeBitStream(
      bitLevels(audio, tone, shift, baud, (step / 16) * spb),
    );
    if (codes.length > best.length) best = codes;
  }
  if (best.length === 0) return { text: "" };

  let figures = false;
  let text = "";
  for (const code of best) {
    if (code === BAUDOT_LTRS) {
      figures = false;
    } else if (code === BAUDOT_FIGS) {
      figures = true;
    } else {
      const ch = figures ? baudotFigure(code) : baudotLetter(code);
      if (ch && ch !== "\u0000" && ch !== "\u0007") text += ch;
    }
  }
  return { text };
}

function makeRtty(id: string, name: string, baud: number, shift: number): ModeSpec {
  const params: ModeParam[] = [
    { key: "tone", label: "Centre", unit: "Hz", min: 300, max: 2500, step: 10, def: 1500 },
    { key: "baud", label: "Speed", unit: "Bd", min: baud, max: baud, step: 1, def: baud },
    { key: "shift", label: "Shift", unit: "Hz", min: shift, max: shift, step: 1, def: shift },
  ];
  return {
    id,
    name,
    family: "keyboard",
    summary: `ITA2 Baudot with ${shift} Hz shift`,
    bandwidth: shift * 2,
    baud,
    params,
    encode: rttyEncode,
    decode: rttyDecode,
  };
}

export const rttyModes: ModeSpec[] = [
  makeRtty("rtty45", "RTTY 45", 45.45, 170),
  makeRtty("rtty75", "RTTY 75", 75, 170),
  makeRtty("rtty45w", "RTTY 45 wide", 45.45, 425),
];
