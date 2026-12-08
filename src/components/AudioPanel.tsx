import { useCallback, useEffect, useState } from "react";
import { useWorkbench } from "../state/workbench";
import type { AudioDevice } from "../audio/engine";

const RATES = [48000, 44100, 22050];
const BUFFERS = [256, 512, 1024, 2048];

export default function AudioPanel({ compact = false }: { compact?: boolean }) {
  const { audio, setAudio, engine, listening, level, outLevel, snr, hardwareRate, setError } =
    useWorkbench();
  const [devices, setDevices] = useState<AudioDevice[]>([]);

  const refresh = useCallback(async () => {
    setDevices(await engine.devices());
  }, [engine]);

  useEffect(() => {
    void refresh();
    const media = navigator.mediaDevices;
    if (!media?.addEventListener) return;
    const onChange = () => void refresh();
    media.addEventListener("devicechange", onChange);
    return () => media.removeEventListener("devicechange", onChange);
  }, [refresh]);

  const inputs = devices.filter((d) => d.kind === "input");
  const outputs = devices.filter((d) => d.kind === "output");

  return (
    <section className={compact ? "card audio compact" : "card audio"} aria-label="Audio settings">
      <header className="card-head">
        <h3>Audio</h3>
        <button className="link" onClick={() => void refresh()}>
          Refresh devices
        </button>
      </header>

      <label className="field">
        <span>Input device (receive)</span>
        <select
          value={audio.inputDevice}
          onChange={(e) => setAudio((prev) => ({ ...prev, inputDevice: e.target.value }))}
        >
          <option value="">System default</option>
          {inputs.map((d) => (
            <option key={d.deviceId} value={d.deviceId}>
              {d.label}
            </option>
          ))}
        </select>
      </label>

      <label className="field">
        <span>Input level</span>
        <div className="inline-range">
          <input
            type="range"
            min={0}
            max={100}
            value={audio.inputLevel}
            onChange={(e) => setAudio((prev) => ({ ...prev, inputLevel: Number(e.target.value) }))}
            style={{
              background: `linear-gradient(90deg, var(--accent) ${audio.inputLevel}%, #1b2430 ${audio.inputLevel}%)`,
            }}
          />
          <b>{audio.inputLevel}%</b>
        </div>
      </label>

      <label className="field">
        <span>Output device (transmit)</span>
        <select
          value={audio.outputDevice}
          onChange={(e) => setAudio((prev) => ({ ...prev, outputDevice: e.target.value }))}
        >
          <option value="">System default</option>
          {outputs.map((d) => (
            <option key={d.deviceId} value={d.deviceId}>
              {d.label}
            </option>
          ))}
        </select>
      </label>

      <label className="field">
        <span>Output level</span>
        <div className="inline-range">
          <input
            type="range"
            min={0}
            max={100}
            value={audio.outputLevel}
            onChange={(e) => setAudio((prev) => ({ ...prev, outputLevel: Number(e.target.value) }))}
            style={{
              background: `linear-gradient(90deg, var(--accent) ${audio.outputLevel}%, #1b2430 ${audio.outputLevel}%)`,
            }}
          />
          <b>{audio.outputLevel}%</b>
        </div>
      </label>

      <label className="field">
        <span>Drive (transmit gain)</span>
        <div className="inline-range">
          <input
            type="range"
            min={0}
            max={100}
            value={audio.drive}
            onChange={(e) => {
              const drive = Number(e.target.value);
              setAudio((prev) => ({ ...prev, drive }));
              engine.configure({ drive: drive / 100 });
            }}
            style={{
              background: `linear-gradient(90deg, var(--warm) ${audio.drive}%, #1b2430 ${audio.drive}%)`,
            }}
          />
          <b>{audio.drive}%</b>
        </div>
      </label>

      <div className="field-row">
        <label>
          <span>Sample rate</span>
          <select
            value={audio.sampleRate}
            onChange={(e) => {
              setAudio((prev) => ({ ...prev, sampleRate: Number(e.target.value) }));
              setError("Sample rate applies to the next audio session — press Listen again.");
            }}
          >
            {RATES.map((r) => (
              <option key={r} value={r}>
                {r} Hz
              </option>
            ))}
          </select>
        </label>
        <label>
          <span>Buffer</span>
          <select
            value={audio.bufferSize}
            onChange={(e) =>
              setAudio((prev) => ({ ...prev, bufferSize: Number(e.target.value) }))
            }
          >
            {BUFFERS.map((b) => (
              <option key={b} value={b}>
                {b} samples
              </option>
            ))}
          </select>
        </label>
      </div>

      <div className="field-row">
        <label>
          <span>Audio format</span>
          <select
            value={audio.format}
            onChange={(e) =>
              setAudio((prev) => ({
                ...prev,
                format: e.target.value as "wave" | "mme" | "directsound",
              }))
            }
          >
            <option value="wave">Wave (WASAPI)</option>
            <option value="mme">MME</option>
            <option value="directsound">DirectSound</option>
          </select>
        </label>
        <label>
          <span>Waterfall</span>
          <select
            value={audio.waterfall ? "on" : "off"}
            onChange={(e) =>
              setAudio((prev) => ({ ...prev, waterfall: e.target.value === "on" }))
            }
          >
            <option value="on">On</option>
            <option value="off">Off</option>
          </select>
        </label>
      </div>

      <label className="field">
        <span>Waterfall zoom ×{audio.waterfallZoom}</span>
        <input
          type="range"
          min={1}
          max={4}
          step={0.5}
          value={audio.waterfallZoom}
          onChange={(e) =>
            setAudio((prev) => ({ ...prev, waterfallZoom: Number(e.target.value) }))
          }
          style={{
            background: `linear-gradient(90deg, var(--accent) ${
              ((audio.waterfallZoom - 1) / 3) * 100
            }%, #1b2430 ${((audio.waterfallZoom - 1) / 3) * 100}%)`,
          }}
        />
      </label>

      <div className="audio-meters">
        <div>
          <span>In</span>
          <div className="meter wide">
            <div className="meter-fill" style={{ width: `${Math.round(level * 100)}%` }} />
          </div>
        </div>
        <div>
          <span>Out</span>
          <div className="meter wide out">
            <div className="meter-fill" style={{ width: `${Math.round(outLevel * 100)}%` }} />
          </div>
        </div>
      </div>

      <p className="hint mono">
        {listening ? `Capture open · ${hardwareRate} Hz` : "Capture closed"} · SNR {snr} dB
      </p>
      <p className="hint">
        Browsers mix audio through the OS; the native build talks WASAPI exclusive directly.
        Device labels appear after microphone permission is granted.
      </p>
    </section>
  );
}
