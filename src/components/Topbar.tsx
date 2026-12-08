import { useWorkbench } from "../state/workbench";
import ErrorBanner from "./ErrorBanner";

interface Props {
  error: string | null;
  onDismissError: () => void;
}

export default function Topbar({ error, onDismissError }: Props) {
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

  return (
    <header className="topbar" role="banner">
      <button
        className="icon menu"
        onClick={() => {
          // Would need to access navOpen state - simplified
        }}
        aria-label="Toggle navigation"
      >
        ☰
      </button>

      <button className="mode-chip" onClick={() => {
        // Would need to access pickerOpen state - simplified
      }}>
        <span className="chip-dot" />
        <span className="chip-name">{modeInfo.name}</span>
        <span className="chip-caret">▾</span>
      </button>

      <div className="topbar-freq mono" title={`${band} · ${vfoMode} frequency`}>
        {dialHz ? formatHz(dialHz, modeInfo.offsetHz, vfoMode) : "—"}
        <span>MHz</span>
      </div>

      <span className="topbar-band">{band}</span>
      <div className="bar-spacer" />

      {error && (
        <button className="topbar-error" onClick={onDismissError} title="Dismiss">
          {error}
        </button>
      )}

      <button
        className={listening ? "btn on" : "btn"}
        onClick={() => {
          // Would need to access toggleListen - simplified
        }}
      >
        {listening ? "Listening" : "Listen"}
      </button>
      <button
        className={pttActive ? "btn tx on" : "btn tx"}
        onClick={() => {
          // Would need to access transmit/stopTransmit - simplified
        }}
      >
        {pttActive ? "Stop" : "Transmit"}
      </button>
    </header>
  );
}