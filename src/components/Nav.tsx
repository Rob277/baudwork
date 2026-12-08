import type { Page } from "../state/workbench";

interface NavItem {
  label: string;
  page: Page;
  anchor?: string;
  count?: string;
}

interface NavGroup {
  title: string;
  items: NavItem[];
}

interface Props {
  page: Page;
  open: boolean;
  totalCount: number;
  nativeCount: number;
  onGo: (page: Page, anchor?: string) => void;
}

const GROUPS: NavGroup[] = [
  {
    title: "Home",
    items: [
      { label: "Dashboard", page: "home" },
      { label: "Quick start", page: "home", anchor: "quickstart" },
      { label: "Station status", page: "home", anchor: "status" },
    ],
  },
  {
    title: "Modes",
    items: [
      { label: "All modes", page: "modes" },
      { label: "Operate", page: "operate" },
    ],
  },
  {
    title: "Log",
    items: [
      { label: "QSO log", page: "log" },
      { label: "ADIF export", page: "log", anchor: "adif" },
      { label: "Search & filter", page: "log", anchor: "filters" },
    ],
  },
  {
    title: "DX",
    items: [
      { label: "DX cluster", page: "dx" },
      { label: "Band map", page: "dx", anchor: "bandmap" },
      { label: "Propagation", page: "dx", anchor: "propagation" },
    ],
  },
  {
    title: "Rig",
    items: [
      { label: "Rig control", page: "rig" },
      { label: "Audio setup", page: "rig", anchor: "audio" },
      { label: "PTT config", page: "rig", anchor: "ptt" },
      { label: "CAT manager", page: "rig", anchor: "hamlib" },
    ],
  },
  {
    title: "Tools",
    items: [
      { label: "Macros", page: "tools", anchor: "macros" },
      { label: "Keyer", page: "tools", anchor: "keyer" },
      { label: "CW reader", page: "tools", anchor: "cw-reader" },
      { label: "Signal generator", page: "tools", anchor: "signal" },
      { label: "FFT analyser", page: "tools", anchor: "fft" },
    ],
  },
  {
    title: "Setup",
    items: [
      { label: "Preferences", page: "setup" },
      { label: "Licence", page: "setup", anchor: "licence" },
      { label: "Updates", page: "setup", anchor: "updates" },
    ],
  },
];

export default function Nav({ page, open, totalCount, nativeCount, onGo }: Props) {
  return (
    <nav className={open ? "nav open" : "nav"} aria-label="Main">
      <div className="nav-brand">
        <span className="brand-mark" />
        <div>
          <b>Baudwork</b>
          <span>HF digital workbench</span>
        </div>
      </div>

      <div className="nav-scroll">
        {GROUPS.map((group) => (
          <section key={group.title} className="nav-group">
            <h2>{group.title}</h2>
            <ul>
              {group.items.map((item) => {
                const active = page === item.page;
                const isFirst = group.items[0] === item;
                return (
                  <li key={`${item.page}-${item.label}`}>
                    <button
                      className={
                        active && !item.anchor ? "nav-item on" : active ? "nav-item" : "nav-item"
                      }
                      onClick={() => onGo(item.page, item.anchor)}
                    >
                      <span className="nav-dot" />
                      {item.label}
                      {item.count && <em>{item.count}</em>}
                      {isFirst && item.page === "modes" && <em>{totalCount}</em>}
                    </button>
                  </li>
                );
              })}
            </ul>
          </section>
        ))}
      </div>

      <div className="nav-foot">
        <span>{nativeCount} with modems</span>
        <span>{totalCount} modes listed</span>
      </div>
    </nav>
  );
}
