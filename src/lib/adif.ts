/**
 * Minimal ADIF 3 reader/writer for the QSO log.
 *
 * Only the fields this log keeps are written, but the reader accepts any tag
 * and maps the common ones, so an ADIF export from another logger imports.
 */
import type { Qso } from "../state/store";
import { modeInfoById } from "../data/modes";
import { bandById, bandForFreq } from "../data/bandplan";

function pad(n: number, len = 2): string {
  return String(n).padStart(len, "0");
}

function utcParts(iso: string): { date: string; time: string } {
  const d = new Date(iso);
  const valid = !Number.isNaN(d.getTime());
  const when = valid ? d : new Date();
  return {
    date: `${when.getUTCFullYear()}${pad(when.getUTCMonth() + 1)}${pad(when.getUTCDate())}`,
    time: `${pad(when.getUTCHours())}${pad(when.getUTCMinutes())}${pad(when.getUTCSeconds())}`,
  };
}

function field(tag: string, value: string): string {
  return `<${tag.toLowerCase()}:${value.length}>${value}`;
}

function adifMode(id: string): { mode: string; submode?: string } {
  const mapped = modeInfoById(id).adif;
  return { mode: mapped.mode, submode: mapped.submode };
}

export function toAdif(qsos: Qso[], stationCallsign: string): string {
  const lines: string[] = [
    "Baudwork HF workbench — ADIF export",
    `<adif_ver:5>3.1.4`,
    `<programid:8>BAUDWORK`,
    `<eoh>`,
    "",
  ];

  for (const q of qsos) {
    const { date, time } = utcParts(q.date);
    const { mode, submode } = adifMode(q.modeId);
    const band = bandById(q.band).name.replace(/\s/g, "").toUpperCase();
    const parts = [
      field("call", q.call.toUpperCase()),
      field("qso_date", date),
      field("time_on", time),
      field("band", band),
      field("freq", (q.freqHz / 1_000_000).toFixed(5)),
      field("mode", mode),
    ];
    if (submode) parts.push(field("submode", submode));
    if (q.rstSent) parts.push(field("rst_sent", q.rstSent));
    if (q.rstRcvd) parts.push(field("rst_rcvd", q.rstRcvd));
    if (q.name) parts.push(field("name", q.name));
    if (q.qth) parts.push(field("qth", q.qth));
    if (q.grid) parts.push(field("gridsquare", q.grid));
    if (q.notes) parts.push(field("notes", q.notes));
    if (q.txPower) parts.push(field("tx_pwr", q.txPower));
    if (stationCallsign) parts.push(field("station_callsign", stationCallsign));
    parts.push("<eor>");
    lines.push(parts.join(" "));
  }

  lines.push("");
  return lines.join("\n");
}

interface Tag {
  name: string;
  value: string;
}

/**
 * ADIF has no closing tags: a field is `<name:length>value`, and the next tag
 * starts exactly `length` characters after the '>'. Walking by declared length
 * is also what keeps a value containing '<' from being read as a tag.
 */
function readTags(text: string): Tag[][] {
  const records: Tag[][] = [];
  let current: Tag[] = [];
  let pos = 0;
  const tag = /<([a-zA-Z_0-9]+)(?::(\d+)(?::[a-zA-Z])?)?>/g;

  while (pos < text.length) {
    tag.lastIndex = pos;
    const match = tag.exec(text);
    if (!match) break;
    const name = match[1].toLowerCase();
    pos = match.index + match[0].length;

    if (name === "eor") {
      if (current.length > 0) records.push(current);
      current = [];
      continue;
    }
    if (name === "eoh") continue;

    const length = match[2] ? Number(match[2]) : 0;
    const value = text.slice(pos, pos + length);
    pos += length;
    current.push({ name, value });
  }

  if (current.length > 0) records.push(current);
  return records;
}

const BY_ADIF_MODE = new Map<string, string>();
for (const m of ["cw", "rtty45", "psk31", "ft8", "ft4", "js8", "olivia16_500", "hell", "wefax"]) {
  BY_ADIF_MODE.set(modeInfoById(m).adif.mode.toLowerCase(), m);
}

function matchMode(tags: Record<string, string>): { modeId: string; band: string } {
  const rawMode = (tags.submode ?? tags.mode ?? "").toLowerCase();
  const key = rawMode.replace(/[\s/-]/g, "");
  let modeId = BY_ADIF_MODE.get(rawMode) ?? "psk31";

  // Prefer a catalogue entry whose ADIF mode/submode matches exactly.
  for (const candidate of ["psk31", "psk63", "psk125", "rtty45", "olivia16_500", "cw", "ft8", "ft4", "js8", "hell"]) {
    const m = modeInfoById(candidate);
    const label = (m.adif.submode ?? m.adif.mode).toLowerCase().replace(/[\s/-]/g, "");
    if (key === label) {
      modeId = candidate;
      break;
    }
  }
  if (key === "psk") modeId = "psk31";
  if (key === "rtty") modeId = "rtty45";

  let band = (tags.band ?? "").toLowerCase();
  if (!band && tags.freq) {
    const found = bandForFreq(Number(tags.freq) * 1_000_000);
    band = found?.id ?? "20m";
  }
  return { modeId, band };
}

export interface ImportResult {
  qsos: Qso[];
  skipped: number;
}

export function fromAdif(text: string): ImportResult {
  const qsos: Qso[] = [];
  let skipped = 0;

  for (const record of readTags(text)) {
    const tags: Record<string, string> = {};
    for (const tag of record) tags[tag.name] = tag.value;
    const call = (tags.call ?? "").trim();
    if (!call) {
      skipped++;
      continue;
    }

    const dateRaw = tags.qso_date ?? "";
    const timeRaw = (tags.time_on ?? "000000").padEnd(6, "0");
    let date = new Date();
    if (/^\d{8}$/.test(dateRaw)) {
      const y = Number(dateRaw.slice(0, 4));
      const mo = Number(dateRaw.slice(4, 6)) - 1;
      const d = Number(dateRaw.slice(6, 8));
      const hh = Number(timeRaw.slice(0, 2));
      const mm = Number(timeRaw.slice(2, 4));
      const ss = Number(timeRaw.slice(4, 6));
      date = new Date(Date.UTC(y, mo, d, hh, mm, ss));
    }

    const { modeId, band } = matchMode(tags);
    const freq = tags.freq ? Math.round(Number(tags.freq) * 1_000_000) : 0;

    qsos.push({
      id: `imp-${Date.now().toString(36)}-${qsos.length}`,
      call: call.toUpperCase(),
      modeId,
      band: band || "20m",
      freqHz: freq || 14_074_000,
      date: date.toISOString(),
      rstSent: tags.rst_sent ?? "",
      rstRcvd: tags.rst_rcvd ?? "",
      name: tags.name,
      qth: tags.qth,
      grid: tags.gridsquare,
      notes: tags.notes,
      txPower: tags.tx_pwr,
    });
  }

  return { qsos, skipped };
}

export function downloadText(filename: string, text: string, type = "text/plain"): void {
  const blob = new Blob([text], { type });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
