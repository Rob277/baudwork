import { cwMode } from "./cw";
import { rttyModes } from "./rtty";
import { pskModes } from "./psk";
import { hellModes } from "./hell";
import { oliviaModes } from "./olivia";
import { sstvModes } from "./sstv";
import type { ModeSpec } from "./types";

/** Every mode the engine can actually encode and decode. */
export const MODES: Record<string, ModeSpec> = {};
for (const mode of [cwMode, ...pskModes, ...rttyModes, ...hellModes, ...oliviaModes, ...sstvModes]) {
  MODES[mode.id] = mode;
}

export const MODE_LIST: ModeSpec[] = Object.values(MODES);

export function modeById(id: string): ModeSpec {
  return MODES[id] ?? cwMode;
}

export type { ModeSpec, ModeParam, ParamValues, DecodeResult, Raster } from "./types";
export { paramDefaults } from "./types";
