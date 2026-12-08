import { useMemo, useState } from "react";
import { useWorkbench } from "../state/workbench";
import { MODE_INFOS } from "../data/modes";
import { BANDS } from "../data/bandplan";
import { dialFromDisplay, displayHz, formatHz, offsetLabel, parseHz } from "../lib/freq";

function siblingModes(name: string, family: string, currentId: string) {
  const stem = name.startsWith("PSK")
    ? "PSK"
    : name.startsWith("QPSK")
      ? "QPSK"
      : name.startsWith("8PSK")
        ? "8PSK"
        : name.startsWith("Olivia")
          ? "Olivia"
          : name.split(/[\s/]/)[0];
  return MODE_INFOS.filter(
    (m) =>
      m.id !== currentId &&
      m.family === family &&
      m.family !== "picture" &&
      m.name.startsWith(stem),
  );
}

export default function VfoPanel() {
  const {
    dialHz,
    centerHz,
    setDialHz,
    band,
    setBand,
    vfoMode,
    setVfoMode,
    modeInfo,
    params,
    setParam,
    chooseMode,
    bookmarks,
    addBookmark,
    removeBookmark,
    restoreBookmark,
  } = useWorkbench();

  const [editing, setEditing] = useState(false);
  const [text, setText] = useState("");
  const [label, setLabel] = useState("");
  const [showInfo, setShowInfo] = useState(false);

  const shown = displayHz(dialHz, modeInfo.offsetHz, vfoMode);
  const siblings = useMemo(
    () => siblingModes(modeInfo.name, modeInfo.family, modeInfo.id),
    [modeInfo],
  );

  const commit = () => {
    const parsed = parseHz(text);
    if (parsed !== null) setDialHz(dialFromDisplay(parsed, modeInfo.offsetHz, vfoMode));
    setEditing(false);
  };

  const nudge = (hz: number) => setDialHz(dialHz + hz);

  return (
    <section className="card vfo" aria-label="VFO and frequency controls">
      <header className="card-head">
        <h3>VFO</h3>
        <div className="seg" role="group" aria-label="VFO mode">
          <button
            className={vfoMode === "dial" ? "on" : ""}
            onClick={() => setVfoMode("dial")}
            title="Show the frequency sent to the radio"
          >
            Dial
          </button>
          <button
            className={vfoMode === "center" ? "on" : ""}
            onClick={() => setVfoMode("center")}
            title="Show dial plus the mode offset"
          >
            Centre
          </button>
        </div>
      </header>

      <div className="vfo-readout">
        {editing ? (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              commit();
            }}
          >
            <input
              autoFocus
              value={text}
              onChange={(e) => setText(e.target.value)}
              onBlur={commit}
              aria-label="Frequency in MHz"
              inputMode="decimal"
            />
          </form>
        ) : (
          <button
            className="vfo-freq"
            onClick={() => {
              setText(formatHz(shown));
              setEditing(true);
            }}
            title="Click to type a frequency"
          >
            {formatHz(shown)}
            <span>MHz</span>
          </button>
        )}
        <div className="vfo-steps">
          <button onClick={() => nudge(-1000)} aria-label="Down 1 kHz">
            −1k
          </button>
          <button onClick={() => nudge(-100)} aria-label="Down 100 Hz">
            −100
          </button>
          <button onClick={() => nudge(100)} aria-label="Up 100 Hz">
            +100
          </button>
          <button onClick={() => nudge(1000)} aria-label="Up 1 kHz">
            +1k
          </button>
        </div>
      </div>

      <dl className="vfo-facts">
        <div>
          <dt>Dial</dt>
          <dd>{formatHz(dialHz)}</dd>
        </div>
        <div>
          <dt>Centre</dt>
          <dd>{formatHz(centerHz)}</dd>
        </div>
        <div>
          <dt>Offset</dt>
          <dd>{offsetLabel(modeInfo.offsetHz)}</dd>
        </div>
      </dl>

      <div className="field-row">
        <label>
          <span>Band</span>
          <select value={band} onChange={(e) => setBand(e.target.value)}>
            {BANDS.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name}
              </option>
            ))}
          </select>
        </label>
        <label>
          <span>Mode</span>
          <select value={modeInfo.id} onChange={(e) => chooseMode(e.target.value)}>
            {MODE_INFOS.filter((m) => m.family !== "picture").map((m) => (
              <option key={m.id} value={m.id}>
                {m.name}
              </option>
            ))}
          </select>
        </label>
      </div>

      {siblings.length > 0 && (
        <label className="field">
          <span>Band-mode (sub-mode)</span>
          <select
            value=""
            onChange={(e) => {
              if (e.target.value) chooseMode(e.target.value);
            }}
          >
            <option value="">{modeInfo.name} — choose a sibling format</option>
            {siblings.map((m) => (
              <option key={m.id} value={m.id}>
                {m.name}
                {m.nativeId ? "" : " (no modem)"}
              </option>
            ))}
          </select>
        </label>
      )}

      {modeInfo.nativeId && params.tone !== undefined && (
        <label className="field">
          <span>Audio offset</span>
          <input
            type="range"
            min={300}
            max={2800}
            step={5}
            value={params.tone}
            onChange={(e) => setParam("tone", Number(e.target.value))}
            style={{
              background: `linear-gradient(90deg, var(--accent) ${
                ((params.tone - 300) / 2500) * 100
              }%, #1b2430 ${((params.tone - 300) / 2500) * 100}%)`,
            }}
          />
          <b className="field-value">{Math.round(params.tone)} Hz</b>
        </label>
      )}

      <div className="bookmarks">
        <div className="card-sub">
          <h4>Bookmarks</h4>
          <span>{bookmarks.length}</span>
        </div>
        <form
          className="bookmark-add"
          onSubmit={(e) => {
            e.preventDefault();
            addBookmark(label.trim());
            setLabel("");
          }}
        >
          <input
            value={label}
            onChange={(e) => setLabel(e.target.value)}
            placeholder={`${modeInfo.name} on ${band}`}
            aria-label="Bookmark label"
          />
          <button type="submit" className="btn small">
            Save
          </button>
        </form>
        {bookmarks.length === 0 ? (
          <p className="hint">Saved dial/centre frequencies appear here.</p>
        ) : (
          <ul className="bookmark-list">
            {bookmarks.map((b) => (
              <li key={b.id}>
                <button className="bookmark-restore" onClick={() => restoreBookmark(b)}>
                  <b>{b.label}</b>
                  <span>
                    {formatHz(displayHz(b.dialHz, 0, b.vfo))} · {b.modeId.toUpperCase()} · {b.band}
                  </span>
                </button>
                <button
                  className="link"
                  onClick={() => removeBookmark(b.id)}
                  aria-label={`Delete bookmark ${b.label}`}
                >
                  Remove
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>

      <button className="disclosure" onClick={() => setShowInfo((v) => !v)} aria-expanded={showInfo}>
        Mode info {showInfo ? "−" : "+"}
      </button>
      {showInfo && (
        <dl className="mode-info">
          <div>
            <dt>Mode</dt>
            <dd>{modeInfo.name}</dd>
          </div>
          <div>
            <dt>Family</dt>
            <dd>{modeInfo.family}</dd>
          </div>
          <div>
            <dt>Bandwidth</dt>
            <dd>{modeInfo.bandwidth} Hz</dd>
          </div>
          <div>
            <dt>Baud</dt>
            <dd>{modeInfo.baud || "frame"}</dd>
          </div>
          <div>
            <dt>Slot</dt>
            <dd>{modeInfo.slotSeconds ? `${modeInfo.slotSeconds} s` : "continuous"}</dd>
          </div>
          <div>
            <dt>Offset</dt>
            <dd>{offsetLabel(modeInfo.offsetHz)}</dd>
          </div>
          <div>
            <dt>Modem</dt>
            <dd>{modeInfo.nativeId ? "built in" : "catalogued only"}</dd>
          </div>
        </dl>
      )}
      <p className="hint">{modeInfo.summary}</p>
    </section>
  );
}
