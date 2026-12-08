import { useEffect, useRef } from "react";
import type { RadioEngine } from "../audio/engine";

const MAX_HZ = 3000;

function palette(): Uint8Array {
  // dark -> indigo -> mint -> white
  const stops: [number, number, number][] = [
    [8, 11, 16],
    [22, 34, 58],
    [34, 92, 122],
    [86, 226, 200],
    [238, 255, 248],
  ];
  const table = new Uint8Array(256 * 3);
  for (let i = 0; i < 256; i++) {
    const t = (i / 255) * (stops.length - 1);
    const a = Math.floor(t);
    const b = Math.min(stops.length - 1, a + 1);
    const f = t - a;
    for (let k = 0; k < 3; k++) {
      table[i * 3 + k] = Math.round(stops[a][k] + (stops[b][k] - stops[a][k]) * f);
    }
  }
  return table;
}

interface Props {
  engine: RadioEngine;
  live: boolean;
  tone: number;
  bandwidth: number;
  /** Audio passband shown, Hz. */
  span?: number;
  paused?: boolean;
  onTune?: (hz: number) => void;
}

export default function Waterfall({
  engine,
  live,
  tone,
  bandwidth,
  span = MAX_HZ,
  paused = false,
  onTune,
}: Props) {
  const wf = useRef<HTMLCanvasElement>(null);
  const ov = useRef<HTMLCanvasElement>(null);
  const liveRef = useRef(live);
  liveRef.current = live;
  const pausedRef = useRef(paused);
  pausedRef.current = paused;
  const toneRef = useRef(tone);
  toneRef.current = tone;

  useEffect(() => {
    const canvas = wf.current;
    if (!canvas) return;
    const bins = new Uint8Array(1024);
    const lut = palette();
    let raf = 0;
    let frame = 0;

    const draw = () => {
      raf = requestAnimationFrame(draw);
      frame++;
      if (frame % 2) return; // ~30 rows a second

      const w = canvas.clientWidth;
      const h = canvas.clientHeight;
      if (!w || !h) return;
      if (canvas.width !== w || canvas.height !== h) {
        canvas.width = w;
        canvas.height = h;
      }
      const c = canvas.getContext("2d");
      if (!c) return;

      // Time runs down: shift the existing picture down, then paint the newest
      // spectrum across the top row. Frequency runs left to right.
      if (!pausedRef.current) {
        c.globalCompositeOperation = "copy";
        c.drawImage(canvas, 0, 0, w, Math.max(0, h - 2), 0, 2, w, Math.max(0, h - 2));
        c.globalCompositeOperation = "source-over";
      }

      const sr = liveRef.current ? engine.spectrum(bins) : 0;
      if (pausedRef.current) return;

      const low = Math.max(
        0,
        Math.min(MAX_HZ - span, toneRef.current - span / 2),
      );
      const row = c.createImageData(w, 2);
      for (let x = 0; x < w; x++) {
        let idx = 0;
        if (sr > 0) {
          const hz = low + (x / Math.max(1, w - 1)) * span;
          const bin = Math.round((hz / (sr / 2)) * bins.length);
          const v = bins[Math.min(bins.length - 1, Math.max(0, bin))] ?? 0;
          idx = Math.max(0, Math.min(255, Math.round((v - 18) * 1.4)));
        }
        const r = lut[idx * 3];
        const g = lut[idx * 3 + 1];
        const b = lut[idx * 3 + 2];
        for (let y = 0; y < 2; y++) {
          const i = (y * w + x) * 4;
          row.data[i] = r;
          row.data[i + 1] = g;
          row.data[i + 2] = b;
          row.data[i + 3] = 255;
        }
      }
      c.putImageData(row, 0, 0);
    };

    raf = requestAnimationFrame(draw);
    return () => cancelAnimationFrame(raf);
  }, [engine, span]);

  useEffect(() => {
    const canvas = ov.current;
    if (!canvas) return;
    const paint = () => {
      const w = canvas.clientWidth;
      const h = canvas.clientHeight;
      if (!w || !h) return;
      if (canvas.width !== w || canvas.height !== h) {
        canvas.width = w;
        canvas.height = h;
      }
      const c = canvas.getContext("2d");
      if (!c) return;
      c.clearRect(0, 0, w, h);

      const low = Math.max(0, Math.min(MAX_HZ - span, tone - span / 2));
      const plotBottom = Math.max(1, h - 18);
      const step = span > 2200 ? 500 : span > 1200 ? 250 : span > 500 ? 100 : 50;
      c.font = "10px ui-monospace, Consolas, monospace";
      c.textBaseline = "middle";
      c.textAlign = "center";

      // Labels sit on a dark strip below the plot, not over it.
      c.fillStyle = "rgba(7,10,14,0.88)";
      c.fillRect(0, h - 18, w, 18);

      for (let hz = Math.ceil(low / step) * step; hz <= low + span; hz += step) {
        const x = ((hz - low) / span) * w;
        c.strokeStyle = "rgba(255,255,255,0.055)";
        c.beginPath();
        c.moveTo(Math.round(x) + 0.5, 0);
        c.lineTo(Math.round(x) + 0.5, plotBottom);
        c.stroke();
        if (hz > 0) {
          c.fillStyle = "rgba(190,204,222,0.58)";
          c.fillText(`${Math.round(hz)}`, Math.max(18, Math.min(w - 18, x)), h - 9);
        }
      }

      // The passband is vertical because frequency is horizontal.
      const left = ((tone - bandwidth / 2 - low) / span) * w;
      const right = ((tone + bandwidth / 2 - low) / span) * w;
      c.fillStyle = "rgba(94,234,212,0.10)";
      c.fillRect(left, 0, Math.max(0, right - left), plotBottom);
      c.strokeStyle = "rgba(94,234,212,0.45)";
      c.beginPath();
      c.moveTo(Math.round(left) + 0.5, 0);
      c.lineTo(Math.round(left) + 0.5, plotBottom);
      c.moveTo(Math.round(right) + 0.5, 0);
      c.lineTo(Math.round(right) + 0.5, plotBottom);
      c.stroke();

      const cx = ((tone - low) / span) * w;
      c.strokeStyle = "rgba(94,234,212,0.26)";
      c.setLineDash([3, 5]);
      c.beginPath();
      c.moveTo(Math.round(cx) + 0.5, 0);
      c.lineTo(Math.round(cx) + 0.5, plotBottom);
      c.stroke();
      c.setLineDash([]);

      c.textAlign = "right";
      c.fillStyle = "rgba(148,163,184,0.55)";
      c.fillText("TIME ↓", w - 10, 10);
    };

    paint();
    const ro = new ResizeObserver(paint);
    ro.observe(canvas);
    return () => ro.disconnect();
  }, [tone, bandwidth, span]);

  return (
    <div className={onTune ? "wf-wrap tunable" : "wf-wrap"}>
      <canvas ref={wf} className="wf" aria-hidden="true" />
      <canvas ref={ov} className="wf-overlay" aria-hidden="true" />
      {onTune && (
        <button
          className="wf-click"
          aria-label="Tune by clicking the waterfall"
          onClick={(e) => {
            const box = e.currentTarget.getBoundingClientRect();
            const frac = (e.clientX - box.left) / Math.max(1, box.width);
            const low = Math.max(0, Math.min(MAX_HZ - span, tone - span / 2));
            onTune(Math.max(0, Math.min(span, low + frac * span)));
          }}
        />
      )}
      {!live && <span className="wf-hint">Audio off — press Listen to receive</span>}
      {paused && live && <span className="wf-hint">Paused</span>}
    </div>
  );
}
