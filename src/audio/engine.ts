/**
 * Web Audio plumbing: play a modem's audio to the rig, listen to the rig's
 * audio input, and expose a spectrum for the waterfall and analyser.
 *
 * The modem layer always works at 12 kHz mono; the browser resamples to and
 * from whatever the sound card is running at.
 */

const MODEM_RATE = 12000;
const RING_SECONDS = 290;

export interface EngineConfig {
  inputDeviceId?: string;
  outputDeviceId?: string;
  /** Requested hardware rate: 48000, 44100 or 22050. */
  sampleRate?: number;
  /** ScriptProcessor block, 256–2048. */
  bufferSize?: number;
  /** Transmit gain, 0–1. */
  drive?: number;
  /** Output gain, 0–1. */
  outputLevel?: number;
  inputLevel?: number;
}

export interface AudioDevice {
  deviceId: string;
  label: string;
  kind: "input" | "output";
}

export const DEFAULT_CONFIG: Required<EngineConfig> = {
  inputDeviceId: "",
  outputDeviceId: "",
  sampleRate: 48000,
  bufferSize: 512,
  drive: 0.5,
  outputLevel: 0.7,
  inputLevel: 0.8,
};

export class RadioEngine {
  private ctx: AudioContext | null = null;
  private cfg: Required<EngineConfig> = { ...DEFAULT_CONFIG };
  private stream: MediaStream | null = null;
  private analyser: AnalyserNode | null = null;
  private processor: ScriptProcessorNode | null = null;
  private tail: GainNode | null = null;
  private playing: AudioBufferSourceNode | null = null;
  private playGain: GainNode | null = null;
  private outAnalyser: AnalyserNode | null = null;
  private tone: OscillatorNode | null = null;
  private ring = new Float32Array(MODEM_RATE * RING_SECONDS);
  private at = 0;
  private lastRms = 0;
  private lastPeak = 0;

  get listening(): boolean {
    return this.analyser !== null;
  }

  get config(): Required<EngineConfig> {
    return this.cfg;
  }

  /** Apply settings. Input changes take effect on the next monitor start. */
  configure(patch: Partial<EngineConfig>): void {
    const before = this.cfg;
    this.cfg = { ...this.cfg, ...patch };
    if (this.playGain) this.playGain.gain.value = this.cfg.drive * this.cfg.outputLevel;

    const needsNewContext =
      this.ctx !== null &&
      (patch.outputDeviceId !== undefined && patch.outputDeviceId !== before.outputDeviceId ||
        patch.sampleRate !== undefined && patch.sampleRate !== before.sampleRate);

    if (needsNewContext) {
      const wasListening = this.listening;
      this.stopMonitor();
      this.ctx?.close().catch(() => undefined);
      this.ctx = null;
      this.playing = null;
      // Monitoring has to be restarted by the UI; it holds the permission grant.
      if (wasListening) this.analyser = null;
    }
  }

  async devices(): Promise<AudioDevice[]> {
    if (!navigator.mediaDevices?.enumerateDevices) return [];
    try {
      const all = await navigator.mediaDevices.enumerateDevices();
      return all
        .filter((d) => d.kind === "audioinput" || d.kind === "audiooutput")
        .map((d, i) => ({
          deviceId: d.deviceId,
          label:
            d.label ||
            `${d.kind === "audioinput" ? "Input" : "Output"} ${i + 1} (label hidden until mic permission)`,
          kind: d.kind === "audioinput" ? "input" : "output",
        }));
    } catch {
      return [];
    }
  }

  private async context(): Promise<AudioContext> {
    if (!this.ctx) {
      const opts: AudioContextOptions & { sinkId?: string } = {
        sampleRate: this.cfg.sampleRate,
        latencyHint: "interactive",
      };
      if (this.cfg.outputDeviceId) opts.sinkId = this.cfg.outputDeviceId;
      try {
        this.ctx = new AudioContext(opts);
      } catch {
        // Some drivers refuse 22050 Hz; fall back to the card's native rate.
        this.ctx = new AudioContext({ latencyHint: "interactive" });
      }
    }
    if (this.ctx.state !== "running") await this.ctx.resume();
    return this.ctx;
  }

