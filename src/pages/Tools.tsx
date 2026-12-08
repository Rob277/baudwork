import { useEffect, useRef, useState } from "react";
import { useWorkbench } from "../state/workbench";
import { expandMacro, uid } from "../state/store";
import { modeById } from "../modes";
import { paramDefaults } from "../modes/types";
import { MORSE } from "../modes/codecs";

type Tab = "macros" | "keyer" | "cw" | "signal" | "fft";

const TABS: { id: Tab; label: string }[] = [
  { id: "macros", label: "Macros" },
  { id: "keyer", label: "Keyer" },
  { id: "cw", label: "CW reader" },
  { id: "signal", label: "Signal generator" },
  { id: "fft", label: "FFT analyser" },
];

export default function Tools() {
  const [tab, setTab] = useState<Tab>("macros");

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">Tools</p>
          <h1>Bench instruments.</h1>
          <p className="lede">
            Macros, a keyer, a CW reader, a tone generator and a spectrum view — all fed by
            the same audio engine.
          </p>
        </div>
      </header>

      <div className="subtabs" role="tablist">
        {TABS.map((t) => (
          <button
            key={t.id}
            role="tab"
            aria-selected={tab === t.id}
            className={tab === t.id ? "on" : ""}
            onClick={() => setTab(t.id)}
          >
            {t.label}
          </button>
        ))}
      </div>

      {tab === "macros" && <Macros />}
      {tab === "keyer" && <Keyer />}
      {tab === "cw" && <CwReader />}
      {tab === "signal" && <SignalGenerator />}
      {tab === "fft" && <FftAnalyzer />}
    </div>
  );
}

