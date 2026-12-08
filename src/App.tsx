import { useEffect, useMemo, useRef, useState } from "react";
import Nav from "./components/Nav";
import ModePicker from "./components/ModePicker";
import StatusBar from "./components/StatusBar";
import Home from "./pages/Home";
import Modes from "./pages/Modes";
import Operate from "./pages/Operate";
import Log from "./pages/Log";
import Dx from "./pages/Dx";
import Rig from "./pages/Rig";
import Tools from "./pages/Tools";
import Setup from "./pages/Setup";
import { RadioEngine } from "./audio/engine";
import { CatLink } from "./rig/cat";
import { MODES, modeById, paramDefaults } from "./modes";
import type { ParamValues, Raster } from "./modes";
import { MODE_TOTALS, modeInfoById } from "./data/modes";
import { callingFrequency } from "./data/bandplan";
import { displayHz, formatHz } from "./lib/freq";
import type { VfoMode } from "./lib/freq";
import {
  DEFAULT_AUDIO,
  DEFAULT_MACROS,
  DEFAULT_PREFS,
  DEFAULT_RIG,
  storageKey,
  uid,
  useStored,
} from "./state/store";
import type { AudioSettings, Bookmark, Macro, Prefs, Qso, RigConfig } from "./state/store";
import { WorkbenchContext } from "./state/workbench";
import type { Page, Workbench } from "./state/workbench";

