/**
 * Round-trip check: every mode encodes text to audio and decodes it back.
 * Run with `bun run roundtrip`.
 */
import { MODES } from "../src/modes";
import { paramDefaults } from "../src/modes/types";
import type { Raster } from "../src/modes/types";

type Case = { id: string; text: string; expect?: string; noise?: number };

/** Deterministic pseudo-noise, so a failing run is reproducible. */
function addNoise(audio: Float32Array, level: number): Float32Array {
  const out = new Float32Array(audio.length);
  let seed = 20261130;
  for (let i = 0; i < audio.length; i++) {
    seed = (seed * 1103515245 + 12345) & 0x7fffffff;
    out[i] = audio[i] + level * (seed / 0x7fffffff - 0.5);
  }
  return out;
}

const CASES: Case[] = [
  { id: "cw", text: "CQ CQ DE N0CALL K" },
  { id: "cw", text: "TEST 599 73" },
  { id: "rtty45", text: "CQ CQ DE N0CALL K" },
  { id: "rtty45", text: "599 73 TU QRZ?" },
  { id: "rtty75", text: "RTTY 75 BAUD TEST" },
  { id: "rtty45w", text: "WIDE SHIFT 425" },
  { id: "psk31", text: "CQ CQ DE N0CALL K" },
  {
    id: "psk31",
    text: "The quick brown fox jumps over 13 lazy dogs! (varicode: ok)",
  },
  { id: "psk63", text: "PSK63 test: 0123456789" },
  { id: "psk125", text: "PSK125 test: 0123456789" },
  { id: "psk250", text: "PSK250 test: 0123456789" },
  { id: "psk500", text: "PSK500 599 73" },
  { id: "psk1000", text: "PSK1000 K" },
  { id: "hell", text: "HELLO" },
  { id: "hell", text: "FELD HELL 122" },
  { id: "hell80", text: "SLOW" },
  { id: "hell245", text: "FAST" },
  { id: "olivia4_125", text: "CQ DE N0CALL" },
  { id: "olivia8_250", text: "CQ DE N0CALL" },
  { id: "olivia8_500", text: "CQ DE N0CALL" },
  { id: "olivia16_500", text: "CQ DE N0CALL" },
  { id: "olivia16_1000", text: "CQ DE N0CALL" },
  { id: "olivia32_1000", text: "CQ DE N0CALL" },
  { id: "olivia32_1000", text: "CQ DE N0CALL 599", noise: 0.35 },
  { id: "olivia16_500", text: "THE QUICK BROWN FOX", noise: 0.3 },
];

let failed = 0;
let checked = 0;
const rows: string[] = [];

for (const c of CASES) {
  const mode = MODES[c.id];
  if (!mode) {
    rows.push(`MISSING MODE  ${c.id}`);
    failed++;
    continue;
  }
  const params = paramDefaults(mode);
  const clean = mode.encode(c.text, params);
  const audio = c.noise ? addNoise(clean, c.noise) : clean;
  const decoded = mode.decode(audio, params);
  const want = c.expect ?? c.text;
  const got = decoded.text.toUpperCase().trim();
  const ok = got === want.toUpperCase().trim();
  checked++;
  if (!ok) failed++;
  const seconds = (audio.length / 12000).toFixed(2);
  const noise = c.noise ? ` +noise ${c.noise}` : "";
  rows.push(
    `${ok ? "PASS" : "FAIL"}  ${c.id.padEnd(13)} ${seconds}s${noise}  ` +
      (ok ? `"${decoded.text}"` : `want "${want}" got "${decoded.text}"`),
  );
}

/* ---------------------------------------------------------------- pictures -- */

