import { useMemo, useState } from "react";
import { useWorkbench } from "../state/workbench";
import {
  FAMILY_META,
  MODE_INFOS,
  MODE_TOTALS,
  availability,
  isNative,
} from "../data/modes";
import type { ModeFamily } from "../data/modes";

const FILTERS: ("all" | ModeFamily)[] = [
  "all",
  "wsjtx",
  "keyboard",
  "hell",
  "chat",
  "modern",
  "rx",
  "picture",
];

const BADGE: Record<string, string> = {
  native: "modem",
  catalog: "catalogue",
  external: "external",
  rx: "receive only",
};

export default function Modes() {
  const { chooseMode, modeInfo, go } = useWorkbench();
  const [query, setQuery] = useState("");
  const [family, setFamily] = useState<"all" | ModeFamily>("all");

  const q = query.trim().toLowerCase();
  const grouped = useMemo(() => {
    return (Object.keys(FAMILY_META) as ModeFamily[])
      .filter((f) => family === "all" || f === family)
      .map((f) => ({
        family: f,
        modes: MODE_INFOS.filter(
          (m) =>
            m.family === f &&
            (q === "" ||
              `${m.name} ${m.summary} ${m.adif.mode} ${m.adif.submode ?? ""}`
                .toLowerCase()
                .includes(q)),
        ),
      }))
      .filter((g) => g.modes.length > 0);
  }, [q, family]);

  const total = grouped.reduce((n, g) => n + g.modes.length, 0);

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">Mode catalogue</p>
          <h1>Every mode, one list.</h1>
          <p className="lede">
            {MODE_TOTALS.total} entries — {MODE_TOTALS.data} data modes and{" "}
            {MODE_TOTALS.picture} picture modes, {MODE_TOTALS.nativeTotal} with working
            modems — from the WSJT-X family, fldigi's keyboard modes, JS8Call, VarAC and
            the receive-only modes.
          </p>
        </div>
        <div className="head-actions">
          <input
            className="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search modes, e.g. Olivia or FT8"
            aria-label="Search modes"
          />
        </div>
      </header>

      <div className="chip-row" role="group" aria-label="Filter by family">
        {FILTERS.map((f) => (
          <button
            key={f}
            className={family === f ? "chip on" : "chip"}
            onClick={() => setFamily(f)}
          >
            {f === "all" ? "All" : FAMILY_META[f].name}
          </button>
        ))}
        <span className="chip-count">{total} shown</span>
      </div>

      {grouped.map(({ family: fam, modes }) => (
        <section key={fam} className="mode-group">
          <header className="group-head">
            <h2>{FAMILY_META[fam].name}</h2>
            <span>{FAMILY_META[fam].blurb}</span>
          </header>
          <div className="mode-grid">
            {modes.map((m) => {
              const avail = availability(m);
              const active = modeInfo.id === m.id;
              return (
                <button
                  key={m.id}
                  className={active ? "mode-card on" : "mode-card"}
                  onClick={() => {
                    chooseMode(m.id);
                    go("operate");
                  }}
                >
                  <span className="mode-card-top">
                    <b>{m.name}</b>
                    <em className={`badge ${avail}`}>{BADGE[avail]}</em>
                  </span>
                  <span className="mode-card-summary">{m.summary}</span>
                  <span className="mode-card-meta mono">
                    {m.bandwidth} Hz
                    {m.baud ? ` · ${m.baud} Bd` : ""}
                    {m.slotSeconds ? ` · ${m.slotSeconds} s slot` : ""}
                  </span>
                  {!isNative(m) && m.note && <span className="mode-card-note">{m.note}</span>}
                </button>
              );
            })}
          </div>
        </section>
      ))}

      {grouped.length === 0 && <p className="empty-pad">No mode matches “{query}”.</p>}
    </div>
  );
}
