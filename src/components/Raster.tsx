import { useEffect, useRef } from "react";
import type { Raster } from "../modes";

/** A colour bars + gradient card so picture modes work before any file is picked. */
export function testCard(): Raster {
  const w = 320;
  const h = 240;
  const data = new Uint8Array(w * h * 3);
  const bars = [
    [235, 235, 235], [235, 225, 40], [40, 225, 225], [40, 210, 60],
    [220, 50, 220], [220, 50, 50], [50, 60, 220], [15, 15, 15],
  ];
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const at = (y * w + x) * 3;
      if (y < 140) {
        const bar = bars[Math.min(7, Math.floor((x / w) * 8))];
        data[at] = bar[0];
        data[at + 1] = bar[1];
        data[at + 2] = bar[2];
      } else {
        const ramp = Math.round((x / (w - 1)) * 255);
        const value = y > 200 ? ramp : 255 - ramp;
        data[at] = value;
        data[at + 1] = value;
        data[at + 2] = value;
      }
      const cross = Math.abs(y - 172) < 3 || Math.abs(x - w / 2) < 3;
      if (cross && y >= 140 && y <= 200) {
        data[at] = 255;
        data[at + 1] = 145;
        data[at + 2] = 55;
      }
    }
  }
  return { width: w, height: h, data, channels: 3 };
}

function paintRaster(canvas: HTMLCanvasElement, raster: Raster): void {
  canvas.width = Math.max(1, raster.width);
  canvas.height = Math.max(1, raster.height);
  const ctx = canvas.getContext("2d");
  if (!ctx) return;
  const img = ctx.createImageData(canvas.width, canvas.height);
  const colour = (raster.channels ?? 1) === 3;
  for (let i = 0; i < canvas.width * canvas.height; i++) {
    const o = i * 4;
    if (colour) {
      img.data[o] = raster.data[i * 3];
      img.data[o + 1] = raster.data[i * 3 + 1];
      img.data[o + 2] = raster.data[i * 3 + 2];
    } else {
      const ink = raster.data[i] > 100;
      img.data[o] = ink ? 190 : 10;
      img.data[o + 1] = ink ? 242 : 14;
      img.data[o + 2] = ink ? 222 : 20;
    }
    img.data[o + 3] = 255;
  }
  ctx.putImageData(img, 0, 0);
}

export function RasterView({ raster, className }: { raster: Raster; className?: string }) {
  const ref = useRef<HTMLCanvasElement>(null);
  useEffect(() => {
    if (ref.current) paintRaster(ref.current, raster);
  }, [raster]);
  const cls = ["raster", (raster.channels ?? 1) === 3 ? "smooth" : "", className ?? ""]
    .join(" ")
    .trim();
  return <canvas ref={ref} className={cls} />;
}

/** Read a File into an RGB raster, box-scaling very large images down. */
export async function rasterFromFile(file: File, maxWidth = 640): Promise<Raster> {
  const bitmap = await createImageBitmap(file);
  const scale = Math.min(1, maxWidth / bitmap.width);
  const w = Math.max(1, Math.round(bitmap.width * scale));
  const h = Math.max(1, Math.round(bitmap.height * scale));
  const canvas = document.createElement("canvas");
  canvas.width = w;
  canvas.height = h;
  const ctx = canvas.getContext("2d");
  if (!ctx) throw new Error("Canvas 2D is unavailable.");
  ctx.drawImage(bitmap, 0, 0, w, h);
  const img = ctx.getImageData(0, 0, w, h);
  const data = new Uint8Array(w * h * 3);
  for (let i = 0; i < w * h; i++) {
    data[i * 3] = img.data[i * 4];
    data[i * 3 + 1] = img.data[i * 4 + 1];
    data[i * 3 + 2] = img.data[i * 4 + 2];
  }
  return { width: w, height: h, data, channels: 3 };
}
