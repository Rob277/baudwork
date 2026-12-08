import { useEffect, useMemo, useState } from "react";
import { FAMILY_META, MODE_INFOS, MODE_TOTALS, availability } from "../data/modes";
import type { ModeFamily } from "../data/modes";

const BADGE: Record<string, string> = {
  native: "modem",
  catalog: "catalogue",
  external: "external",
  rx: "receive",
};

interface Props {
  current: string;
  onPick: (id: string) => void;
  onClose: () => void;
}

export default function ModePicker({ current, onPick, onClose }: Props) {
  const [query, setQuery] = useState("");

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  const q = query.trim().toLowerCase();
  const groups = useMemo(
    () =>
      (Object.keys(FAMILY_META) as ModeFamily[])
        .map((family) => ({
          family,
          modes: MODE_INFOS.filter(
            (m) =>
              m.family === family &&
              (q === "" ||
                `${m.name} ${m.summary} ${m.adif.mode} ${m.adif.submode ?? ""}`
                  .toLowerCase()
                  .includes(q)),
          ),
        }))
        .filter((g) => g.modes.length > 0),
    [q],
  );

  return (
    <div className="sheet-backdrop" onClick={onClose}>
      <div
        className="sheet"
        role="dialog"
        aria-modal="true"
        aria-label="Choose a mode"
        onClick={(e) => e.stopPropagation()}
      >
        <header>
          <input
            autoFocus
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search modes"
            aria-label="Search modes"
          />
          <button className="icon" onClick={onClose} aria-label="Close">
            Close
          </button>
        </header>

        <div className="sheet-body">
          {groups.map(({ family, modes }) => (
            <section key={family}>
              <h3>
                {FAMILY_META[family].name}
                <span>{FAMILY_META[family].blurb}</span>
              </h3>

              {modes.map((m) => {
                const avail = availability(m);
                return (
                  <button
                    key={m.id}
                    className={m.id === current ? "row on" : "row"}
                    onClick={() => onPick(m.id)}
                  >
                    <span className="row-name">{m.name}</span>
                    <span className="row-summary">{m.summary}</span>
                    <span className="row-chips">
                      <em>{m.bandwidth} Hz</em>
                      <em>{m.baud ? `${m.baud} Bd` : "frame"}</em>
                      <em className={`badge ${avail}`}>{BADGE[avail]}</em>
                    </span>
                  </button>
                );
              })}
            </section>
          ))}
          {groups.length === 0 && <p className="no-hits">No mode matches “{query}”.</p>}
        </div>

        <footer>
          {MODE_TOTALS.total} modes listed; {MODE_TOTALS.nativeTotal} have working modems.{" "}
          “Modem” means this build can generate and decode the waveform. “Catalogue” entries
          carry real timing and bandwidth but transmit is disabled rather than sending a
          placeholder signal.
        </footer>
      </div>
    </div>
  );
}
