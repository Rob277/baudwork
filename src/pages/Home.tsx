import { useWorkbench } from "../state/workbench";
import { MODE_TOTALS } from "../data/modes";
import { formatHz } from "../lib/freq";

export default function Home() {
  const {
    modeInfo,
    dialHz,
    band,
    go,
    qsos,
    bookmarks,
    prefs,
    listening,
    rigConnected,
    rig,
    audio,
    spec,
    toggleListen,
  } = useWorkbench();

  const recent = [...qsos].sort((a, b) => b.date.localeCompare(a.date)).slice(0, 6);

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">Dashboard</p>
          <h1>HF, all on one bench.</h1>
          <p className="lede">
            {MODE_TOTALS.total} modes catalogued — {MODE_TOTALS.data} data and{" "}
            {MODE_TOTALS.picture} picture, {MODE_TOTALS.nativeTotal} with working modems.
            Audio stays on this machine.
          </p>
        </div>
        <div className="head-actions">
          <button className="btn" onClick={() => void toggleListen()}>
            {listening ? "Stop listening" : "Start listening"}
          </button>
          <button className="btn primary" onClick={() => go("operate")}>
            Operate {modeInfo.name}
          </button>
        </div>
      </header>

      <section className="hero card">
        <div className="hero-mode">
          <span className="eyebrow">On the dial</span>
          <div className="hero-freq mono">
            {formatHz(dialHz)}
            <span>MHz</span>
          </div>
          <div className="hero-tags">
            <span className="tag accent">{modeInfo.name}</span>
            <span className="tag">{band}</span>
            <span className="tag">{modeInfo.bandwidth} Hz</span>
            <span className={spec ? "tag good" : "tag warn"}>
              {spec ? "modem ready" : "catalogue only"}
            </span>
          </div>
        </div>
        <div className="hero-steps">
          <div>
            <b>1</b>
            <span>Pick a mode and band</span>
          </div>
          <div>
            <b>2</b>
            <span>Set the rig on the calling frequency</span>
          </div>
          <div>
            <b>3</b>
            <span>Press Listen and watch the waterfall</span>
          </div>
        </div>
      </section>

      <section className="stats-grid" id="status">
        <div className="stat card">
          <span>QSOs logged</span>
          <b>{qsos.length}</b>
          <button className="link" onClick={() => go("log")}>
            Open log
          </button>
        </div>
        <div className="stat card">
          <span>Bookmarks</span>
          <b>{bookmarks.length}</b>
          <button className="link" onClick={() => go("operate", "bookmarks")}>
            Manage
          </button>
        </div>
        <div className="stat card">
          <span>Capture</span>
          <b>{listening ? "Live" : "Idle"}</b>
          <span className="stat-note">
            {audio.sampleRate} Hz · {audio.bufferSize} smp
          </span>
        </div>
        <div className="stat card">
          <span>Rig link</span>
          <b>{rigConnected ? "Connected" : "None"}</b>
          <span className="stat-note">
            {rig.ptt.toUpperCase()} PTT · {rig.cat}
          </span>
        </div>
      </section>

      <section className="card" id="quickstart">
        <header className="card-head">
          <h3>Quick start</h3>
          <span className="hint">Callsign {prefs.callsign || "not set"}</span>
        </header>
        <ol className="steps">
          <li>
            <b>Set your station</b>
            <p>
              Add your callsign and grid in Setup. Macros use them for CQ and sign-off.
            </p>
            <button className="link" onClick={() => go("setup")}>
              Open preferences
            </button>
          </li>
          <li>
            <b>Choose a band and mode</b>
            <p>
              The VFO panel carries per-band calling frequencies, so changing band lands
              you where the mode actually lives.
            </p>
            <button className="link" onClick={() => go("modes")}>
              Browse the mode catalogue
            </button>
          </li>
          <li>
            <b>Patch rig audio</b>
            <p>
              Select the rig's USB codec as both input and output, then set the drive
              level so ALC stays out of the red.
            </p>
            <button className="link" onClick={() => go("rig", "audio")}>
              Audio setup
            </button>
          </li>
          <li>
            <b>Listen, then transmit</b>
            <p>
              Decode first. Transmit only when the waterfall is clear and the frequency
              is free.
            </p>
          </li>
        </ol>
      </section>

      <div className="two-col">
        <section className="card" id="activity">
          <header className="card-head">
            <h3>Recent QSOs</h3>
            <button className="link" onClick={() => go("log")}>
              All contacts
            </button>
          </header>
          {recent.length === 0 ? (
            <p className="empty-pad">
              Nothing logged yet. Complete a contact, then add it from the log page.
            </p>
          ) : (
            <table className="table">
              <thead>
                <tr>
                  <th>Call</th>
                  <th>Mode</th>
                  <th>Band</th>
                  <th>UTC</th>
                </tr>
              </thead>
              <tbody>
                {recent.map((q) => (
                  <tr key={q.id}>
                    <td className="mono strong">{q.call}</td>
                    <td>{q.modeId.toUpperCase()}</td>
                    <td>{q.band}</td>
                    <td className="mono">{q.date.slice(0, 16).replace("T", " ")}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        <section className="card">
          <header className="card-head">
            <h3>Bookmarks</h3>
            <button className="link" onClick={() => go("operate", "bookmarks")}>
              Open VFO
            </button>
          </header>
          {bookmarks.length === 0 ? (
            <p className="empty-pad">
              Save the frequencies you return to — a net, a calling channel, a favourite
              beacon.
            </p>
          ) : (
            <ul className="mini-list">
              {bookmarks.slice(0, 6).map((b) => (
                <li key={b.id}>
                  <b>{b.label}</b>
                  <span className="mono">
                    {formatHz(b.dialHz)} · {b.band}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>

      <section className="card notice-card">
        <header className="card-head">
          <h3>What this build can do</h3>
          <span className="tag accent">honest limits</span>
        </header>
        <p>
          Working modems: CW, RTTY (45/75/wide), PSK31 through PSK1000, Olivia
          (4/125 to 32/1000), Feld Hell (80/122/245) and the SSTV picture modes. Everything
          else in the catalogue is listed with its real bandwidth, timing and ADIF mapping,
          but transmit is disabled until its modem exists here. FT8, JS8Call, MT63 and the
          VARA-based modes need their own decoders; no placeholder waveforms are generated.
        </p>
      </section>
    </div>
  );
}
