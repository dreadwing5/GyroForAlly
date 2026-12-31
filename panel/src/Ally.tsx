import { Focusable } from "@decky/ui";
import { ReactNode, useEffect, useRef, useState } from "react";

type Shape = "round" | "key" | "arm" | "wide" | "paddle";
type Button = { name: string; label: string; x: number; y: number; w: number; h: number; shape: Shape };

/**
 * The buttons of the ROG Ally (RC71L), measured on ASUS's own front view, which is 1000 wide and 420 high.
 * The triggers are drawn above the bumpers, and the two buttons on the back beside the hand that presses them.
 */
const BUTTONS: Button[] = [
  { name: "lefttrigger", label: "LT", x: 114, y: -58, w: 132, h: 44, shape: "wide" },
  { name: "righttrigger", label: "RT", x: 886, y: -58, w: 132, h: 44, shape: "wide" },
  { name: "leftshoulder", label: "LB", x: 114, y: -6, w: 132, h: 36, shape: "wide" },
  { name: "rightshoulder", label: "RB", x: 886, y: -6, w: 132, h: 36, shape: "wide" },
  { name: "leftstick", label: "L3", x: 77, y: 93, w: 80, h: 80, shape: "round" },
  { name: "rightstick", label: "R3", x: 869, y: 189, w: 80, h: 80, shape: "round" },
  { name: "view", label: "View", x: 183, y: 77, w: 24, h: 36, shape: "key" },
  { name: "menu", label: "Menu", x: 817, y: 77, w: 24, h: 36, shape: "key" },
  { name: "y", label: "Y", x: 918, y: 47, w: 42, h: 42, shape: "round" },
  { name: "x", label: "X", x: 879, y: 85, w: 42, h: 42, shape: "round" },
  { name: "b", label: "B", x: 957, y: 85, w: 42, h: 42, shape: "round" },
  { name: "a", label: "A", x: 918, y: 123, w: 42, h: 42, shape: "round" },
  { name: "dpup", label: "D-Pad Up", x: 138, y: 149, w: 28, h: 30, shape: "arm" },
  { name: "dpdown", label: "D-Pad Down", x: 138, y: 203, w: 28, h: 30, shape: "arm" },
  { name: "dpleft", label: "D-Pad Left", x: 111, y: 176, w: 30, h: 28, shape: "arm" },
  { name: "dpright", label: "D-Pad Right", x: 165, y: 176, w: 30, h: 28, shape: "arm" },
  { name: "l4", label: "M2", x: -58, y: 187, w: 72, h: 100, shape: "paddle" },
  { name: "r4", label: "M1", x: 1058, y: 187, w: 72, h: 100, shape: "paddle" },
];

const BOX = { x: -104, y: -90, w: 1208, h: 520 };
const SCREEN = { x: 212, y: 40, w: 576, h: 340 };

export const namesOf = (buttons: string[]) => buttons.map((name) => BUTTONS.find((b) => b.name === name)?.label ?? name).join(", ");

const place = ({ x, y, w, h }: { x: number; y: number; w: number; h: number }) => ({
  left: `${(100 * (x - BOX.x)) / BOX.w}%`,
  top: `${(100 * (y - BOX.y)) / BOX.h}%`,
  width: `${(100 * w) / BOX.w}%`,
  height: `${(100 * h) / BOX.h}%`,
});

const STYLE = `
.ally { position: relative; width: 100%; aspect-ratio: ${BOX.w} / ${BOX.h}; }
.ally > svg { position: absolute; inset: 0; width: 100%; height: 100%; }
.ally .part { fill: #24262c; stroke: #0b0c0f; stroke-width: 2; }
.ally .key { fill: #eceef4; stroke: #9aa0b4; }
.ally .chosen .part { fill: #1a9fff; stroke: #1a9fff; }
.ally .focused .part { stroke: #fff; stroke-width: 5; filter: drop-shadow(0 0 3px #1a9fff) drop-shadow(0 0 8px #1a9fff); }
.ally text { fill: #e8eaf0; font-weight: 700; text-anchor: middle; dominant-baseline: central; }
.ally .sign { stroke: #5c6274; stroke-width: 2; fill: none; }
.ally .chosen .sign { stroke: #fff; }
.ally-button { position: absolute; transform: translate(-50%, -50%); }
.ally-screen {
  position: absolute; box-sizing: border-box; padding: 0 6%;
  display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 12px; text-align: center;
}
`;

/** The right half is the left one in a mirror. */
const Both = ({ children }: { children: ReactNode }) => (
  <>
    {children}
    <g transform="matrix(-1 0 0 1 1000 0)">{children}</g>
  </>
);

const TRIGGER = "M44 -26 C52 -58 82 -82 118 -83 H164 Q178 -83 178 -69 V-38 L108 -36 C82 -35 62 -32 44 -26 Z";
const BUMPER = "M30 40 C36 -2 66 -24 108 -26 L178 -28 V14 H106 C72 15 50 23 30 40 Z";
const PADDLE = "M-90 146 Q-94 137 -84 137 H-44 Q-36 137 -32 144 L-22 170 V204 L-42 234 Q-46 239 -52 236 L-64 230 Z";

