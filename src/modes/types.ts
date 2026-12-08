/**
 * Shared types for the Baudwork mode engine.
 *
 * Every modem works on mono 32-bit float audio at a fixed 12 kHz sample rate,
 * which is what an HF rig's DATA/line input expects after the rig's own
 * (usually 3 kHz wide) IF filter.
 */

export type ParamValues = Record<string, number>;

/** A single user-adjustable control for a mode. */
export interface ModeParam {
  key: string;
  label: string;
  unit: string;
  min: number;
  max: number;
  step: number;
  def: number;
  /** Optional discrete choices. When present the UI shows a segmented picker. */
  options?: { value: number; label: string }[];
}

/** Row-major 8-bit raster, used by the image modes (Feld Hell). */
export interface Raster {
  width: number;
  height: number;
  /** Row-major samples: one byte per pixel, or three (RGB) when channels is 3. */
  data: Uint8Array;
  channels?: 1 | 3;
}

export interface DecodeResult {
  /** Decoded copy. May be empty when nothing was readable. */
  text: string;
  /** Present for image modes. */
  raster?: Raster;
}

export interface ModeSpec {
  id: string;
  name: string;
  /** Family id, see FAMILY_META in data/modes.ts */
  family: string;
  /** One short line, shown in the mode list. */
  summary: string;
  /** Occupied bandwidth in Hz, shown as an info chip. */
  bandwidth: number;
  /** Signalling rate in baud/symbols per second, for the info chip. */
  baud: number;
  /** How often live decode should run, for slow modes. Defaults to 400 ms. */
  cadence?: number;
  /** Seconds of audio live decode should look back over. Defaults to 8. */
  windowSeconds?: number;
  /** True for picture modes, which take an image instead of typed text. */
  image?: boolean;
  /** On-air length of one frame, for image modes. */
  frameSeconds?: number;
  params: ModeParam[];
  encode(text: string, params: ParamValues): Float32Array;
  decode(audio: Float32Array, params: ParamValues): DecodeResult;
  /** Picture modes only: turn an image into a frame of audio. */
  encodeImage?(image: Raster, params: ParamValues): Float32Array;
}

export function paramDefaults(mode: ModeSpec): ParamValues {
  const out: ParamValues = {};
  for (const p of mode.params) out[p.key] = p.def;
  return out;
}
