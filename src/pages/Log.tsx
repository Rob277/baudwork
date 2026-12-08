import { useMemo, useRef, useState } from "react";
import type { FormEvent } from "react";
import { useWorkbench } from "../state/workbench";
import { BANDS, bandById } from "../data/bandplan";
import { MODE_INFOS } from "../data/modes";
import { downloadText, fromAdif, toAdif } from "../lib/adif";
import { formatHz } from "../lib/freq";

export default function Log() {
  const {
    qsos,
    addQso,
    removeQso,
    importQsos,
    modeInfo,
    band,
    dialHz,
    prefs,
    setError,
    go,
  } = useWorkbench();

  const [call, setCall] = useState("");
  const [rstSent, setRstSent] = useState("599");
  const [rstRcvd, setRstRcvd] = useState("599");
  const [name, setName] = useState("");
  const [grid, setGrid] = useState("");
  const [notes, setNotes] = useState("");

  const [query, setQuery] = useState("");
  const [bandFilter, setBandFilter] = useState("all");
  const [modeFilter, setModeFilter] = useState("all");

  const fileInput = useRef<HTMLInputElement>(null);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return qsos
      .filter((row) => {
        if (bandFilter !== "all" && row.band !== bandFilter) return false;
        if (modeFilter !== "all" && row.modeId !== modeFilter) return false;
        if (!q) return true;
        return `${row.call} ${row.name ?? ""} ${row.grid ?? ""} ${row.modeId} ${row.notes ?? ""}`
          .toLowerCase()
          .includes(q);
      })
      .sort((a, b) => b.date.localeCompare(a.date));
  }, [qsos, query, bandFilter, modeFilter]);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    const trimmed = call.trim().toUpperCase();
    if (!trimmed) return;
    addQso({
      call: trimmed,
      modeId: modeInfo.id,
      band,
      freqHz: dialHz,
      date: new Date().toISOString(),
      rstSent,
      rstRcvd,
      name: name.trim() || undefined,
      grid: grid.trim().toUpperCase() || undefined,
      notes: notes.trim() || undefined,
    });
    setCall("");
    setName("");
    setGrid("");
    setNotes("");
    setRstSent("599");
    setRstRcvd("599");
  };

  const exportAdif = () => {
    const sorted = [...qsos].sort((a, b) => a.date.localeCompare(b.date));
    downloadText(
      `baudwork-${new Date().toISOString().slice(0, 10)}.adi`,
      toAdif(sorted, prefs.callsign),
      "application/octet-stream",
    );
  };

  const importFile = async (file: File) => {
    try {
      const text = await file.text();
      const result = fromAdif(text);
      if (result.qsos.length === 0) {
        setError("No ADIF records with a CALL field were found in that file.");
        return;
      }
      importQsos(result.qsos);
      setError(
        result.skipped > 0
          ? `Imported ${result.qsos.length} contacts; skipped ${result.skipped} without a callsign.`
          : null,
      );
    } catch {
      setError("That file could not be read as ADIF.");
    }
  };

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">Log</p>
          <h1>{qsos.length} contacts.</h1>
          <p className="lede">
            Stored in this browser. Export any time as ADIF for LOTW, eQSL or your main
            logger.
          </p>
        </div>
        <div className="head-actions" id="adif">
          <button className="btn" onClick={exportAdif} disabled={qsos.length === 0}>
            Export ADIF
          </button>
          <button className="btn" onClick={() => fileInput.current?.click()}>
            Import ADIF
          </button>
          <input
            ref={fileInput}
            type="file"
            accept=".adi,.adif,text/plain"
            hidden
            onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) void importFile(file);
              e.target.value = "";
            }}
          />
        </div>
      </header>

      <section className="card">
        <header className="card-head">
          <h3>Add a contact</h3>
          <span className="hint mono">
            {modeInfo.name} · {band} · {formatHz(dialHz)}
          </span>
        </header>
        <form className="qso-form" onSubmit={submit}>
          <label>
            <span>Callsign *</span>
            <input
              value={call}
              onChange={(e) => setCall(e.target.value.toUpperCase())}
              placeholder="N0CALL"
              required
            />
          </label>
          <label>
            <span>RST sent</span>
            <input value={rstSent} onChange={(e) => setRstSent(e.target.value)} />
          </label>
          <label>
            <span>RST received</span>
            <input value={rstRcvd} onChange={(e) => setRstRcvd(e.target.value)} />
          </label>
          <label>
            <span>Name</span>
            <input value={name} onChange={(e) => setName(e.target.value)} />
          </label>
          <label>
            <span>Grid</span>
            <input
              value={grid}
              onChange={(e) => setGrid(e.target.value.toUpperCase())}
              placeholder="CN87"
            />
          </label>
          <label className="wide">
            <span>Notes</span>
            <input value={notes} onChange={(e) => setNotes(e.target.value)} />
          </label>
          <button className="btn primary" type="submit" disabled={!call.trim()}>
            Log contact
          </button>
        </form>
      </section>

      <section className="card" id="filters">
        <header className="card-head">
          <h3>Search & filter</h3>
          <span className="hint">{filtered.length} shown</span>
        </header>
        <div className="filter-row">
          <input
            className="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search callsign, name, grid or notes"
            aria-label="Search the log"
          />
          <select value={bandFilter} onChange={(e) => setBandFilter(e.target.value)}>
            <option value="all">All bands</option>
            {BANDS.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name}
              </option>
            ))}
          </select>
          <select value={modeFilter} onChange={(e) => setModeFilter(e.target.value)}>
            <option value="all">All modes</option>
            {MODE_INFOS.filter((m) => m.family !== "picture").map((m) => (
              <option key={m.id} value={m.id}>
                {m.name}
              </option>
            ))}
          </select>
        </div>
      </section>

      <section className="card table-card">
        {filtered.length === 0 ? (
          <p className="empty-pad">
            {qsos.length === 0
              ? "The log is empty. Add a contact above after your next QSO."
              : "No contact matches these filters."}
          </p>
        ) : (
          <table className="table log-table">
            <thead>
              <tr>
                <th>Date (UTC)</th>
                <th>Call</th>
                <th>Mode</th>
                <th>Band</th>
                <th>Frequency</th>
                <th>RST</th>
                <th>Name / grid</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {filtered.map((row) => (
                <tr key={row.id}>
                  <td className="mono">
                    {row.date.slice(0, 10)} {row.date.slice(11, 16)}
                  </td>
                  <td className="mono strong">{row.call}</td>
                  <td>{MODE_INFOS.find((m) => m.id === row.modeId)?.name ?? row.modeId}</td>
                  <td>{bandById(row.band).name}</td>
                  <td className="mono">{formatHz(row.freqHz)}</td>
                  <td className="mono">
                    {row.rstSent}/{row.rstRcvd}
                  </td>
                  <td>
                    {[row.name, row.grid].filter(Boolean).join(" · ") || "—"}
                  </td>
                  <td className="row-actions">
                    <button className="link" onClick={() => removeQso(row.id)}>
                      Delete
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <p className="foot">
        ADIF fields written: CALL, QSO_DATE, TIME_ON, BAND, FREQ, MODE, SUBMODE, RST_SENT,
        RST_RCVD, NAME, QTH, GRIDSQUARE, NOTES, TX_PWR, STATION_CALLSIGN.{" "}
        <button className="link" onClick={() => go("setup")}>
          Set your callsign
        </button>
      </p>
    </div>
  );
}
