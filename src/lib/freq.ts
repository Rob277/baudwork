/** Frequency formatting, parsing and the dial/centre relationship. */

/**
 * 14074000 -> "14.074.000". Grouped in kHz so the kHz part is easy to read,
 * which is how most HF logging software shows a dial.
 */
export function formatHz(hz: number): string {
  const whole = Math.max(0, Math.round(hz));
  const text = String(whole).padStart(9, "0");
  const mhz = text.slice(0, -6).replace(/^0+(?=\d)/, "");
  const khz = text.slice(-6, -3);
  const units = text.slice(-3);
  return `${mhz}.${khz}.${units}`;
}

export function formatMhz(hz: number, digits = 6): string {
  return (hz / 1_000_000).toFixed(digits);
}

/** Accept "14.074.000", "14.074", "14074", "14074000", with an optional MHz suffix. */
export function parseHz(input: string): number | null {
  const cleaned = input.trim().toLowerCase().replace(/mhz|khz|hz|\s/g, "");
  if (!cleaned) return null;
  if (/^\d{1,2}\.\d{3}\.\d{1,3}$/.test(cleaned)) {
    const [m, k, u] = cleaned.split(".");
    return Number(m) * 1_000_000 + Number(k) * 1000 + Number(u.padEnd(3, "0"));
  }
  const value = Number(cleaned);
  if (!Number.isFinite(value) || value <= 0) return null;
  if (cleaned.includes(".")) {
    // MHz with decimals, e.g. 14.074 or 7.0475.
    return Math.round(value * 1_000_000);
  }
  if (value >= 1_000_000) return Math.round(value);
  if (value >= 10_000) return Math.round(value * 1000); // kHz
  return Math.round(value * 1_000_000); // MHz without a point
}

export type VfoMode = "dial" | "center";

/** The displayed frequency depends on which of the two the operator watches. */
export function displayHz(dialHz: number, offsetHz: number, vfo: VfoMode): number {
  return vfo === "center" ? dialHz + offsetHz : dialHz;
}

/** What to send to the radio, given whatever the operator typed. */
export function dialFromDisplay(hz: number, offsetHz: number, vfo: VfoMode): number {
  return vfo === "center" ? Math.round(hz - offsetHz) : Math.round(hz);
}

/** Describe an offset for the info chip. */
export function offsetLabel(offsetHz: number): string {
  if (offsetHz === 0) return "0 Hz";
  return `${offsetHz > 0 ? "+" : ""}${offsetHz} Hz`;
}
