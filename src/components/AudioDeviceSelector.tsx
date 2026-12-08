import { useEffect, useState } from "react";
import { useWorkbench } from "../state/workbench";

interface AudioDevice {
  deviceId: string;
  label: string;
  type: "input" | "output";
}

interface Props {
  inputDeviceId?: string;
  outputDeviceId?: string;
  sampleRate: number;
  onInputChange?: (deviceId: string) => void;
  onOutputChange?: (deviceId: string) => void;
}

export default function AudioDeviceSelector({
  inputDeviceId,
  outputDeviceId,
  sampleRate,
  onInputChange,
  onOutputChange,
}: Props) {
  const [devices, setDevices] = useState<AudioDevice[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const enumerate = async () => {
      try {
        const inputs = await navigator.mediaDevices.enumerateDevices();
        const outputs = await navigator.mediaDevices.getOutputDevices();
        
        const allDevices: AudioDevice[] = [
          ...inputs
            .filter((d) => d.kind === "audioinput")
            .map((d) => ({
              deviceId: d.deviceId,
              label: d.label || `Input ${d.deviceId.slice(0, 8)}...`,
              type: "input",
            })),
          ...outputs
            .filter((d) => d.kind === "audiooutput")
            .map((d) => ({
              deviceId: d.deviceId,
              label: d.label || `Output ${d.deviceId.slice(0, 8)}...`,
              type: "output",
            })),
        ];
        
        setDevices(allDevices);
        setError(null);
      } catch (err) {
        setError("Could not enumerate audio devices: " + (err instanceof Error ? err.message : String(err)));
      }
    };
    
    enumerate();
  }, [sampleRate]);

  return (
    <div className="audio-device-selector">
      {error && (
        <div className="error" role="alert">
          {error}
        </div>
      )}
      
      <div className="device-group">
        <label>Input device:</label>
        <select
          value={inputDeviceId || ""}
          onChange={(e) => onInputChange?.(e.target.value)}
        >
          <option value="">Auto</option>
          {devices
            .filter((d) => d.type === "input")
            .map((d) => (
              <option key={d.deviceId} value={d.deviceId}>
                {d.label}
              </option>
            ))}
        </select>
      </div>
      
      <div className="device-group">
        <label>Output device:</label>
        <select
          value={outputDeviceId || ""}
          onChange={(e) => onOutputChange?.(e.target.value)}
        >
          <option value="">Auto</option>
          {devices
            .filter((d) => d.type === "output")
            .map((d) => (
              <option key={d.deviceId} value={d.deviceId}>
                {d.label}
              </option>
            ))}
        </select>
      </div>
    </div>
  );
}