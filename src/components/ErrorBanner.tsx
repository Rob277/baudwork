import { useWorkbench } from "../state/workbench";

interface Props {
  message: string;
  onDismiss?: () => void;
}

export default function ErrorBanner({ message, onDismiss }: Props) {
  return (
    <div className="infobar warn page-infobar" role="alert">
      <b>Heads up.</b>
      <span>{message}</span>
      {onDismiss && (
        <button className="link" onClick={onDismiss}>
          Dismiss
        </button>
      )}
    </div>
  );
}