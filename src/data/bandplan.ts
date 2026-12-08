/**
 * HF band plan and per-mode calling frequencies.
 *
 * All frequencies are in Hz. `CALLING` is keyed by mode id, then band id; the
 * values are the dial frequency a station would normally use for that mode on
 * that band. Anything missing falls back to the middle of the band.
 */

export interface Band {
  id: string;
  name: string;
  /** Lower edge, Hz. */
  low: number;
  /** Upper edge, Hz. */
  high: number;
}

export const BANDS: Band[] = [
  { id: "160m", name: "160 m", low: 1_800_000, high: 2_000_000 },
  { id: "80m", name: "80 m", low: 3_500_000, high: 4_000_000 },
  { id: "60m", name: "60 m", low: 5_330_500, high: 5_405_000 },
  { id: "40m", name: "40 m", low: 7_000_000, high: 7_300_000 },
  { id: "30m", name: "30 m", low: 10_100_000, high: 10_150_000 },
  { id: "20m", name: "20 m", low: 14_000_000, high: 14_350_000 },
  { id: "17m", name: "17 m", low: 18_068_000, high: 18_168_000 },
  { id: "15m", name: "15 m", low: 21_000_000, high: 21_450_000 },
  { id: "12m", name: "12 m", low: 24_890_000, high: 24_990_000 },
  { id: "10m", name: "10 m", low: 28_000_000, high: 29_700_000 },
  { id: "6m", name: "6 m", low: 50_000_000, high: 54_000_000 },
];

export const DEFAULT_BAND = "20m";

export function bandById(id: string): Band {
  return BANDS.find((b) => b.id === id) ?? BANDS[5];
}

/** The band containing `hz`, if any. */
export function bandForFreq(hz: number): Band | undefined {
  return BANDS.find((b) => hz >= b.low && hz <= b.high);
}

const FT8: Record<string, number> = {
  "160m": 1_840_000, "80m": 3_573_000, "60m": 5_357_000, "40m": 7_074_000,
  "30m": 10_136_000, "20m": 14_074_000, "17m": 18_100_000, "15m": 21_074_000,
  "12m": 24_915_000, "10m": 28_074_000, "6m": 50_313_000,
};

const FT4: Record<string, number> = {
  "80m": 3_575_000, "40m": 7_047_500, "30m": 10_140_000, "20m": 14_080_000,
  "17m": 18_104_000, "15m": 21_140_000, "12m": 24_919_000, "10m": 28_180_000,
};

const WSPR: Record<string, number> = {
  "160m": 1_836_600, "80m": 3_568_600, "60m": 5_287_200, "40m": 7_038_600,
  "30m": 10_138_700, "20m": 14_095_600, "17m": 18_104_600,
  "15m": 21_094_600, "12m": 24_924_600, "10m": 28_124_600,
};

const JS8: Record<string, number> = {
  "160m": 1_842_000, "80m": 3_578_000, "40m": 7_078_000, "30m": 10_130_000,
  "20m": 14_078_000, "17m": 18_078_000, "15m": 21_078_000,
  "12m": 24_922_000, "10m": 28_078_000,
};

const RTTY: Record<string, number> = {
  "80m": 3_580_000, "40m": 7_040_000, "30m": 10_140_000, "20m": 14_080_000,
  "17m": 18_100_000, "15m": 21_080_000, "12m": 24_920_000, "10m": 28_080_000,
};

const PSK: Record<string, number> = {
  "160m": 1_838_000, "80m": 3_580_000, "40m": 7_035_000, "30m": 10_140_000,
  "20m": 14_070_000, "17m": 18_100_000, "15m": 21_070_000,
  "12m": 24_920_000, "10m": 28_120_000, "6m": 50_290_000,
};

const CW: Record<string, number> = {
  "160m": 1_820_000, "80m": 3_560_000, "40m": 7_030_000, "30m": 10_110_000,
  "20m": 14_060_000, "17m": 18_080_000, "15m": 21_060_000,
  "12m": 24_910_000, "10m": 28_060_000, "6m": 50_080_000,
};

