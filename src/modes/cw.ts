import { SR, rampGain, onePoleLowpass, absSignal, peak, median, clamp } from "./dsp";
import { MORSE, MORSE_REVERSE } from "./codecs";
import type { DecodeResult, ModeParam, ModeSpec, ParamValues } from "./types";

const RAMP_SECONDS = 0.005;

export const cwParams: ModeParam[] = [
  {
    key: "tone",
    label: "Side tone",
    unit: "Hz",
    min: 300,
    max: 1200,
    step: 10,
    def: 700,
  },
  {
    key: "wpm",
    label: "Speed",
    unit: "wpm",
    min: 5,
    max: 60,
    step: 1,
    def: 22,
  },
];

export function cwEncode(text: string, p: ParamValues): Float32Array {
  const wpm = clamp(p.wpm ?? 22, 5, 60);
  const tone = p.tone ?? 700;
  const unit = 1.2 / wpm; // seconds per dot

  type Seg = { on: boolean; dur: number };
  const segs: Seg[] = [];
  const chars = text.toUpperCase().split("");

  for (const ch of chars) {
    if (ch === " ") {
      // The character gap (3u) was already emitted; 4u more makes 7u.
      segs.push({ on: false, dur: 4 * unit });
      continue;
    }
    const code = MORSE[ch];
    if (!code) continue;
    for (let i = 0; i < code.length; i++) {
      segs.push({ on: true, dur: code[i] === "." ? unit : 3 * unit });
      segs.push({ on: false, dur: i === code.length - 1 ? 3 * unit : unit });
    }
  }

  const total = segs.reduce((sum, s) => sum + s.dur, 0);
  const out = new Float32Array(Math.ceil(total * SR));
  const ramp = Math.round(RAMP_SECONDS * SR);
  let at = 0;

  for (const seg of segs) {
    const len = Math.round(seg.dur * SR);
    if (seg.on) {
      for (let i = 0; i < len && at + i < out.length; i++) {
        const g = rampGain(i, len, ramp);
        out[at + i] = 0.8 * g * Math.sin((2 * Math.PI * tone * i) / SR);
      }
    }
    at += len;
  }
  return out;
}

export function cwDecode(audio: Float32Array, _p: ParamValues): DecodeResult {
  if (audio.length === 0) return { text: "" };
  const env = onePoleLowpass(absSignal(audio), 240, SR, 2);
  const top = peak(env);
  if (top < 0.01) return { text: "" };

  const hi = top * 0.45;
  const lo = top * 0.24;

  type Run = { on: boolean; len: number };
  const runs: Run[] = [];
  let on = false;
  let start = 0;
  for (let i = 0; i < env.length; i++) {
    const v = env[i];
    if (!on && v > hi) {
      if (i > start) runs.push({ on: false, len: i - start });
      on = true;
      start = i;
    } else if (on && v < lo) {
      runs.push({ on: true, len: i - start });
      on = false;
      start = i;
    }
  }
  if (on) runs.push({ on: true, len: env.length - start });

  // Drop the leading gap: it is silence, not a character gap.
  while (runs.length && !runs[0].on) runs.shift();
  if (runs.length === 0) return { text: "" };

  // The dot length is the shortest element on the air. Every character that has
  // more than one element also produces 1u gaps, so take the shortest of both.
  const durs: number[] = [];
  for (let i = 0; i < runs.length; i++) {
    if (runs[i].on) durs.push(runs[i].len / SR);
    else if (i < runs.length - 1) durs.push(runs[i].len / SR);
  }
  const unit = Math.max(0.01, median(durs.slice().sort((a, b) => a - b).slice(0, 3)));

  let morse = "";
  let text = "";
  const flush = (wordGap: boolean) => {
    if (morse) {
      text += MORSE_REVERSE[morse] ?? "?";
      morse = "";
    }
    if (wordGap) text += " ";
  };

  for (const run of runs) {
    const dur = run.len / SR;
    if (run.on) {
      morse += dur > 1.8 * unit ? "-" : ".";
    } else if (dur > 5 * unit) {
      flush(true);
    } else if (dur > 1.8 * unit) {
      flush(false);
    }
  }
  flush(false);
  return { text: text.trim() };
}

export const cwMode: ModeSpec = {
  id: "cw",
  name: "CW",
  family: "keyboard",
  summary: "Morse keying with adaptive speed detection",
  bandwidth: 150,
  baud: 22,
  params: cwParams,
  encode: cwEncode,
  decode: cwDecode,
};