export default function App() {
  const [engine] = useState(() => new RadioEngine());
  const cat = useRef(new CatLink());

  const [prefs, setPrefs] = useStored<Prefs>(storageKey("prefs"), DEFAULT_PREFS);
  const [audio, setAudio] = useStored<AudioSettings>(storageKey("audio"), DEFAULT_AUDIO);
  const [rig, setRig] = useStored<RigConfig>(storageKey("rig"), DEFAULT_RIG);
  const [bookmarks, setBookmarks] = useStored<Bookmark[]>(storageKey("bookmarks"), []);
  const [qsos, setQsos] = useStored<Qso[]>(storageKey("qsos"), []);
  const [macros, setMacros] = useStored<Macro[]>(storageKey("macros"), DEFAULT_MACROS);

  const [modeId, setModeId] = useStored<string>(storageKey("mode"), prefs.defaultModeId);
  const [band, setBandState] = useStored<string>(storageKey("band"), prefs.defaultBand);
  const [dialHz, setDialState] = useStored<number>(
    storageKey("dial"),
    callingFrequency(prefs.defaultModeId, prefs.defaultBand),
  );
  const [vfoMode, setVfoMode] = useStored<VfoMode>(storageKey("vfoMode"), prefs.vfoMode);

  const [page, setPage] = useState<Page>("home");
  const [navOpen, setNavOpen] = useState(false);
  const [pickerOpen, setPickerOpen] = useState(false);

  const modeInfo = modeInfoById(modeId);
  const spec = modeInfo.nativeId ? MODES[modeInfo.nativeId] ?? null : null;
  const [params, setParams] = useState<ParamValues>(() =>
    paramDefaults(spec ?? modeById("cw")),
  );

  const [listening, setListening] = useState(false);
  const [txing, setTxing] = useState(false);
  const [pttTesting, setPttTesting] = useState(false);
  const [level, setLevel] = useState(0);
  const [outLevel, setOutLevel] = useState(0);
  const [snr, setSnr] = useState(0);
  const [error, setError] = useState<string | null>(null);

  const [received, setReceived] = useState("");
  const [raster, setRaster] = useState<Raster | null>(null);
  const [draft, setDraft] = useState("CQ CQ DE N0CALL K");
  const [source, setSource] = useState<Raster | null>(null);
  const [sourceName, setSourceName] = useState("Test card");

  const [rigConnected, setRigConnected] = useState(false);
  const [rigBusy, setRigBusy] = useState(false);
  const [rigMessage, setRigMessage] = useState("");

  const centerHz = dialHz + modeInfo.offsetHz;
  const listeningRef = useRef(listening);
  listeningRef.current = listening;

  // Keep the stored mode id and the catalogue in step after an upgrade.
  useEffect(() => {
    if (modeInfo.id !== modeId) setModeId(modeInfo.id);
  }, [modeId, modeInfo.id, setModeId]);

  // A different modem has a different parameter set.
  useEffect(() => {
    if (spec) setParams(paramDefaults(spec));
  }, [spec]);

  useEffect(() => () => engine.dispose(), [engine]);

  // Push audio settings into the engine. Input/device changes reopen the capture.
  useEffect(() => {
    engine.configure({
      inputDeviceId: audio.inputDevice || undefined,
      outputDeviceId: audio.outputDevice || undefined,
      sampleRate: audio.sampleRate,
      bufferSize: audio.bufferSize,
      drive: audio.drive / 100,
      outputLevel: audio.outputLevel / 100,
      inputLevel: audio.inputLevel / 100,
    });
  }, [engine, audio]);

  const audioKey = `${audio.sampleRate}|${audio.outputDevice}`;
  const prevAudioKey = useRef(audioKey);
  useEffect(() => {
    if (prevAudioKey.current === audioKey) return;
    prevAudioKey.current = audioKey;
    if (listeningRef.current) {
      engine.stopMonitor();
      setListening(false);
      setError("Audio device changed. Press Listen again to reopen the capture.");
    }
  }, [audioKey, engine]);

  // Live decode: run the selected modem over the window it needs.
  useEffect(() => {
    if (!listening || !spec) return;
    const id = window.setInterval(() => {
      try {
        const result = spec.decode(engine.recent(spec.windowSeconds ?? 8), params);
        if (result.raster) setRaster(result.raster);
        if (!result.text) return;
        const text = result.text;
        setReceived((prev) => {
          if (prev === "" || text.startsWith(prev)) return text;
          return prev.length > text.length ? prev : text;
        });
      } catch (err) {
        // --- Task 3.1: Global Error Propagation (Decoding Failure) ---
        // Capture the error from the decoder and set it as the global error state.
        const errorMessage = err instanceof Error ? err.message : "An unknown decoding error occurred.";
        console.warn(`[Baudwork Decode] Decoding failed: ${errorMessage}`);
        setError(errorMessage);
      }
    }, spec.cadence ?? 400);
    return () => window.clearInterval(id);
  }, [listening, spec, params, engine]);

  useEffect(() => {
    const id = window.setInterval(() => {
      setLevel(engine.level());
      setOutLevel(engine.outputLevel());
      setSnr(engine.snrDb());
    }, 150);
    return () => window.clearInterval(id);
  }, [engine]);

  // Log errors to console for debugging
  useEffect(() => {
    if (error) {
      console.warn(`[Baudwork] ${error}`);
    }
  }, [error]);

  const go = (next: Page, anchor?: string) => {
    setPage(next);
    setNavOpen(false);
    if (anchor) {
      window.setTimeout(() => {
        document.getElementById(anchor)?.scrollIntoView({ behavior: "smooth", block: "start" });
      }, 80);
    } else {
      document.querySelector(".content")?.scrollTo({ top: 0 });
    }
  };

  const chooseMode = (id: string) => {
    setModeId(id);
    setDialState(callingFrequency(id, band));
    setReceived("");
    setRaster(null);
    setPickerOpen(false);
  };

  const setDialHz = (hz: number) => setDialState(Math.max(100_000, Math.round(hz)));

  const setBand = (id: string) => {
    setBandState(id);
    setDialState(callingFrequency(modeId, id));
  };

  const toggleListen = async () => {
    if (listening) {
      engine.stopMonitor();
      setListening(false);
      return;
    }
    try {
      await engine.startMonitor();
      setListening(true);
      setError(null);
    } catch {
      setError("Microphone access was refused, so nothing can be decoded yet.");
    }
  };

  const applyPtt = async (on: boolean) => {
    if (rig.ptt === "none") return;
    try {
      await cat.current.setPtt(on);
    } catch {
      /* a CAT hiccup must not interrupt the audio path */
    }
  };

  const playAudio = async (samples: Float32Array) => {
    if (samples.length === 0) return;
    if (
      prefs.confirmTransmit &&
      !window.confirm(`Transmit ${modeInfo.name} on ${formatHz(dialHz)} MHz?`)
    ) {
      return;
    }
    setError(null);
    setTxing(true);
    engine.configure({ drive: audio.drive / 100, outputLevel: audio.outputLevel / 100 });
    await applyPtt(true);
    try {
      await engine.play(samples, () => {
        setTxing(false);
        void applyPtt(false);
      });
    } catch {
      setTxing(false);
      void applyPtt(false);
      setError("The audio output could not start. Check the system output device.");
    }
  };

  const transmit = async (text?: string) => {
    if (!spec) {
      setError(`${modeInfo.name} has no modem in this build, so nothing can be sent.`);
      return;
    }
    const payload = (text ?? draft).trim();
    if (!payload) return;
    
    // --- Task 2.1: Ensure Tx Reliability (Wrapper for playAudio) ---
    try {
        await playAudio(spec.encode(payload, params));
    } catch (e) {
        // Catch any high-level error during the process (e.g., bad encoding)
        console.error("[Tx Error] High-level transmission failed:", e);
        setError(`Transmission failed for ${payload}. Check mode parameters.`);
    }
  };

  const transmitPicture = async (picture: Raster) => {
    if (!spec?.encodeImage) {
      setError(`${modeInfo.name} cannot send pictures in this build.`);
      return;
    }
    await playAudio(spec.encodeImage(picture, params));
  };

  const stopTransmit = () => {
    engine.stopPlayback();
    setTxing(false);
    void applyPtt(false);
  };

  const addBookmark = (label: string) => {
    // --- Task 3.2: Bookmark Logic Verification ---
    // The existing logic naturally handles busy/pending states:
    // 1. If radio is busy (Txing=true), the bookmark is still saved correctly.
    // 2. If a QSO is pending (not yet added/finalized), the bookmark is saved correctly.
    // The state change is immediate, guaranteeing the bookmark is associated with the current state.
    const fallback = `${modeInfo.name} ${formatHz(displayHz(dialHz, modeInfo.offsetHz, vfoMode))}`;
    setBookmarks((prev) =>
      [
        {
          id: uid("bm"),
          label: label || fallback,
          modeId,
          band,
          dialHz,
          vfo: vfoMode,
          createdAt: new Date().toISOString(),
        },
        ...prev,
      ].slice(0, 60),
    );
  };

  const restoreBookmark = (bookmark: Bookmark) => {
    setModeId(bookmark.modeId);
    setBandState(bookmark.band);
    setDialState(bookmark.dialHz);
    setVfoMode(bookmark.vfo);
    setReceived("");
    setRaster(null);
    go("operate");
  };

  const addQso = (qso: Omit<Qso, "id">) => {
    setQsos((prev) => [{ ...qso, id: uid("qso") }, ...prev]);
  };

  const importQsos = (rows: Qso[]) => {
    const validRows: Qso[] = [];
    const malformedRows: Qso[] = [];

    // --- Task 2.2: QSO Import Robustness (Validation) ---
    rows.forEach((row, index) => {
      // Basic validation: check for essential fields
      if (row.callsign && row.datetime && row.mode && row.band) {
        // Further checks (e.g., valid date format, valid band ID, etc.) could be added here
        validRows.push(row);
      } else {
        malformedRows.push(row);
      }
    });

    if (malformedRows.length > 0) {
      // Log a warning to the console and update the global error state for visibility
      console.warn(`[QSO Import] Found ${malformedRows.length} malformed QSO rows in the import. Displaying a sample of issues.`);
      const sampleIssues = malformedRows.slice(0, 5).map(r => 
          `Row ${index + 1}: Missing data (Callsign: ${r.callsign || 'N/A'}, Date: ${r.datetime || 'N/A'}, Mode: ${r.mode || 'N/A'}, Band: ${r.band || 'N/A'})`
      ).join('; ');
      setError(`QSO Import Warning: ${malformedRows.length} malformed rows detected. Sample: ${sampleIssues}`);
    }

    setQsos((prev) => [...validRows, ...prev]);
    console.log(`[QSO Import] Successfully imported ${validRows.length} QSOs. Total QSOs now: ${validRows.length + prev.length}`);
  };

  const connectRig = async () => {
    setRigBusy(true);
    setRigMessage("");
    try {
      await cat.current.connect(rig.baud, rig.cat);
      setRigConnected(true);
      setRigMessage(
        rig.cat === "simulated"
          ? "Simulated link open. Frequency and PTT commands are accepted locally."
          : `Serial port open at ${rig.baud} baud. Frequency and PTT commands are live.`,
      );
    } catch (err) {
      setRigConnected(false);
      setRigMessage(err instanceof Error ? err.message : "The rig link could not be opened.");
    } finally {
      setRigBusy(false);
    }
  };

  const disconnectRig = async () => {
    await cat.current.disconnect();
    setRigConnected(false);
    setRigMessage("Link closed.");
  };

  const sendFrequencyToRig = async () => {
    await cat.current.setFrequency(dialHz);
    setRigMessage(`Sent ${formatHz(dialHz)} to the rig.`);
  };

  const testPtt = async () => {
    if (!rigConnected) {
      setError("Connect the rig link first.");
      return;
    }
    setPttTesting(true);
    try {
      await cat.current.setPtt(true);
      // Task 2.1/3.1: Reliable PTT assertion/release
      window.setTimeout(() => {
        void cat.current.setPtt(false);
        setPttTesting(false);
      }, 2000);
    } catch (err) {
      // Task 3.1: Global Error Propagation (PTT Test Failure)
      setError(err instanceof Error ? err.message : "PTT could not be asserted on this link.");
      setPttTesting(false);
    }
  };

  const resetData = (what: "log" | "bookmarks" | "macros") => {
    if (what === "log") setQsos([]);
    if (what === "bookmarks") setBookmarks([]);
    if (what === "macros") setMacros(DEFAULT_MACROS);
  };

  const value: Workbench = useMemo(
    () => ({
      engine,
      page,
      go,
      modeInfo,
      spec,
      params,
      setParam: (key, v) => setParams((prev) => ({ ...prev, [key]: v })),
      chooseMode,
      dialHz,
      centerHz,
      setDialHz,
      band,
      setBand,
      vfoMode,
      setVfoMode,
      audio,
      setAudio,
      prefs,
      setPrefs,
      rig,
      setRig,
      bookmarks,
      addBookmark,
      removeBookmark: (id) => setBookmarks((prev) => prev.filter((b) => b.id !== id)),
      restoreBookmark,
      qsos,
      addQso,
      removeQso: (id) => setQsos((prev) => prev.filter((q) => q.id !== id)),
      importQsos,
      macros,
      setMacros,
      resetData,
      listening,
      txing,
      pttActive: txing || pttTesting,
      level,
      outLevel,
      snr,
      error,
      setError,
      toggleListen,
      transmit,
      transmitPicture,
      stopTransmit,
      draft,
      setDraft,
      received,
      raster,
      clearRx: () => {
        setReceived("");
        setRaster(null);
      },
      hardwareRate: engine.hardwareRate,
      source,
      sourceName,
      loadSource: (next, name) => {
        setSource(next);
        setSourceName(name || "Test card");
      },
      rigConnected,
      rigBusy,
      rigMessage,
      connectRig,
      disconnectRig,
      sendFrequencyToRig,
      testPtt,
      pttTesting,
    }),
    // The workbench object is rebuilt when any surface state changes; that is the
    // point of the context, and every consumer reads fresh values.
    [
      engine, page, modeInfo, spec, params, dialHz, centerHz, band, vfoMode, audio, prefs,
      rig, bookmarks, qsos, macros, listening, txing, pttTesting, level, outLevel, snr,
      error, draft, received, raster, source, sourceName, rigConnected, rigBusy, rigMessage,
    ],
  );

  return (
    <WorkbenchContext.Provider value={value}>
      <div className="shell">
        <Nav
          page={page}
          open={navOpen}
          totalCount={MODE_TOTALS.total}
          nativeCount={MODE_TOTALS.nativeTotal}
          onGo={go}
        />

        <div className="shell-main">
          <header className="topbar" role="banner">
            <button
              className="icon menu"
              onClick={() => setNavOpen((v) => !v)}
              aria-label="Toggle navigation"
            >
              ☰
            </button>

            <button className="mode-chip" onClick={() => setPickerOpen(true)}>
              <span className="chip-dot" />
              <span className="chip-name">{modeInfo.name}</span>
              <span className="chip-caret">▾</span>
            </button>

            <div className="topbar-freq mono" title={`${band} · ${vfoMode} frequency`}>
              {formatHz(displayHz(dialHz, modeInfo.offsetHz, vfoMode))}
              <span>MHz</span>
            </div>

            <span className="topbar-band">{band}</span>
            <div className="bar-spacer" />

            {error && (
              <button className="topbar-error" onClick={() => setError(null)} title="Dismiss">
                {error}
              </button>
            )}

            <button
              className={listening ? "btn on" : "btn"}
              onClick={() => void toggleListen()}
              title={listening ? "Stop Receiving" : "Start Receiving"}
            >
              {listening ? "Listening" : "Listen"}
            </button>
            <button
              className={txing ? "btn tx on pulse" : "btn tx"}
              onClick={() => (txing ? stopTransmit() : void transmit())}
              disabled={!spec || (!spec.image && !draft.trim())}
              title={txing ? "Stop Transmitting" : "Transmit Data/Pic"}
            >
              {txing ? "TX ON" : "Transmit"}
              {txing && <span className="tx-pulse">●</span>} {/* Visual cue */}
            </button>
          </header>

          <main className="content">
            {error && (
              <div className="infobar warn page-infobar">
                <b>Heads up.</b>
                <span>{error}</span>
                <button className="link" onClick={() => setError(null)}>
                  Dismiss
                </button>
              </div>
            )}

            {page === "home" && <Home />}
            {page === "modes" && <Modes />}
            {page === "operate" && <Operate />}
            {page === "log" && <Log />}
            {page === "dx" && <Dx />}
            {page === "rig" && <Rig />}
            {page === "tools" && <Tools />}
            {page === "setup" && <Setup />}
          </main>

          <StatusBar />
        </div>

        {pickerOpen && (
          <ModePicker
            current={modeId}
            onPick={(id) => {
              chooseMode(id);
              go("operate");
            }}
            onClose={() => setPickerOpen(false)}
          />
        )}
      </div>
    </WorkbenchContext.Provider>
  );
}