const Drawn = ({ button: { name, label, x, y, w, h, shape } }: { button: Button }) => {
  const mirror = x > 500 ? "matrix(-1 0 0 1 1000 0)" : undefined;
  switch (name) {
    case "lefttrigger":
    case "righttrigger":
      return (
        <>
          <path className="part" d={TRIGGER} transform={mirror} />
          <text x={x} y={y} fontSize="24">{label}</text>
        </>
      );
    case "leftshoulder":
    case "rightshoulder":
      return (
        <>
          <path className="part" d={BUMPER} transform={mirror} />
          <text x={x} y={y - 1} fontSize="24">{label}</text>
        </>
      );
    case "l4":
    case "r4":
      return (
        <>
          <path className="part" d={PADDLE} transform={mirror} />
          <text x={x} y={y} fontSize="24">{label}</text>
        </>
      );
    case "leftstick":
    case "rightstick":
      return (
        <>
          <circle cx={x} cy={y} r="38" fill="#17181c" stroke="url(#ally-ring)" strokeWidth="6" />
          <circle className="part" cx={x} cy={y} r="28" />
          <text x={x} y={y} fontSize="22">{label}</text>
        </>
      );
    case "view":
    case "menu":
      return (
        <>
          <path className="part key" d="M173 59 L194 66 V88 L190 95 H173 Z" transform={mirror} />
          {name === "view" ? (
            <path className="sign" d="M177 72 h8 v6 h-8 z M181 78 v4 h8 v-6 h-4" />
          ) : (
            <path className="sign" d="M811 73 h12 M811 78 h12 M811 83 h12" />
          )}
        </>
      );
    default:
      return shape === "arm" ? (
        <rect className="part" x={x - w / 2} y={y - h / 2} width={w} height={h} rx="4" />
      ) : (
        <>
          <circle className="part" cx={x} cy={y} r="20" />
          <text x={x} y={y + 1} fontSize="24">{label}</text>
        </>
      );
  }
};

/** The Ally with its buttons, to be pressed with the controller or a finger. What belongs to it goes on its screen. */
export const Ally = ({ chosen, onPress, children }: { chosen: string[]; onPress: (button: string) => void; children: ReactNode }) => {
  const [focused, setFocused] = useState<string>();
  const stateOf = (name: string) => `${chosen.includes(name) ? "chosen" : ""} ${focused === name ? "focused" : ""}`;
  const first = useRef<HTMLDivElement>(null);
  const start = useRef(BUTTONS.find((b) => chosen.includes(b.name)) ?? BUTTONS[0]);
  useEffect(() => {
    const soon = setTimeout(() => first.current?.focus(), 100); // the dialog takes the focus first
    return () => clearTimeout(soon);
  }, []);
  return (
    <Focusable className="ally" flow-children="geometric">
      <style>{STYLE}</style>
      <svg viewBox={`${BOX.x} ${BOX.y} ${BOX.w} ${BOX.h}`}>
        <defs>
          <linearGradient id="ally-body" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stopColor="#fbfbfe" />
            <stop offset="1" stopColor="#d3d6e4" />
          </linearGradient>
          <linearGradient id="ally-ring" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stopColor="#ff3fb4" />
            <stop offset="1" stopColor="#8a2bff" />
          </linearGradient>
        </defs>
        {BUTTONS.filter((b) => b.shape === "wide" || b.shape === "paddle").map((b) => (
          <g key={b.name} className={stateOf(b.name)}>
            <Drawn button={b} />
          </g>
        ))}
        <path
          fill="url(#ally-body)"
          d="M100 14 H900 C935 16 955 26 966 48 L994 200 C1000 240 1001 285 996 312 L972 396 C968 412 958 419 940 419 C910 419 890 408 850 408 H150 C110 408 90 419 60 419 C42 419 32 412 28 396 L4 312 C-1 285 0 240 6 200 L34 48 C45 26 65 16 100 14 Z"
        />
        <Both>
          <path fill="#aeb3cc" opacity="0.4" d="M18 135 L132 408 C105 409 88 419 60 419 C42 419 32 412 28 396 L4 312 C-1 285 0 240 6 200 Z" />
          <path stroke="#4a4e5e" strokeWidth="4" strokeLinecap="round" strokeDasharray="0.1 9" d="M140 272 V352 M148 278 V358 M158 288 V368 M166 294 V374 M174 300 V380" />
          <path fill="#eceef4" stroke="#9aa0b4" strokeWidth="2" d="M173 98 H190 L194 105 V126 L173 133 Z" />
        </Both>
        <rect x="200" y="23" width="600" height="385" rx="5" fill="#0a0b0e" />
        <circle cx="138" cy="176" r="43" fill="#17181c" />
        <rect x="126" y="164" width="24" height="24" fill="#24262c" />
        {BUTTONS.filter((b) => b.shape !== "wide" && b.shape !== "paddle").map((b) => (
          <g key={b.name} className={stateOf(b.name)}>
            <Drawn button={b} />
          </g>
        ))}
      </svg>
      <div className="ally-screen" style={place(SCREEN)}>
        {children}
      </div>
      {BUTTONS.map((b) => (
        <Focusable
          key={b.name}
          ref={b === start.current ? first : undefined}
          className="ally-button"
          noFocusRing
          style={place(b)}
          onFocus={() => setFocused(b.name)}
          onBlur={() => setFocused((name) => (name === b.name ? undefined : name))}
          aria-label={b.label}
          onActivate={() => onPress(b.name)}
        >
          {null}
        </Focusable>
      ))}
    </Focusable>
  );
};
