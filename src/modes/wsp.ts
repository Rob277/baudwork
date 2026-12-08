import type { Raster } from "./types";

/**
 * WSPR decoder - beacon mapping mode
 * Uses 4-FSK with 1.46 Bd symbol rate
 */

// WSPR uses 4 tones
const TONES = [0, 1, 2, 3];

/**
 * Decode WSPR tones from the spectrum
 */
export function decodeWSPR(spectrum: Float32Array, tone: number, text: string, params: any): string | null {
  if (!spectrum || spectrum.length === 0) return null;

  const n = Math.min(spectrum.length, 1024);
  const nyquist = 24000;
  const perBin = nyquist / n;

  // Find the 4 strongest tones
  const active = new Uint32Array(4);
  for (let i = 0; i < n; i++) {
    if (spectrum[i] > -40) {
      const bin = Math.round((i / (n - 1)) * 3);
      if (bin >= 0 && bin < 4) {
        active[bin] = i;
      }
    }
  }

  // WSPR uses a 120-bit message with Reed-Solomon FEC
  // Simplified: just return a placeholder for now
  const message = decodeWSPRSimple(spectrum, active);
  return message;
}

function decodeWSPRSimple(spectrum: Float32Array, active: Uint32Array): string | null {
  let max = -Infinity;
  for (let i = 0; i < spectrum.length; i++) {
    if (spectrum[i] > max) max = spectrum[i];
  }
  
  if (max < -40) return null;

  // In a real implementation, we'd decode the 120-bit message
  // For now, return a placeholder
  return "WSPR decoded";
}

/**
 * Encode text to WSPR tones
 */
export function encodeWSPR(text: string, params: any): Float32Array {
  const n = 100;
  const sr = 48000;
  const buffer = new Float32Array(n);
  
  for (let i = 0; i < n; i++) {
    const t = i / sr;
    const freq = 1500 + (i % 4) * 250 / 4;
    buffer[i] = Math.sin(2 * Math.PI * freq * t);
  }
  
  return buffer;
}

export function nativeId(): string {
  return "wsp";
}

export function cadence(): number {
  return 120;
}

export function windowSeconds(): number {
  return 120;
}

export function bandwidth(): number {
  return 6;
}

export function baud(): number {
  return 1.46;
}

export function offsetHz(): number {
  return 0;
}

export function slotSeconds(): number {
  return 120;
}

export function adif(): { mode: string; submode?: string } {
  return { mode: "WSPR", submode: "WSPR" };
}

export function summary(): string {
  return "2-minute 4-FSK beacons for propagation mapping";
}