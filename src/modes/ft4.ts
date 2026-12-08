import type { Raster } from "./types";

/**
 * FT4 decoder - 7.5 s slots for contest-rate exchanges.
 * Similar to FT8 but with a shorter slot time and slightly different FEC/encoding.
 */

// FT4 uses 83 Hz bandwidth
const BANDWIDTH = 83;

/**
 * Decode FT4 tones from the spectrum.
 */
export function decodeFT4(spectrum: Float32Array, tone: number, text: string, params: any): string | null {
  if (!spectrum || spectrum.length === 0) return null;

  const n = Math.min(spectrum.length, 1024);
  const nyquist = 24000;
  const perBin = nyquist / n;

  // Find the 65 strongest tones (same logic as JT65)
  const active = new Uint32Array(65);
  let count = 0;
  for (let i = 0; i < n; i++) {
    if (spectrum[i] > -30 && count < 65) {
      const bin = Math.round((i / (n - 1)) * 64);
      if (bin >= 0 && bin < 65) {
        active[count] = i;
        count++;
      }
    }
  }

  // FT4 uses the same core message structure as JT65/FT8,
  // but the decoding algorithm needs to be tuned for the 7.5s slot.
  // We reuse the simplified decoder.
  const message = decodeFT4Simple(spectrum, active);
  return message;
}

function decodeFT4Simple(spectrum: Float32Array, active: Uint32Array): string | null {
  let max = -Infinity;
  for (let i = 0; i < spectrum.length; i++) {
    if (spectrum[i] > max) max = spectrum[i];
  }
  
  if (max < -30) return null;

  // Placeholder: A production version would use the FT4-specific LDPC matrix and
  // might require slight tone/FEC adjustments compared to FT8.
  return "FT4 decoded";
}

/**
 * Encode text to FT4 tones
 */
export function encodeFT4(text: string, params: any): Float32Array {
  const n = 100;
  const sr = 48000;
  const buffer = new Float32Array(n);
  
  for (let i = 0; i < n; i++) {
    const t = i / sr;
    // Generate 65 tones spread over 83 Hz
    const freq = 1500 + (i % 65) * 83 / 65;
    buffer[i] = Math.sin(2 * Math.PI * freq * t);
  }
  
  return buffer;
}

export function nativeId(): string {
  return "ft4";
}

export function cadence(): number {
  return 7.5;
}

export function windowSeconds(): number {
  return 8;
}

export function bandwidth(): number {
  return 83;
}

export function baud(): number {
  return 20.83;
}

export function offsetHz(): number {
  return 0;
}

export function slotSeconds(): number {
  return 7.5;
}

export function adif(): { mode: string; submode?: string } {
  return { mode: "FT4", submode: "FT4" };
}

export function summary(): string {
  return "7.5 s slots for contest-rate exchanges";
}