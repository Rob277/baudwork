import { useWorkbench } from "../state/workbench";

export default function MainContent() {
  const { page } = useWorkbench();

  return (
    <main className="content" role="main">
      {page === "home" && <div className="home">Home page</div>}
      {page === "modes" && <div className="modes">Modes page</div>}
      {page === "operate" && <div className="operate">Operate page</div>}
      {page === "log" && <div className="log">Log page</div>}
      {page === "dx" && <div className="dx">DX page</div>}
      {page === "rig" && <div className="rig">Rig page</div>}
      {page === "tools" && <div className="tools">Tools page</div>}
      {page === "setup" && <div className="setup">Setup page</div>}
    </main>
  );
}