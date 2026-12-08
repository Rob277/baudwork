import { useMemo, useRef } from "react";
import Waterfall from "../components/Waterfall";
import VfoPanel from "../components/VfoPanel";
import AudioPanel from "../components/AudioPanel";
import { RasterView, rasterFromFile, testCard } from "../components/Raster";
import { useWorkbench } from "../state/workbench";
import { availability } from "../data/modes";

function fillPercent(min: number, max: number, value: number): number {
  if (max === min) return 0;
  return Math.round(((value - min) / (max - min)) * 100);
}

export default function Operate() {
  const {
    modeInfo,
    spec,
    params,
    setParam,
    engine,
    listening,
    received,
    raster,
    clearRx,
    draft,
    setDraft,
    transmit,
    transmitPicture,
    txing,
    stopTransmit,
    audio,
    source,
    sourceName,
    loadSource,
    setError,
    go,
    toggleListen,
  } = useWorkbench();

  const fileInput = useRef<HTMLInputElement>(null);
  const availabilityKind = availability(modeInfo);
  const editable = spec ? spec.params.filter((p) => p.max > p.min) : [];
  const fixed = spec ? spec.params.filter((p) => p.max === p.min) : [];
  const preview = useMemo(() => source ?? testCard(), [source]);

  const copyReceived = async () => {
    try {
      await navigator.clipboard.writeText(received);
    } catch {
      setError("The browser blocked clipboard access.");
    }
  };

  const pickImage = async (file: File) => {
    try {
      const next = await rasterFromFile(file);
      loadSource(next, file.name);
      setError(null);
    } catch {
      setError("That file could not be read as an image.");
    }
  };

  return (
    <div className="page operate-page">
      <header className="page-head compact-head">
        <div>
          <p className="eyebrow">Operate</p>
          <h1>{modeInfo.name}</h1>
          <p className="lede">
            {modeInfo.summary} · {modeInfo.bandwidth} Hz
            {modeInfo.nativeId ? " · modem ready" : " · catalogue entry"}
          </p>
        </div>
        <div className="head-actions">
          <button className={listening ? "btn on" : "btn"} onClick={() => void toggleListen()}>
            {listening ? "Listening" : "Listen"}
          </button>
          <button
            className={txing ? "btn tx on" : "btn tx"}
            onClick={() => (txing ? stopTransmit() : void transmit())}
            disabled={!spec || (!spec.image && !draft.trim())}
          >
            {txing ? "Stop" : "Transmit"}
          </button>
        </div>
      </header>

      {availabilityKind !== "native" && (
        <div className="infobar warn">
          <b>{modeInfo.name} has no modem in this build.</b>
          <span>
            {modeInfo.note ??
              "Its waveform is catalogued with real timing and bandwidth, but transmit is disabled so nothing false goes on the air."}
          </span>
          <button className="link" onClick={() => go("modes")}>
            Pick a working mode
          </button>
        </div>
      )}

      <div className="operate-grid">
        <div className="operate-main">
          <section className="panel">
            {audio.waterfall ? (
              <Waterfall
                engine={engine}
                live={listening}
                tone={params.tone ?? 1500}
                bandwidth={modeInfo.bandwidth}
                span={3000 / audio.waterfallZoom}
                onTune={
                  params.tone !== undefined
                    ? (hz) => setParam("tone", Math.max(300, Math.min(2800, hz)))
                    : undefined
                }
              />
            ) : (
              <div className="wf-off">Waterfall hidden — enable it in the audio panel.</div>
            )}

            <div className="controls">
              {editable.map((p) => {
                const value = params[p.key] ?? p.def;
                const pct = fillPercent(p.min, p.max, value);
                return (
                  <label className="ctl" key={p.key}>
                    <span className="ctl-head">
                      <span>{p.label}</span>
                      <b>
                        {Math.round(value * 10) / 10} {p.unit}
                      </b>
                    </span>
                    <input
                      type="range"
                      min={p.min}
                      max={p.max}
                      step={p.step}
                      value={value}
                      aria-label={`${p.label} in ${p.unit}`}
                      onChange={(e) => setParam(p.key, Number(e.target.value))}
                      style={{
                        background: `linear-gradient(90deg, var(--accent) ${pct}%, #1b2430 ${pct}%)`,
                      }}
                    />
                  </label>
                );
              })}

              <div className="facts">
                {fixed.map((p) => (
                  <span className="fact" key={p.key}>
                    {p.def} {p.unit}
                  </span>
                ))}
                <span className="fact">{modeInfo.bandwidth} Hz wide</span>
                <span className="fact">{modeInfo.offsetHz} Hz offset</span>
              </div>
            </div>
          </section>

          <section className="panel">
            <div className="panel-head">
              <h2>Received</h2>
              <div className="panel-actions">
                <button className="link" onClick={() => void copyReceived()} disabled={!received}>
                  Copy
                </button>
                <button className="link" onClick={clearRx} disabled={!received && !raster}>
                  Clear
                </button>
              </div>
            </div>
            <div className="rx">
              {raster && <RasterView raster={raster} />}
              {received ? (
                <span className="rx-text">{received}</span>
              ) : (
                !raster && (
                  <p className="empty">
                    {!spec
                      ? "No demodulator for this mode, so nothing will appear here."
                      : listening
                        ? spec.image
                          ? "Listening for a picture. Frames appear as they arrive."
                          : "Listening. Nothing readable on the dial yet."
                        : "Press Listen to decode off the air, or Transmit to send."}
                  </p>
                )
              )}
            </div>
          </section>

          {spec?.image && spec.encodeImage ? (
            <section className="panel compose image">
              <div className="src">
                <RasterView raster={preview} className="thumb" />
                <div className="src-meta">
                  <span className="src-name">{sourceName}</span>
                  <span className="src-dim">{modeInfo.name} · one frame per transmission</span>
                </div>
              </div>
              <button className="btn file" onClick={() => fileInput.current?.click()}>
                Choose image
              </button>
              <input
                ref={fileInput}
                type="file"
                accept="image/*"
                hidden
                onChange={(e) => {
                  const file = e.target.files?.[0];
                  if (file) void pickImage(file);
                  e.target.value = "";
                }}
              />
              <button
                className={txing ? "btn tx on" : "btn send"}
                onClick={() => (txing ? stopTransmit() : void transmitPicture(preview))}
              >
                {txing ? "Stop" : "Send frame"}
              </button>
            </section>
          ) : (
            <section className="panel compose">
              <input
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === "Enter") void transmit();
                }}
                placeholder={spec ? "Type a message" : "This mode has no encoder in this build"}
                aria-label="Message to transmit"
                disabled={!spec}
              />
              <button
                className="btn send"
                onClick={() => void transmit()}
                disabled={!spec || !draft.trim()}
              >
                {txing ? "Stop" : `Send · ${modeInfo.name}`}
              </button>
            </section>
          )}
        </div>

        <aside className="operate-side">
          <VfoPanel />
          <AudioPanel compact />
        </aside>
      </div>
    </div>
  );
}
