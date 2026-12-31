import { DialogButton, Dropdown, Focusable, Navigation } from "@decky/ui";
import { createContext, ReactNode, useContext, useEffect, useRef, useState } from "react";
import ally from "./ally.svg";
import controller from "./controller.svg";
import { BACK, Button, buttonNamed, DPAD, FACE, isAlly, LEFT, LEFT_STICK, MIDDLE, RIGHT, RIGHT_STICK } from "./buttons";

type Behavior = { data: string; label: string };
type Choice = { chosen: string[]; behavior?: string };
type Props = {
  title: string;
  /** What it says when nothing is chosen. */
  none: string;
  behaviors?: Behavior[];
  start: Choice;
  onChange: (choice: Choice) => void;
};

/** A page and not a dialog: while a game runs, Steam puts a dialog behind it, but a page in front. */
export const CHOOSER_ROUTE = "/gyro-for-ally/buttons";

let opened: Props | undefined;
/** Set while the page is on the screen. */
let show: ((props: Props) => void) | undefined;

export const openChooser = (props: Props) => {
  opened = props;
  // Going there a second time would put the page twice into the history, and B would have to be pressed twice.
  if (show) show(props);
  else Navigation.Navigate(CHOOSER_ROUTE);
  Navigation.CloseSideMenus();
};

const STYLE = `
.gfa-page { height: 100%; box-sizing: border-box; padding: 44px 0; display: flex; align-items: center; justify-content: center; background: #05070a; }
.gfa-dialog {
  width: min(760px, 94vw); height: 100%; box-sizing: border-box; padding: 16px 28px;
  background: #0e141b; border: 1px solid #23262e; display: flex; flex-direction: column;
}
.gfa-title { font-size: 20px; font-weight: 700; }
.gfa-columns { flex: 1; display: flex; justify-content: space-between; align-items: center; }
.gfa-column { width: 124px; display: flex; flex-direction: column; align-items: center; gap: 4px; }
.gfa-center { flex: 1; display: flex; flex-direction: column; align-items: center; gap: 8px; }
.gfa-row { display: flex; gap: 8px; justify-content: center; }
.gfa-round { position: relative; width: 112px; height: 112px; margin: 4px 0; border: 1px solid #23262e; border-radius: 50%; }
.gfa-round > * { position: absolute; transform: translate(-50%, -50%); }
.gfa-name { height: 26px; display: flex; align-items: center; gap: 6px; }
.gfa-drawing { width: 340px; }
.gfa-drawing svg { display: block; width: 100%; height: auto; max-height: 172px; }
.gfa-button { width: 34px; height: 34px; display: flex; align-items: center; justify-content: center; border-radius: 4px; border: 2px solid transparent; box-sizing: border-box; opacity: 0.65; }
.gfa-button.chosen { background: #1a9fff; opacity: 1; }
.gfa-button.focused { border-color: #fff; opacity: 1; }
.gfa-sign { width: 25px; height: 25px; display: flex; align-items: center; justify-content: center; }
.gfa-sign.own { background: #fff; color: #0e141b; border-radius: 3px; font-size: 12px; font-weight: 700; }
`;

/** Steam has these signs itself. The back buttons have none there. */
const Sign = ({ button }: { button: Button }) => {
  const [isMissing, setMissing] = useState(false);
  return button.sign && !isMissing ? (
    <img className="gfa-sign" src={`/steaminputglyphs/${button.sign}.svg`} onError={() => setMissing(true)} />
  ) : (
    <div className="gfa-sign own">{button.short}</div>
  );
};

const Picking = createContext<{ chosen: string[]; first: string; press: (name: string) => void; look: (name: string) => void }>(null!);

const Pick = ({ button, style }: { button: Button; style?: object }) => {
  const { chosen, first, press, look } = useContext(Picking);
  const self = useRef<HTMLDivElement>(null);
  const isChosen = chosen.includes(button.name);
  const [isFocused, setFocused] = useState(false);
  useEffect(() => {
    if (button.name !== first) return;
    const soon = setTimeout(() => self.current?.focus(), 100); // the page takes the focus first
    return () => clearTimeout(soon);
  }, []);
  return (
    <Focusable
      ref={self}
      className={`gfa-button${isChosen ? " chosen" : ""}${isFocused ? " focused" : ""}`}
      noFocusRing
      style={style}
      role="checkbox"
      aria-checked={isChosen}
      aria-label={button.label}
      onFocus={() => {
        setFocused(true);
        look(button.name);
      }}
      onBlur={() => setFocused(false)}
      onActivate={() => press(button.name)}
    >
      <Sign button={button} />
    </Focusable>
  );
};

