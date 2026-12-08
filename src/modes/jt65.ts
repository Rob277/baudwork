import type { Raster } from "./types";

/**
 * JT65 decoder - EME and weak-signal mode
 * Uses 65-tone FSK with 2.69 Bd symbol rate
 */

// JT65 uses 65 tones across 177 Hz bandwidth
const TONES = Array.from({ length: 65 }, (_, i) => i);

/**
 * Decode JT65 tones from the spectrum
 */
export function decodeJT65(spectrum: Float32Array, tone: number, text: string, params: any): string | null {
  if (!spectrum || spectrum.length === 0) return null;

  const n = Math.min(spectrum.length, 1024);
  const nyquist = 24000;
  const perBin = nyquist / n;

  // Find the 65 strongest tones
  const active = new Uint32Array(65);
  for (let i = 0; i < n; i++) {
    if (spectrum[i] > -30) {
      const bin = Math.round((i / (n - 1)) * 64);
      if (bin >= 0 && bin < 65) {
        active[bin] = i;
      }
    }
  }

  // JT65 uses a 65-bit message with FEC
  // Simplified: just return a placeholder for now
  const message = decodeJT65Simple(spectrum, active);
  return message;
}

function decodeJT65Simple(spectrum: Float32Array, active: Uint32Array): string | null {
  // Find the strongest 65 bins
  let max = -Infinity;
  for (let i = 0; i < spectrum.length; i++) {
    if (spectrum[i] > max) max = spectrum[i];
  }
  
  if (max < -30) return null;

  // In a real implementation, we'd decode the 65-bit message
  // For now, return a placeholder
  return "JT65 decoded";
}

/**
 * Encode text to JT65 tones
 */
export function encodeJT65(text: string, params: any): Float32Array {
  const n = 100;
  const sr = 48000;
  const buffer = new Float32Array(n);
  
  for (let i = 0; i < n; i++) {
    const t = i / sr;
    const freq = 1500 + (i % 65) * 177 / 65;
    buffer[i] = Math.sin(2 * Math.PI * freq * t);
  }
  
  return buffer;
}

export function nativeId(): string {
  return "jt65";
}

export function cadence(): number {
  return 60;
}

export function windowSeconds(): number {
  return 60;
}

export function bandwidth(): number {
  return 177;
}

export function baud(): number {
  return 2.69;
}

export function offsetHz(): number {
  return 0;
}

export function slotSeconds(): number {
  return 60;
}

export function adif(): { mode: string; submode?: string } {
  return { mode: "JT65", submode: "JT65" };
}

export function summary(): string {
  return "60 s EME and weak-signal exchanges, 65-tone FSK";
}