const JT65: Record<string, number> = {
  "160m": 1_838_000, "80m": 3_576_000, "40m": 7_076_000, "30m": 10_138_000,
  "20m": 14_076_000, "17m": 18_102_000, "15m": 21_076_000, "10m": 28_076_000,
};

const JT9: Record<string, number> = {
  "160m": 1_838_000, "80m": 3_578_000, "40m": 7_078_000, "30m": 10_140_000,
  "20m": 14_078_000, "17m": 18_104_000, "15m": 21_078_000, "10m": 28_078_000,
};

const MSK144: Record<string, number> = {
  "6m": 50_280_000, "4m": 70_280_000, "2m": 144_150_000,
};

const Q65: Record<string, number> = {
  "6m": 50_275_000, "2m": 144_120_000, "70cm": 432_065_000,
};

const FST4: Record<string, number> = {
  "160m": 1_836_000, "80m": 3_566_000, "40m": 7_056_000, "30m": 10_132_000,
  "20m": 14_062_000, "17m": 18_096_000, "15m": 21_062_000, "10m": 28_062_000,
};

const OLIVIA: Record<string, number> = {
  "80m": 3_583_000, "40m": 7_036_000, "30m": 10_141_000, "20m": 14_072_000,
  "17m": 18_100_000, "15m": 21_070_000, "10m": 28_120_000,
};

const HELL: Record<string, number> = {
  "80m": 3_574_000, "40m": 7_040_000, "30m": 10_137_000, "20m": 14_063_000,
  "15m": 21_063_000, "10m": 28_063_000,
};

const MFSK: Record<string, number> = {
  "80m": 3_580_000, "40m": 7_040_000, "20m": 14_075_000, "15m": 21_075_000,
};

const VARAC: Record<string, number> = {
  "80m": 7_105_000, "40m": 7_105_000, "20m": 14_105_000, "17m": 18_105_000,
  "15m": 21_105_000,
};

const WEFAX: Record<string, number> = {
  "80m": 3_643_000, "40m": 7_887_000, "20m": 14_783_000,
};

const JTTY: Record<string, number> = {
  "80m": 3_590_000, "40m": 7_050_000, "20m": 14_085_000, "15m": 21_085_000,
};

const FSQ: Record<string, number> = {
  "80m": 3_577_000, "40m": 7_105_000, "20m": 14_105_000,
};

/** Mode id -> band id -> calling/dial frequency in Hz. */
export const CALLING: Record<string, Record<string, number>> = {
  ft8: FT8,
  ft4: FT4,
  wspr: WSPR,
  js8: JS8,
  jt65: JT65,
  jt9: JT9,
  msk144: MSK144,
  q65: Q65,
  fst4: FST4,
  fst4w: FST4,
  rtty45: RTTY,
  rtty75: RTTY,
  rtty45w: RTTY,
  psk31: PSK,
  psk63: PSK,
  psk125: PSK,
  psk250: PSK,
  psk500: PSK,
  psk1000: PSK,
  qpsk31: PSK,
  qpsk63: PSK,
  qpsk125: PSK,
  olivia4_125: OLIVIA,
  olivia8_250: OLIVIA,
  olivia8_500: OLIVIA,
  olivia16_500: OLIVIA,
  olivia16_1000: OLIVIA,
  olivia32_1000: OLIVIA,
  cw: CW,
  hell80: HELL,
  hell: HELL,
  hell245: HELL,
  mfsk16: MFSK,
  mfsk32: MFSK,
  varac: VARAC,
  wefax: WEFAX,
  jtty: JTTY,
  fsq: FSQ,
};

/**
 * Dial frequency to use when a mode or band changes. Falls back to a sensible
 * spot inside the band rather than an edge.
 */
export function callingFrequency(modeId: string, bandId: string): number {
  const table = CALLING[modeId];
  if (table && table[bandId]) return table[bandId];
  if (table) {
    // Same mode, different band: land on the band's calling zone (lower third).
    const band = bandById(bandId);
    return Math.round((band.low + (band.high - band.low) * 0.25) / 1000) * 1000;
  }
  const band = bandById(bandId);
  return Math.round((band.low + (band.high - band.low) * 0.35) / 1000) * 1000;
}