const AROUND = [
  { left: "50%", top: "22%" },
  { left: "22%", top: "50%" },
  { left: "78%", top: "50%" },
  { left: "50%", top: "78%" },
];

const Round = ({ buttons }: { buttons: Button[] }) => (
  <Focusable className="gfa-round" flow-children="geometric">
    {buttons.map((b, i) => (
      <Pick key={b.name} button={b} style={AROUND[i]} />
    ))}
  </Focusable>
);

const Column = ({ children }: { children: ReactNode }) => (
  <Focusable className="gfa-column" flow-children="geometric">
    {children}
  </Focusable>
);

const Row = ({ buttons }: { buttons: Button[] }) => (
  <Focusable className="gfa-row" flow-children="row">
    {buttons.map((b) => (
      <Pick key={b.name} button={b} />
    ))}
  </Focusable>
);

/** Lights up parts of the drawing. */
const lit = (names: string[], color: string) =>
  names.map((name) => `.gfa-drawing #${name}, .gfa-drawing #${name} * { stroke: ${color}; } .gfa-drawing #${name} { stroke-width: 7; }`).join("\n");

const Page = ({ title, none, behaviors, start, onChange }: Props) => {
  const [choice, setChoice] = useState(start);
  const { chosen, behavior } = choice;
  const first = useRef(chosen[0] ?? LEFT[0].name).current;
  const [looking, setLooking] = useState(first);
  const change = (next: Choice) => {
    setChoice(next);
    onChange(next);
  };
  const press = (name: string) => change({ ...choice, chosen: chosen.includes(name) ? chosen.filter((b) => b !== name) : [...chosen, name] });
  const at = buttonNamed(looking);
  return (
    <div className="gfa-page">
      <style>{STYLE + lit([looking], "#fff") + lit(chosen, "#1a9fff")}</style>
      <Focusable className="gfa-dialog" flow-children="column" onCancel={() => Navigation.NavigateBack()}>
        <div className="gfa-title">{title}</div>
        <Picking.Provider value={{ chosen, first, press, look: setLooking }}>
          <Focusable className="gfa-columns" flow-children="geometric">
            <Column>
              {LEFT.map((b) => (
                <Pick key={b.name} button={b} />
              ))}
              <Round buttons={DPAD} />
              <Pick button={LEFT_STICK} />
            </Column>
            <Focusable className="gfa-center" flow-children="column">
              <div className="gfa-name">
                <Sign key={at.name} button={at} /> : {at.label}
              </div>
              <Row buttons={MIDDLE} />
              <div className="gfa-drawing" dangerouslySetInnerHTML={{ __html: isAlly() ? ally : controller }} />
              <Row buttons={BACK} />
            </Focusable>
            <Column>
              {RIGHT.map((b) => (
                <Pick key={b.name} button={b} />
              ))}
              <Round buttons={FACE} />
              <Pick button={RIGHT_STICK} />
            </Column>
          </Focusable>
        </Picking.Provider>
        <Focusable className="gfa-row" flow-children="row">
          <DialogButton style={{ width: "240px" }} disabled={!chosen.length} onClick={() => change({ ...choice, chosen: [] })}>
            {chosen.length ? "Select None" : none}
          </DialogButton>
          {behaviors && (
            <div style={{ width: "260px" }}>
              <Dropdown
                disabled={!chosen.length}
                rgOptions={behaviors}
                selectedOption={behavior}
                onChange={(o) => change({ ...choice, behavior: o.data })}
              />
            </div>
          )}
        </Focusable>
      </Focusable>
    </div>
  );
};

export const Chooser = () => {
  const [{ props, turn }, setShown] = useState({ props: opened, turn: 0 });
  useEffect(() => {
    show = (next) => setShown((last) => ({ props: next, turn: last.turn + 1 }));
    return () => {
      show = undefined;
    };
  }, []);
  return props ? <Page key={turn} {...props} /> : null;
};
