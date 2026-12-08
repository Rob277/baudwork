/** Small DSP helpers shared by the modems. Mono, 12 kHz. */

export const SR = 12000;

export function silence(seconds: number): Float32Array {
  return new Float32Array(Math.max(0, Math.round(seconds * SR)));
}

export function absSignal(x: Float32Array): Float32Array {
  const out = new Float32Array(x.length);
  for (let i = 0; i < x.length; i++) out[i] = Math.abs(x[i]);
  return out;
}

/**
 * One-pole low pass. `passes` cascades identical sections for a steeper skirt,
 * which is enough shaping for envelope and FSK detection work.
 */
export function onePoleLowpass(
  x: Float32Array,
  fc: number,
  sr: number = SR,
  passes = 1,
): Float32Array {
  const alpha = 1 - Math.exp((-2 * Math.PI * fc) / sr);
  let src = x;
  for (let pass = 0; pass < passes; pass++) {
    const out = new Float32Array(src.length);
    let y = 0;
    for (let i = 0; i < src.length; i++) {
      y += alpha * (src[i] - y);
      out[i] = y;
    }
    src = out;
  }
  return src;
}

export function peak(x: Float32Array): number {
  let m = 0;
  for (let i = 0; i < x.length; i++) {
    const v = Math.abs(x[i]);
    if (v > m) m = v;
  }
  return m;
}

export function rms(x: Float32Array): number {
  if (x.length === 0) return 0;
  let s = 0;
  for (let i = 0; i < x.length; i++) s += x[i] * x[i];
  return Math.sqrt(s / x.length);
}

export function normalizePeak(x: Float32Array, target = 0.9): Float32Array {
  const p = peak(x);
  if (p <= 0) return x;
  const g = target / p;
  const out = new Float32Array(x.length);
  for (let i = 0; i < x.length; i++) out[i] = x[i] * g;
  return out;
}

export function median(values: number[]): number {
  if (values.length === 0) return 0;
  const s = [...values].sort((a, b) => a - b);
  return s[Math.floor(s.length / 2)];
}

export function concat(...parts: Float32Array[]): Float32Array {
  let n = 0;
  for (const p of parts) n += p.length;
  const out = new Float32Array(n);
  let at = 0;
  for (const p of parts) {
    out.set(p, at);
    at += p.length;
  }
  return out;
}

/** Raised-cosine envelope so keyed segments do not click. */
export function rampGain(i: number, len: number, ramp: number): number {
  if (ramp <= 0) return 1;
  if (i < ramp) return 0.5 - 0.5 * Math.cos((Math.PI * i) / ramp);
  if (i > len - ramp) return 0.5 - 0.5 * Math.cos((Math.PI * (len - i)) / ramp);
  return 1;
}

/** Wrap a phase difference into (-PI, PI]. */
export function wrapPhase(a: number): number {
  let v = a;
  while (v <= -Math.PI) v += 2 * Math.PI;
  while (v > Math.PI) v -= 2 * Math.PI;
  return v;
}

export function clamp(v: number, lo: number, hi: number): number {
  return v < lo ? lo : v > hi ? hi : v;
}