  get hardwareRate(): number {
    return this.ctx?.sampleRate ?? this.cfg.sampleRate;
  }

  private push(v: number): void {
    this.ring[this.at] = v;
    this.at = (this.at + 1) % this.ring.length;
  }

  /** Play modem audio. Resolves with the duration in seconds. */
  async play(samples: Float32Array, onEnd?: () => void): Promise<number> {
    const ctx = await this.context();
    this.stopPlayback();
    if (samples.length === 0) return 0;

    const buffer = ctx.createBuffer(1, samples.length, MODEM_RATE);
    buffer.copyToChannel(new Float32Array(samples), 0);

    const source = ctx.createBufferSource();
    source.buffer = buffer;

    const gain = ctx.createGain();
    gain.gain.value = this.cfg.drive * this.cfg.outputLevel;

    const meter = ctx.createAnalyser();
    meter.fftSize = 1024;

    source.connect(gain);
    gain.connect(meter);
    meter.connect(ctx.destination);

    source.onended = () => {
      if (this.playing === source) {
        this.playing = null;
        this.outAnalyser = null;
      }
      onEnd?.();
    };

    source.start();
    this.playing = source;
    this.playGain = gain;
    this.outAnalyser = meter;
    return samples.length / MODEM_RATE;
  }

  /** A steady tone for the signal generator and keyer sidetone. */
  playTone(freq: number, seconds: number, level = 0.4): void {
    this.stopPlayback();
    void this.context().then((ctx) => {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      const meter = ctx.createAnalyser();
      meter.fftSize = 1024;
      osc.type = "sine";
      osc.frequency.value = freq;
      const now = ctx.currentTime;
      const end = now + Math.max(0.05, seconds);
      gain.gain.setValueAtTime(0, now);
      gain.gain.linearRampToValueAtTime(level * this.cfg.outputLevel, now + 0.02);
      gain.gain.setValueAtTime(level * this.cfg.outputLevel, end - 0.03);
      gain.gain.linearRampToValueAtTime(0, end);
      osc.connect(gain);
      gain.connect(meter);
      meter.connect(ctx.destination);
      osc.start(now);
      osc.stop(end);
      osc.onended = () => {
        this.tone = null;
        this.outAnalyser = null;
      };
      this.tone = osc;
      this.playGain = gain;
      this.outAnalyser = meter;
    });
  }

  stopPlayback(): void {
    if (this.tone) {
      try {
        this.tone.stop();
      } catch {
        /* already stopped */
      }
      this.tone = null;
    }
    if (this.playing) {
      try {
        this.playing.stop();
      } catch {
        /* already stopped */
      }
      this.playing = null;
    }
    this.outAnalyser = null;
  }

  get transmitting(): boolean {
    return this.playing !== null || this.tone !== null;
  }

  async startMonitor(): Promise<void> {
    const ctx = await this.context();
    if (this.stream) return;

    const constraints: MediaStreamConstraints = {
      audio: {
        echoCancellation: false,
        noiseSuppression: false,
        autoGainControl: false,
        ...(this.cfg.inputDeviceId ? { deviceId: { exact: this.cfg.inputDeviceId } } : {}),
      },
    };

    const stream = await navigator.mediaDevices.getUserMedia(constraints);
    this.stream = stream;

    const source = ctx.createMediaStreamSource(stream);
    const analyser = ctx.createAnalyser();
    analyser.fftSize = 4096;
    analyser.smoothingTimeConstant = 0.35;
    source.connect(analyser);

    const processor = ctx.createScriptProcessor(this.cfg.bufferSize, 1, 1);
    const ratio = ctx.sampleRate / MODEM_RATE;
    processor.onaudioprocess = (ev) => {
      const input = ev.inputBuffer.getChannelData(0);
      const scaled = this.cfg.inputLevel;
      const n = Math.floor(input.length / ratio);
      let sum = 0;
      let high = 0;
      for (let i = 0; i < n; i++) {
        const from = Math.floor(i * ratio);
        const to = Math.min(input.length, Math.floor((i + 1) * ratio));
        let acc = 0;
        let count = 0;
        for (let j = from; j < to; j++) {
          acc += input[j];
          count++;
        }
        const v = (count ? acc / count : 0) * scaled;
        this.push(v);
        sum += v * v;
        const a = Math.abs(v);
        if (a > high) high = a;
      }
      this.lastRms = Math.sqrt(sum / Math.max(1, n));
      this.lastPeak = high;
    };

    // The processor must be in a live graph, but must not be audible.
    const tail = ctx.createGain();
    tail.gain.value = 0;
    source.connect(processor);
    processor.connect(tail);
    tail.connect(ctx.destination);

    this.analyser = analyser;
    this.processor = processor;
    this.tail = tail;
  }