function Macros() {
  const { macros, setMacros, prefs, transmit, spec, setError } = useWorkbench();

  const update = (id: string, patch: { label?: string; text?: string }) =>
    setMacros((prev) => prev.map((m) => (m.id === id ? { ...m, ...patch } : m)));

  return (
    <section className="card" id="macros">
      <header className="card-head">
        <h3>Macros</h3>
        <button
          className="btn small"
          onClick={() =>
            setMacros((prev) => [
              ...prev,
              { id: uid("macro"), label: "New macro", text: "{MYCALL} {CALL} K" },
            ])
          }
        >
          Add macro
        </button>
      </header>
      <p className="hint">
        Placeholders: <code>{"{CALL}"}</code> is the station worked, <code>{"{MYCALL}"}</code>{" "}
        your callsign, <code>{"{GRID}"}</code> your grid, <code>{"{RST}"}</code> a report.
      </p>
      <ul className="macro-list">
        {macros.map((m) => (
          <li key={m.id}>
            <input
              className="macro-label"
              value={m.label}
              onChange={(e) => update(m.id, { label: e.target.value })}
              aria-label="Macro label"
            />
            <input
              value={m.text}
              onChange={(e) => update(m.id, { text: e.target.value })}
              aria-label={`Macro text for ${m.label}`}
            />
            <button
              className="btn small"
              disabled={!spec}
              onClick={() => {
                if (!spec) {
                  setError("Select a mode with a working modem first.");
                  return;
                }
                void transmit(expandMacro(m.text, prefs));
              }}
            >
              Send
            </button>
            <button
              className="link"
              onClick={() => setMacros((prev) => prev.filter((x) => x.id !== m.id))}
            >
              Delete
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}

function Keyer() {
  const { engine, spec } = useWorkbench();
  const [text, setText] = useState("CQ CQ DE N0CALL K");
  const [wpm, setWpm] = useState(20);
  const [tone, setTone] = useState(700);

  const patterns = [...text.toUpperCase()]
    .map((ch) => (ch === " " ? "/" : MORSE[ch] ?? ""))
    .filter(Boolean)
    .join(" ");

  const play = () => {
    const cw = modeById("cw");
    const params = { ...paramDefaults(cw), wpm, tone };
    void engine.play(cw.encode(text, params));
  };

  return (
    <section className="card" id="keyer">
      <header className="card-head">
        <h3>CW keyer</h3>
        <span className="hint">{spec ? "sidetone via the audio output" : "no modem selected"}</span>
      </header>
      <label className="field">
        <span>Message</span>
        <input value={text} onChange={(e) => setText(e.target.value.toUpperCase())} />
      </label>
      <div className="field-row">
        <label>
          <span>Speed</span>
          <div className="inline-range">
            <input
              type="range"
              min={5}
              max={45}
              value={wpm}
              onChange={(e) => setWpm(Number(e.target.value))}
              style={{
                background: `linear-gradient(90deg, var(--accent) ${
                  ((wpm - 5) / 40) * 100
                }%, #1b2430 ${((wpm - 5) / 40) * 100}%)`,
              }}
            />
            <b>{wpm} WPM</b>
          </div>
        </label>
        <label>
          <span>Sidetone</span>
          <div className="inline-range">
            <input
              type="range"
              min={400}
              max={1000}
              step={10}
              value={tone}
              onChange={(e) => setTone(Number(e.target.value))}
              style={{
                background: `linear-gradient(90deg, var(--accent) ${
                  ((tone - 400) / 600) * 100
                }%, #1b2430 ${((tone - 400) / 600) * 100}%)`,
              }}
            />
            <b>{tone} Hz</b>
          </div>
        </label>
      </div>
      <div className="morse-view mono">{patterns || "—"}</div>
      <div className="form-actions">
        <button className="btn primary" onClick={play} disabled={!text.trim()}>
          Play sidetone
        </button>
        <button className="btn" onClick={() => engine.stopPlayback()}>
          Stop
        </button>
      </div>
      <p className="hint">
        The keyer generates real Morse audio through the CW modem, so the sidetone matches
        what goes on the air.
      </p>
    </section>
  );
}

function CwReader() {
  const { engine, listening, setError } = useWorkbench();
  const [copy, setCopy] = useState("");

  const read = () => {
    if (!listening) {
      setError("Start listening first so there is audio to read.");
      return;
    }
    const cw = modeById("cw");
    const result = cw.decode(engine.recent(6), paramDefaults(cw));
    setCopy(result.text || "Nothing readable in the last six seconds.");
  };

  return (
    <section className="card" id="cw-reader">
      <header className="card-head">
        <h3>CW reader</h3>
        <span className="hint">{listening ? "capture live" : "capture closed"}</span>
      </header>
      <p className="hint">
        Decodes the last six seconds of receiver audio with adaptive speed detection. Tune
        so the signal sits near 700 Hz and is comfortably above the noise.
      </p>
      <div className="form-actions">
        <button className="btn primary" onClick={read}>
          Decode last 6 s
        </button>
        <button className="btn" onClick={() => setCopy("")} disabled={!copy}>
          Clear
        </button>
      </div>
      <pre className="rx-text mono cw-copy">{copy || "—"}</pre>
    </section>
  );
}

function SignalGenerator() {
  const { engine } = useWorkbench();
  const [freq, setFreq] = useState(1000);
  const [level, setLevel] = useState(30);
  const [seconds, setSeconds] = useState(3);

  return (
    <section className="card" id="signal">
      <header className="card-head">
        <h3>Signal generator</h3>
        <span className="hint">sine, through the selected output</span>
      </header>
      <div className="field-row">
        <label>
          <span>Frequency</span>
          <div className="inline-range">
            <input
              type="range"
              min={300}
              max={2800}
              step={10}
              value={freq}
              onChange={(e) => setFreq(Number(e.target.value))}
              style={{
                background: `linear-gradient(90deg, var(--accent) ${
                  ((freq - 300) / 2500) * 100
                }%, #1b2430 ${((freq - 300) / 2500) * 100}%)`,
              }}
            />
            <b>{freq} Hz</b>
          </div>
        </label>
        <label>
          <span>Level</span>
          <div className="inline-range">
            <input
              type="range"
              min={1}
              max={100}
              value={level}
              onChange={(e) => setLevel(Number(e.target.value))}
              style={{
                background: `linear-gradient(90deg, var(--warm) ${level}%, #1b2430 ${level}%)`,
              }}
            />
            <b>{level}%</b>
          </div>
        </label>
        <label>
          <span>Duration</span>
          <input
            type="number"
            min={1}
            max={30}
            value={seconds}
            onChange={(e) => setSeconds(Number(e.target.value))}
          />
        </label>
      </div>
      <div className="form-actions">
        <button
          className="btn primary"
          onClick={() => engine.playTone(freq, seconds, level / 100)}
        >
          Play tone
        </button>
        <button className="btn" onClick={() => engine.stopPlayback()}>
          Stop
        </button>
      </div>
      <p className="hint">
        Use a tone to set the rig's data-input level and to check that the correct output
        device is selected. Keep the level low.
      </p>
    </section>
  );
}

function FftAnalyzer() {
  const { engine, listening } = useWorkbench();
  const canvas = useRef<HTMLCanvasElement>(null);
  const [peak, setPeak] = useState<{ hz: number; db: number } | null>(null);

  useEffect(() => {
    let raf = 0;
    let frames = 0;
    const bins = new Float32Array(4096);

    const draw = () => {
      raf = requestAnimationFrame(draw);
      const el = canvas.current;
      if (!el) return;
      const w = el.clientWidth;
      const h = el.clientHeight;
      if (!w || !h) return;
      if (el.width !== w || el.height !== h) {
        el.width = w;
        el.height = h;
      }
      const c = el.getContext("2d");
      if (!c) return;

      c.clearRect(0, 0, w, h);
      c.fillStyle = "#070a0e";
      c.fillRect(0, 0, w, h);

      c.strokeStyle = "rgba(255,255,255,0.06)";
      c.fillStyle = "rgba(190,204,222,0.4)";
      c.font = "10px ui-monospace, Consolas, monospace";
      for (let db = 0; db >= -100; db -= 20) {
        const y = ((0 - db) / 100) * h;
        c.beginPath();
        c.moveTo(30, y + 0.5);
        c.lineTo(w, y + 0.5);
        c.stroke();
        c.fillText(`${db}`, 6, y + 3);
      }
      for (let hz = 0; hz <= 3000; hz += 500) {
        const x = 30 + (hz / 3000) * (w - 30);
        c.beginPath();
        c.moveTo(x, 0);
        c.lineTo(x, h);
        c.stroke();
        if (hz > 0) c.fillText(`${hz}`, x - 8, h - 6);
      }

      const sr = listening ? engine.floatSpectrum(bins) : 0;
      if (!sr) {
        c.fillStyle = "rgba(190,204,222,0.5)";
        c.fillText("Press Listen to feed the analyser", 44, 22);
        return;
      }

      const nyquist = sr / 2;
      const perBin = nyquist / bins.length;
      const maxBin = Math.floor(3000 / perBin);

      c.beginPath();
      let bestDb = -Infinity;
      let bestHz = 0;
      for (let i = 1; i < maxBin; i++) {
        const x = 30 + (i / maxBin) * (w - 30);
        const db = Math.max(-100, Math.min(0, bins[i]));
        const y = ((0 - db) / 100) * h;
        if (i === 1) c.moveTo(x, y);
        else c.lineTo(x, y);
        if (bins[i] > bestDb) {
          bestDb = bins[i];
          bestHz = i * perBin;
        }
      }
      const gradient = c.createLinearGradient(0, h, 0, 0);
      gradient.addColorStop(0, "rgba(94,234,212,0.15)");
      gradient.addColorStop(1, "rgba(94,234,212,0.55)");
      c.strokeStyle = gradient;
      c.lineWidth = 1.4;
      c.stroke();

      frames++;
      if (frames % 20 === 0) {
        setPeak({ hz: bestHz, db: Math.round(bestDb) });
      }
    };

    raf = requestAnimationFrame(draw);
    return () => cancelAnimationFrame(raf);
  }, [engine, listening]);

  return (
    <section className="card" id="fft">
      <header className="card-head">
        <h3>FFT analyser</h3>
        <span className="hint mono">
          {peak ? `peak ${Math.round(peak.hz)} Hz · ${peak.db} dB` : "0–3 kHz passband"}
        </span>
      </header>
      <canvas ref={canvas} className="fft" aria-label="Audio spectrum" />
      <p className="hint">
        {listening
          ? "Live receiver audio. A clean tone should stand as a single spike above the noise floor."
          : "Idle. Start the capture to see the receiver passband."}
      </p>
    </section>
  );
}
