import { useMemo, useState } from "react";
import type { FormEvent } from "react";
import { useWorkbench } from "../state/workbench";
import { BANDS, bandById, bandForFreq } from "../data/bandplan";
import { MODE_INFOS } from "../data/modes";
import { formatHz, formatMhz, parseHz } from "../lib/freq";
import { uid, useStored, storageKey } from "../state/store";
import type { Spot } from "../state/store";

export default function Dx() {
  const { prefs, setError } = useWorkbench();
  const [spots, setSpots] = useStored<Spot[]>(storageKey("spots"), []);

  const [call, setCall] = useState("");
  const [freq, setFreq] = useState(formatMhz(14_074_000, 3));
  const [modeId, setModeId] = useState("ft8");
  const [comment, setComment] = useState("");

  const sorted = useMemo(
    () => [...spots].sort((a, b) => b.at.localeCompare(a.at)).slice(0, 100),
    [spots],
  );

  const add = (e: FormEvent) => {
    e.preventDefault();
    const hz = parseHz(freq);
    if (!call.trim() || hz === null) {
      setError("A spot needs a callsign and a frequency.");
      return;
    }
    const band = bandForFreq(hz);
    if (!band) {
      setError("That frequency is outside the HF band plan this page knows.");
      return;
    }
    setSpots((prev) => [
      {
        id: uid("spot"),
        call: call.trim().toUpperCase(),
        freqHz: hz,
        modeId,
        band: band.id,
        spotter: prefs.callsign || "local",
        comment: comment.trim(),
        at: new Date().toISOString(),
      },
      ...prev,
    ]);
    setCall("");
    setComment("");
    setError(null);
  };

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">DX</p>
          <h1>Spots and band map.</h1>
          <p className="lede">
            Local spot store with a per-band map. Cluster feeds need a telnet connection,
            which this build does not open.
          </p>
        </div>
      </header>

      <div className="infobar">
        <b>No DX cluster feed connected.</b>
        <span>
          Spots you add here stay on this machine and appear in the band map. A live
          cluster (DX Spider, AR-Cluster) needs a telnet client; that is on the list for the
          desktop build, not here.
        </span>
      </div>

      <section className="card">
        <header className="card-head">
          <h3>Add a spot</h3>
          <span className="hint">{spots.length} stored</span>
        </header>
        <form className="spot-form" onSubmit={add}>
          <label>
            <span>Call</span>
            <input
              value={call}
              onChange={(e) => setCall(e.target.value.toUpperCase())}
              placeholder="K1ABC"
            />
          </label>
          <label>
            <span>Frequency (MHz)</span>
            <input value={freq} onChange={(e) => setFreq(e.target.value)} placeholder="14.074" />
          </label>
          <label>
            <span>Mode</span>
            <select value={modeId} onChange={(e) => setModeId(e.target.value)}>
              {MODE_INFOS.filter((m) => m.family !== "picture").map((m) => (
                <option key={m.id} value={m.id}>
                  {m.name}
                </option>
              ))}
            </select>
          </label>
          <label className="wide">
            <span>Comment</span>
            <input
              value={comment}
              onChange={(e) => setComment(e.target.value)}
              placeholder="strong into the Pacific"
            />
          </label>
          <button className="btn primary" type="submit">
            Add spot
          </button>
        </form>
      </section>

      <section className="card table-card">
        <header className="card-head">
          <h3>Spots</h3>
        </header>
        {sorted.length === 0 ? (
          <p className="empty-pad">
            No spots yet. Add one above, then watch it appear on the band map.
          </p>
        ) : (
          <table className="table">
            <thead>
              <tr>
                <th>UTC</th>
                <th>Call</th>
                <th>Frequency</th>
                <th>Mode</th>
                <th>Spotter</th>
                <th>Comment</th>
              </tr>
            </thead>
            <tbody>
              {sorted.map((s) => (
                <tr key={s.id}>
                  <td className="mono">{s.at.slice(11, 16)}</td>
                  <td className="mono strong">{s.call}</td>
                  <td className="mono">{formatHz(s.freqHz)}</td>
                  <td>{MODE_INFOS.find((m) => m.id === s.modeId)?.name ?? s.modeId}</td>
                  <td className="mono">{s.spotter}</td>
                  <td>{s.comment || "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="card" id="bandmap">
        <header className="card-head">
          <h3>Band map</h3>
          <span className="hint">spot position inside each band</span>
        </header>
        <div className="bandmap">
          {BANDS.map((band) => {
            const inBand = sorted.filter((s) => bandForFreq(s.freqHz)?.id === band.id);
            return (
              <div className="band-row" key={band.id}>
                <span className="band-name">{band.name}</span>
                <div className="band-strip">
                  {inBand.map((s) => {
                    const pct = ((s.freqHz - band.low) / (band.high - band.low)) * 100;
                    return (
                      <button
                        key={s.id}
                        className="band-marker"
                        style={{ left: `${Math.max(1, Math.min(99, pct))}%` }}
                        title={`${s.call} · ${formatHz(s.freqHz)} · ${s.comment}`}
                      >
                        <span>{s.call}</span>
                      </button>
                    );
                  })}
                </div>
                <span className="band-edge mono">
                  {formatMhz(band.low, 3)}–{formatMhz(band.high, 3)}
                </span>
              </div>
            );
          })}
        </div>
        <p className="hint">
          Bands: {BANDS.map((b) => b.name).join(", ")}. Spots outside these ranges are
          rejected rather than guessed.
        </p>
      </section>

      <section className="card" id="propagation">
        <header className="card-head">
          <h3>Propagation</h3>
          <span className="tag">reference only</span>
        </header>
        <div className="two-col plain">
          <div>
            <h4>What moves HF</h4>
            <p>
              F2-layer ionisation follows the solar cycle and the time of day. 40 and 80 m
              open after sunset; 20 m holds through the evening; 15 and 10 m need daylight
              and a decent solar flux.
            </p>
            <p>
              Grey-line paths along the terminator favour the low bands for a short window
              at sunrise and sunset.
            </p>
          </div>
          <div>
            <h4>Not live data</h4>
            <p>
              This build has no solar or cluster feed, so no SFI, Kp or MUF numbers are
              shown rather than inventing them. A propagation page with real indices needs a
              data source such as NOAA SWPC.
            </p>
            <p className="mono">
              Band in use: {bandById(prefs.defaultBand).name}
            </p>
          </div>
        </div>
      </section>
    </div>
  );
}
