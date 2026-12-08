import { useEffect, useState } from "react";
import { useWorkbench } from "../state/workbench";
import { formatHz } from "../lib/freq";

function utc(now: Date): string {
  return now.toISOString().slice(11, 19);
}

export default function StatusBar() {
  const {
    modeInfo,
    dialHz,
    centerHz,
    band,
    listening,
    pttActive,
    level,
    outLevel,
    snr,
    rig,
    rigConnected,
    vfoMode,
  } = useWorkbench();
  const [now, setNow] = useState(() => new Date());

  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), 1000);
    return () => window.clearInterval(id);
  }, []);

  return (
    <footer className="statusbar" aria-label="Status">
      <span className="status-item utc" title="UTC date and time">
        {now.toISOString().slice(0, 10)} · {utc(now)}Z
      </span>
      <span className="status-sep" />
      <span className={pttActive ? "status-item ptt on" : "status-item ptt"}>
        <i />
        {pttActive ? "TX" : "RX"}
      </span>
      <span className="status-item">
        {modeInfo.name} · {band}
      </span>
      <span className="status-item mono" title={vfoMode === "dial" ? "Dial frequency" : "Centre frequency"}>
        {formatHz(vfoMode === "dial" ? dialHz : centerHz)}
      </span>
      <span className="status-sep" />
      <span className="status-meters" title="Input and output audio level">
        <em>IN</em>
        <span className="meter">
          <span className="meter-fill" style={{ width: `${Math.round(level * 100)}%` }} />
        </span>
        <em>OUT</em>
        <span className="meter">
          <span className="meter-fill out" style={{ width: `${Math.round(outLevel * 100)}%` }} />
        </span>
      </span>
      <span className="status-item mono" title="Estimated signal to noise ratio">
        SNR {listening ? `${snr} dB` : "—"}
      </span>
      <span className="status-spacer" />
      <span className={rigConnected ? "status-item conn on" : "status-item conn"}>
        <i />
        {rigConnected ? `${rig.name || "Rig"} · ${rig.cat}` : "No rig link"}
      </span>
      <span className="status-item mono">
        {listening ? "AUDIO LIVE" : "AUDIO IDLE"} · {modeInfo.nativeId ? "MODEM OK" : "CATALOGUE"}
      </span>
    </footer>
  );
}
