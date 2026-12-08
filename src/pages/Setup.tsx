import { useWorkbench } from "../state/workbench";
import { BANDS } from "../data/bandplan";
import { MODE_INFOS } from "../data/modes";

export default function Setup() {
  const { prefs, setPrefs, resetData, qsos, bookmarks, macros, setError } = useWorkbench();

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">Setup</p>
          <h1>Station preferences.</h1>
          <p className="lede">
            Everything here is stored locally. Nothing is uploaded and no account is needed.
          </p>
        </div>
      </header>

      <section className="card">
        <header className="card-head">
          <h3>Station</h3>
        </header>
        <div className="settings-grid">
          <label>
            <span>Callsign</span>
            <input
              value={prefs.callsign}
              onChange={(e) => setPrefs((prev) => ({ ...prev, callsign: e.target.value.toUpperCase() }))}
              placeholder="N0CALL"
            />
          </label>
          <label>
            <span>Grid locator</span>
            <input
              value={prefs.grid}
              onChange={(e) => setPrefs((prev) => ({ ...prev, grid: e.target.value.toUpperCase() }))}
              placeholder="CN87"
            />
          </label>
          <label>
            <span>Default mode</span>
            <select
              value={prefs.defaultModeId}
              onChange={(e) => setPrefs((prev) => ({ ...prev, defaultModeId: e.target.value }))}
            >
              {MODE_INFOS.filter((m) => m.family !== "picture").map((m) => (
                <option key={m.id} value={m.id}>
                  {m.name}
                  {m.nativeId ? "" : " (catalogue)"}
                </option>
              ))}
            </select>
          </label>
          <label>
            <span>Default band</span>
            <select
              value={prefs.defaultBand}
              onChange={(e) => setPrefs((prev) => ({ ...prev, defaultBand: e.target.value }))}
            >
              {BANDS.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          </label>
          <label>
            <span>VFO default</span>
            <select
              value={prefs.vfoMode}
              onChange={(e) =>
                setPrefs((prev) => ({ ...prev, vfoMode: e.target.value as "dial" | "center" }))
              }
            >
              <option value="dial">Dial frequency</option>
              <option value="center">Centre frequency</option>
            </select>
          </label>
          <label>
            <span>UTC clock</span>
            <select
              value={prefs.utcClock ? "on" : "off"}
              onChange={(e) => setPrefs((prev) => ({ ...prev, utcClock: e.target.value === "on" }))}
            >
              <option value="on">Show UTC</option>
              <option value="off">Hide UTC</option>
            </select>
          </label>
        </div>
        <p className="hint">
          The default mode and band apply to new sessions. The callsign appears in macros and
          ADIF exports.
        </p>
      </section>

      <section className="card">
        <header className="card-head">
          <h3>Transmit safety</h3>
        </header>
        <label className="switch-row">
          <input
            type="checkbox"
            checked={prefs.confirmTransmit}
            onChange={(e) => setPrefs((prev) => ({ ...prev, confirmTransmit: e.target.checked }))}
          />
          <span>
            <b>Ask before each transmission</b>
            <em>Useful while learning the audio levels; skipped for picture frames.</em>
          </span>
        </label>
        <p className="hint">
          Baudwork generates real waveforms. Check the frequency is clear and that your licence
          covers the mode, band and power before transmitting.
        </p>
      </section>

      <section className="card" id="licence">
        <header className="card-head">
          <h3>Licence</h3>
          <span className="tag">your responsibility</span>
        </header>
        <p>
          This program is a tool, not a licence. Operating an amateur station requires the
          authorisation that applies where you transmit. Digital modes carry specific
          identification and bandwidth rules; check your national regulations.
        </p>
        <p className="hint">
          Baudwork includes technology conceptually derived from published amateur mode
          specifications (PSK31/Varicode by Peter Martinez G3PLX, Olivia by Pawel Jalocha
          SP9VRC, ITA2, Feld Hell and the SSTV formats). No proprietary modem is
          reverse-engineered here.
        </p>
      </section>

      <section className="card" id="updates">
        <header className="card-head">
          <h3>Updates & storage</h3>
          <span className="hint mono">version 0.2.0</span>
        </header>
        <p>
          Baudwork runs entirely in this browser window. There is no update service and no
          telemetry. Your log, bookmarks and settings live in this browser profile; export
          the log to ADIF before clearing site data.
        </p>
        <div className="data-row">
          <span>
            <b>{qsos.length}</b> contacts
          </span>
          <span>
            <b>{bookmarks.length}</b> bookmarks
          </span>
          <span>
            <b>{macros.length}</b> macros
          </span>
          <button
            className="btn danger"
            onClick={() => {
              if (window.confirm("Clear the whole QSO log? This cannot be undone.")) {
                resetData("log");
              }
            }}
          >
            Clear log
          </button>
          <button
            className="btn danger"
            onClick={() => {
              if (window.confirm("Delete every bookmark?")) resetData("bookmarks");
            }}
          >
            Clear bookmarks
          </button>
          <button
            className="btn danger"
            onClick={() => {
              if (window.confirm("Restore the default macros?")) {
                resetData("macros");
                setError(null);
              }
            }}
          >
            Reset macros
          </button>
        </div>
      </section>

      <p className="foot">
        Built as a browser workbench over the same modem engine; the native WinUI/WASAPI
        build is a separate delivery target.
      </p>
    </div>
  );
}