/** Colour bars, a grey ramp and a cross: edges, mid tones and hue together. */
function picture(): Raster {
  const w = 320;
  const h = 240;
  const data = new Uint8Array(w * h * 3);
  const bars = [
    [235, 235, 235], [235, 225, 40], [40, 225, 225], [40, 210, 60],
    [220, 50, 220], [220, 50, 50], [50, 60, 220], [15, 15, 15],
  ];
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const at = (y * w + x) * 3;
      if (y < 140) {
        const bar = bars[Math.min(7, Math.floor((x / w) * 8))];
        data[at] = bar[0];
        data[at + 1] = bar[1];
        data[at + 2] = bar[2];
      } else {
        const ramp = Math.round((x / (w - 1)) * 255);
        const v = y > 200 ? ramp : 255 - ramp;
        data[at] = v;
        data[at + 1] = v;
        data[at + 2] = v;
      }
    }
  }
  return { width: w, height: h, data, channels: 3 };
}

/** Block average, so a few pixels of scaling or ringing do not dominate. */
function boxAverage(r: Raster, W = 24, H = 18): number[] {
  const ch = r.channels ?? 1;
  const out: number[] = [];
  for (let y = 0; y < H; y++) {
    const y0 = Math.floor((y * r.height) / H);
    const y1 = Math.max(y0 + 1, Math.floor(((y + 1) * r.height) / H));
    for (let x = 0; x < W; x++) {
      const x0 = Math.floor((x * r.width) / W);
      const x1 = Math.max(x0 + 1, Math.floor(((x + 1) * r.width) / W));
      for (let c = 0; c < ch; c++) {
        let sum = 0;
        let n = 0;
        for (let yy = y0; yy < y1; yy++) {
          for (let xx = x0; xx < x1; xx++) {
            sum += r.data[(yy * r.width + xx) * ch + c];
            n++;
          }
        }
        out.push(sum / Math.max(1, n));
      }
    }
  }
  return out;
}

function pictureError(a: Raster, b: Raster): number {
  const left = boxAverage(a);
  const right = boxAverage(b);
  let sum = 0;
  for (let i = 0; i < left.length; i++) sum += Math.abs(left[i] - right[i]);
  return sum / left.length;
}

function ascii(r: Raster): string {
  const cells = boxAverage(r);
  const W = 24;
  const H = 18;
  const ramp = " .:-=+*#%@";
  let out = "";
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = (y * W + x) * 3;
      const luma = (cells[i] * 0.3 + cells[i + 1] * 0.59 + cells[i + 2] * 0.11) / 255;
      out += ramp[Math.min(9, Math.max(0, Math.floor(luma * 10)))];
    }
    out += "\n";
  }
  return out;
}

const PICTURE_MODES = [
  "robot36", "robot72", "martin1", "martin2", "scottie1",
  "scottie2", "scottiedx", "pd90", "pd120", "pd180",
];

const source = picture();
let robot36: Raster | null = null;

for (const id of PICTURE_MODES) {
  const mode = MODES[id];
  if (!mode?.encodeImage) {
    rows.push(`MISSING MODE  ${id}`);
    checked++;
    failed++;
    continue;
  }
  const started = Date.now();
  const audio = mode.encodeImage(source, {});
  const decoded = mode.decode(audio, {});
  const elapsed = Date.now() - started;
  checked++;
  const got = decoded.raster;
  if (!got) {
    failed++;
    rows.push(`FAIL  ${id.padEnd(13)} no picture decoded`);
    continue;
  }
  if (id === "robot36") robot36 = got;
  const error = pictureError(source, got);
  const ok = error < 20;
  if (!ok) failed++;
  rows.push(
    `${ok ? "PASS" : "FAIL"}  ${id.padEnd(13)} ${(audio.length / 12000).toFixed(0)}s frame  ` +
      `mae ${error.toFixed(1)}  ${elapsed} ms`,
  );
}

for (const row of rows) console.log(row);
if (robot36) console.log(`\nRobot 36 decode:\n${ascii(robot36)}`);
console.log(`${checked - failed}/${checked} round-trips passed`);
if (failed > 0) throw new Error(`${failed} round-trip(s) failed`);
