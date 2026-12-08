import { useWorkbench } from "../state/workbench";
import AudioPanel from "../components/AudioPanel";
import AudioDeviceSelector from "../components/AudioDeviceSelector";
import { serialSupported } from "../rig/cat";
import { formatHz } from "../lib/freq";
import type { PttMethod } from "../state/store";

const PTT_METHODS: { id: PttMethod; label: string; blurb: string }[] = [
  { id: "cat", label: "CAT", blurb: "Send TX;/RX; or the rig's CAT command over serial." },
  { id: "rts", label: "RTS", blurb: "Key transmit with the serial RTS line." },
  { id: "dtr", label: "DTR", blurb: "Key transmit with the serial DTR line." },
  { id: "gpio", label: "GPIO", blurb: "Drive a GPIO pin on a USB interface board." },
  { id: "vox", label: "VOX", blurb: "Let the rig's voice-operated transmit follow audio." },
  { id: "none", label: "None", blurb: "No PTT control; key the rig by hand." },
];

export default function Rig() {
  const {
    rig,
    setRig,
    rigConnected,
    rigBusy,
    rigMessage,
    connectRig,
    disconnectRig,
    sendFrequencyToRig,
    testPtt,
    pttTesting,
    dialHz,
  } = useWorkbench();

  const serial = serialSupported();

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <p className="eyebrow">Rig</p>
          <h1>Control and PTT.</h1>
          <p className="lede">
            Serial CAT, PTT keying and audio routing. Settings persist on this machine.
          </p>
        </div>
        <div className="head-actions">
          <span className={rigConnected ? "tag good" : "tag"}>
            {rigConnected ? "link open" : "no link"}
          </span>
        </div>
      </header>

      <nav className="subtabs" aria-label="Rig sections">
        <a href="#control">Control</a>
        <a href="#ptt">PTT</a>
        <a href="#hamlib">CAT manager</a>
        <a href="#audio">Audio</a>
      </nav>

      <section className="card" id="control">
        <header className="card-head">
          <h3>Rig control</h3>
          <span className="hint mono">{formatHz(dialHz)}</span>
        </header>
        <div className="settings-grid">
          <label>
            <span>Rig name</span>
            <input
              value={rig.name}
              onChange={(e) => setRig((prev) => ({ ...prev, name: e.target.value }))}
              placeholder="IC-7300"
            />
          </label>
          <label>
            <span>CAT protocol</span>
            <select
              value={rig.cat}
              onChange={(e) =>
                setRig((prev) => ({
                  ...prev,
                  cat: e.target.value as typeof prev.cat,
                }))
              }
            >
              <option value="simulated">Simulated (no radio)</option>
              <option value="kenwood">Kenwood / Elecraft</option>
              <option value="yaesu">Yaesu</option>
              <option value="icom">Icom CI-V (bridge only)</option>
            </select>
          </label>
          <label>
            <span>Serial port</span>
            <input
              value={rig.port}
              onChange={(e) => setRig((prev) => ({ ...prev, port: e.target.value }))}
              placeholder="COM3"
            />
          </label>
          <label>
            <span>Baud rate</span>
            <select
              value={rig.baud}
              onChange={(e) => setRig((prev) => ({ ...prev, baud: Number(e.target.value) }))}
            >
              {[4800, 9600, 19200, 38400, 57600, 115200].map((b) => (
                <option key={b} value={b}>
                  {b}
                </option>
              ))}
            </select>
          </label>
          <label>
            <span>TCP host (rigctld)</span>
            <input
              value={rig.tcpHost}
              onChange={(e) => setRig((prev) => ({ ...prev, tcpHost: e.target.value }))}
            />
          </label>
          <label>
            <span>TCP port</span>
            <input
              type="number"
              value={rig.tcpPort}
              onChange={(e) => setRig((prev) => ({ ...prev, tcpPort: Number(e.target.value) }))}
            />
          </label>
          <label>
            <span>Poll interval (ms)</span>
            <input
              type="number"
              min={100}
              max={5000}
              step={100}
              value={rig.pollMs}
              onChange={(e) => setRig((prev) => ({ ...prev, pollMs: Number(e.target.value) }))}
            />
          </label>
        </div>
        <div className="form-actions">
          <button className="btn primary" onClick={() => void connectRig()} disabled={rigBusy}>
            {rigBusy ? "Opening…" : rigConnected ? "Reconnect" : "Connect"}
          </button>
          <button className="btn" onClick={() => void disconnectRig()} disabled={!rigConnected}>
            Disconnect
          </button>
          <button className="btn" onClick={() => void sendFrequencyToRig()} disabled={!rigConnected}>
            Send frequency
          </button>
          <button className="btn" onClick={() => void testPtt()} disabled={!rigConnected || pttTesting}>
            {pttTesting ? "PTT on…" : "Test PTT (2 s)"}
          </button>
        </div>
        {rigMessage && <p className="hint mono">{rigMessage}</p>}
      </section>

      <section className="card" id="ptt">
        <header className="card-head">
          <h3>PTT configuration</h3>
          <span className="hint">{rig.ptt.toUpperCase()}</span>
        </header>
        <div className="ptt-grid">
          {PTT_METHODS.map((method) => (
            <button
              key={method.id}
              className={rig.ptt === method.id ? "choice on" : "choice"}
              onClick={() => setRig((prev) => ({ ...prev, ptt: method.id }))}
            >
              <b>{method.label}</b>
              <span>{method.blurb}</span>
            </button>
          ))}
        </div>
        {rig.ptt === "gpio" && (
          <label className="field">
            <span>GPIO pin (BCM)</span>
            <input
              type="number"
              min={0}
              max={40}
              value={rig.gpioPin}
              onChange={(e) => setRig((prev) => ({ ...prev, gpioPin: Number(e.target.value) }))}
            />
          </label>
        )}
        <p className="hint">
          {rig.ptt === "vox"
            ? "VOX needs no control line: raise the rig's VOX gain until transmit follows the modem audio."
            : rig.ptt === "none"
              ? "With PTT set to None, key the transmitter yourself. The modem audio still plays."
              : "PTT is asserted before audio starts and released after the last symbol."}
        </p>
      </section>

      <section className="card" id="hamlib">
        <header className="card-head">
          <h3>CAT manager</h3>
          <span className={serial ? "tag good" : "tag warn"}>
            {serial ? "Web Serial available" : "Web Serial unavailable"}
          </span>
        </header>
        <div className="two-col plain">
          <div>
            <h4>What works here</h4>
            <p>
              The browser can open a serial port through Web Serial, which is what the CAT
              link above uses: <code>FA</code> frequency commands and <code>TX;</code>/
              <code>RX;</code> PTT for Kenwood, Elecraft and Yaesu radios.
            </p>
            <p>
              Port selection is a browser dialog, so connect from a button click. Nothing is
              written until you press Connect.
            </p>
          </div>
          <div>
            <h4>What needs the desktop build</h4>
            <p>
              Hamlib's full rig matrix, Icom CI-V framing, rigctld over TCP, RTS/DTR line
              keying and GPIO all need native code. This page stores the configuration so
              the same rig profile carries over; it does not pretend those transports are
              live in a browser.
            </p>
            <p className="mono">
              {rigConnected ? "link open — CAT commands ready" : "link closed"}
            </p>
          </div>
        </div>
      </section>

      <div id="audio">
        <AudioPanel />
        <AudioDeviceSelector
          inputDeviceId={audio.inputDevice || undefined}
          outputDeviceId={audio.outputDevice || undefined}
          sampleRate={audio.sampleRate}
          onInputChange={(deviceId) => setAudio((prev) => ({ ...prev, inputDevice: deviceId }))}
          onOutputChange={(deviceId) => setAudio((prev) => ({ ...prev, outputDevice: deviceId }))}
        />
      </div>
    </div>
  );
}