  stopMonitor(): void {
    this.stream?.getTracks().forEach((t) => t.stop());
    this.stream = null;
    this.analyser = null;
    this.processor?.disconnect();
    this.processor = null;
    this.tail?.disconnect();
    this.tail = null;
    this.lastRms = 0;
    this.lastPeak = 0;
  }

  /** The most recent `seconds` of monitor audio, oldest first. */
  recent(seconds = 8): Float32Array {
    const n = Math.min(this.ring.length, Math.round(seconds * MODEM_RATE));
    const out = new Float32Array(n);
    for (let i = 0; i < n; i++) {
      const idx = (this.at - n + i + this.ring.length * 2) % this.ring.length;
      out[i] = this.ring[idx];
    }
    return out;
  }

  /** Input RMS, scaled for a meter. */
  level(): number {
    return Math.min(1, this.lastRms * 7);
  }

  /** Input peak, 0–1. */
  peak(): number {
    return Math.min(1, this.lastPeak);
  }

  /** Output RMS while transmitting. */
  outputLevel(): number {
    if (!this.outAnalyser) return 0;
    const data = new Float32Array(this.outAnalyser.fftSize);
    this.outAnalyser.getFloatTimeDomainData(data);
    let sum = 0;
    for (let i = 0; i < data.length; i++) sum += data[i] * data[i];
    return Math.min(1, Math.sqrt(sum / data.length) * 3);
  }

  /** Fill `target` with the current spectrum. Returns the sample rate, or 0. */
  spectrum(target: Uint8Array): number {
    if (!this.analyser || !this.ctx) return 0;
    this.analyser.getByteFrequencyData(target as Uint8Array<ArrayBuffer>);
    return this.ctx.sampleRate;
  }

  /** Float dB spectrum for the FFT analyser and SNR estimate. */
  floatSpectrum(target: Float32Array): number {
    if (!this.analyser || !this.ctx) return 0;
    this.analyser.getFloatFrequencyData(target as Float32Array<ArrayBuffer>);
    return this.ctx.sampleRate;
  }

  get binCount(): number {
    return this.analyser?.frequencyBinCount ?? 0;
  }

  /**
   * Rough SNR: strongest bin over the median of the rest, in dB. Good enough
   * for a status bar; not a calibrated measurement.
   */
  snrDb(): number {
    if (!this.analyser) return 0;
    const bins = new Float32Array(this.analyser.frequencyBinCount);
    this.analyser.getFloatFrequencyData(bins as Float32Array<ArrayBuffer>);
    const nyquist = (this.ctx?.sampleRate ?? 48000) / 2;
    const perBin = nyquist / bins.length;
    // Only the 300–3000 Hz passband an HF rig's data output actually contains.
    const from = Math.max(0, Math.floor(300 / perBin));
    const to = Math.min(bins.length, Math.floor(3000 / perBin));

    let high = -Infinity;
    const values: number[] = [];
    for (let i = from; i < to; i++) {
      if (!Number.isFinite(bins[i])) continue;
      values.push(bins[i]);
      if (bins[i] > high) high = bins[i];
    }
    if (values.length < 8) return 0;
    values.sort((a, b) => a - b);
    const median = values[Math.floor(values.length / 2)];
    return Math.max(0, Math.round(high - median));
  }

  dispose(): void {
    this.stopPlayback();
    this.stopMonitor();
    this.ctx?.close().catch(() => undefined);
    this.ctx = null;
  }
}
