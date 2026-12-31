import { ButtonItem, DropdownItem, PanelSection, PanelSectionRow, Router, SliderField, ToggleField, staticClasses } from "@decky/ui";
import { callable, definePlugin, toaster } from "@decky/api";
import { useEffect, useRef, useState } from "react";

type Values = Record<string, string>;
type Answer<T> = { values?: T; error?: string };

/** The words after "gyro-for-ally settings". */
const run = callable<[words: string[]], Answer<unknown>>("settings");

const MODES = [
  { data: "WhileHeld", label: "While held" },
  { data: "OffWhileHeld", label: "Off while held" },
  { data: "Toggle", label: "On / off" },
  { data: "Always", label: "Always on" },
];

const BUTTONS = [
  { data: "lefttrigger", label: "LT" },
  { data: "righttrigger", label: "RT" },
  { data: "leftshoulder", label: "LB" },
  { data: "rightshoulder", label: "RB" },
  { data: "l4", label: "Back left" },
  { data: "r4", label: "Back right" },
  { data: "leftstick", label: "Left stick" },
  { data: "rightstick", label: "Right stick" },
];

const say = (body: string) => toaster.toast({ title: "GyroForAlly", body });

const nameOf = (game: number): string =>
  (window as any).appStore?.GetAppOverviewByAppID?.(game)?.display_name ?? `Game ${game}`;

/** With what the file says, also when it is a pair of buttons that the list does not have. */
const withCurrent = (options: { data: string; label: string }[], current: string) =>
  options.some((o) => o.data === current) ? options : [...options, { data: current, label: current }];

function Content() {
  const running = Number(Router.MainRunningApp?.appid ?? 0);
  const [games, setGames] = useState<number[] | null>(null);
  const [game, setGame] = useState(running);
  const [values, setValues] = useState<Values | null>(null);
  const [error, setError] = useState<string>();
  const waiting = useRef<Values>({});
  const timer = useRef<ReturnType<typeof setTimeout>>();

  const list = async () => {
    const answer = (await run([])) as Answer<{ games: number[] }>;
    setError(answer.error);
    const found = answer.values?.games ?? [];
    setGames(found);
    if (!running && found.length) setGame((g) => g || found[0]);
  };

  useEffect(() => {
    list();
  }, []);

  useEffect(() => {
    let current = true;
    setValues(null);
    if (games?.includes(game))
      (run([String(game)]) as Promise<Answer<Values>>).then((answer) => {
        if (!current) return;
        setError(answer.error);
        setValues(answer.values ?? null);
      });
    return () => {
      current = false;
    };
  }, [game, games]);

  const save = async () => {
    clearTimeout(timer.current);
    const changes = Object.entries(waiting.current).map(([name, value]) => `${name}=${value}`);
    waiting.current = {};
    if (!changes.length) return;
    const answer = (await run([String(game), ...changes])) as Answer<Values>;
    if (!answer.error) return;
    say(answer.error);
    const now = (await run([String(game)])) as Answer<Values>;
    if (now.values) setValues(now.values);
  };

  // A slider sends many values, so the file is written once it rests. Closing the panel must not lose the last one.
  const latestSave = useRef(save);
  latestSave.current = save;
  useEffect(() => () => void latestSave.current(), []);

  const change = (changed: Values) => {
    setValues((v) => v && { ...v, ...changed });
    Object.assign(waiting.current, changed);
    clearTimeout(timer.current);
    timer.current = setTimeout(() => latestSave.current(), 200);
  };

  const choose = async (next: number) => {
    await save();
    setGame(next);
  };

  const start = async () => {
    const answer = await run([String(game), "--new"]);
    if (answer.error) say(answer.error);
    await list();
  };

  if (error || !games)
    return (
      <PanelSection>
        <PanelSectionRow>{error ?? "…"}</PanelSectionRow>
      </PanelSection>
    );

  const choices = [...new Set([...(running ? [running] : []), ...games])];
  const picker = choices.length > 0 && (
    <PanelSectionRow>
      <DropdownItem
        label="Game"
        rgOptions={choices.map((g) => ({ data: g, label: nameOf(g) }))}
        selectedOption={game}
        onChange={(o) => choose(o.data)}
      />
    </PanelSectionRow>
  );

  if (!games.includes(game))
    return (
      <PanelSection>
        {picker || <PanelSectionRow>Start a game first.</PanelSectionRow>}
        {game > 0 && (
          <PanelSectionRow>
            <ButtonItem layout="below" onClick={start}>
              Use the gyro in this game
            </ButtonItem>
          </PanelSectionRow>
        )}
      </PanelSection>
    );

  if (!values) return <PanelSection>{picker}</PanelSection>;

  const number = (name: string) => parseFloat(values[name]);
  const slider = (name: string, label: string, min: number, max: number, step: number, unit = "", description?: string) => (
    <PanelSectionRow>
      <SliderField
        label={label}
        description={description}
        value={number(name)}
        min={min}
        max={max}
        step={step}
        valueSuffix={unit}
        showValue
        onChange={(v) => change({ [name]: String(+v.toFixed(3)) })}
      />
    </PanelSectionRow>
  );
  const toggle = (name: string, label: string) => (
    <PanelSectionRow>
      <ToggleField label={label} checked={values[name] === "1"} onChange={(on) => change({ [name]: on ? "1" : "0" })} />
    </PanelSectionRow>
  );

  // The file has the speed of fast turns in degrees, but as "times as fast" it stays right when the speed changes.
  const speed = number("Gyro.Sensitivity");
  const faster = speed > 0 ? number("Gyro.AccelSensitivity") / speed : 1;
  const setSpeed = (slow: number, times: number) =>
    change({ "Gyro.Sensitivity": String(+slow.toFixed(2)), "Gyro.AccelSensitivity": String(+(+slow.toFixed(2) * times).toFixed(3)) });
  const mode = values["Button.Mode"];

  return (
    <>
      <PanelSection>
        {picker}
        {toggle("Gyro.Enabled", "Gyro")}
      </PanelSection>

      <PanelSection title="Speed">
        <PanelSectionRow>
          <SliderField label="Speed" value={speed} min={0.5} max={8} step={0.1} showValue editableValue onChange={(v) => setSpeed(v, faster)} />
        </PanelSectionRow>
        <PanelSectionRow>
          <SliderField
            label="Fast turns"
            value={+faster.toFixed(1)}
            min={1}
            max={3}
            step={0.1}
            valueSuffix="×"
            showValue
            onChange={(v) => setSpeed(speed, +v.toFixed(1))}
          />
        </PanelSectionRow>
        {slider("Gyro.VerticalScale", "Up and down", 0.2, 1.5, 0.05, "×")}
        {toggle("Gyro.InvertX", "Invert left and right")}
        {toggle("Gyro.InvertY", "Invert up and down")}
      </PanelSection>

      <PanelSection title="Buttons">
        <PanelSectionRow>
          <DropdownItem label="Gyro is on" rgOptions={MODES} selectedOption={mode} onChange={(o) => change({ "Button.Mode": o.data })} />
        </PanelSectionRow>
        {mode !== "Always" && (
          <PanelSectionRow>
            <DropdownItem
              label="Button"
              rgOptions={withCurrent(BUTTONS, values["Button.Button"])}
              selectedOption={values["Button.Button"]}
              onChange={(o) => change({ "Button.Button": o.data })}
            />
          </PanelSectionRow>
        )}
        <PanelSectionRow>
          <DropdownItem
            label="Pause while held"
            rgOptions={withCurrent([{ data: "", label: "None" }, ...BUTTONS], values["Button.PauseButton"])}
            selectedOption={values["Button.PauseButton"]}
            onChange={(o) => change({ "Button.PauseButton": o.data })}
          />
        </PanelSectionRow>
      </PanelSection>

      <PanelSection title="Steady hand">
        {slider("Gyro.TriggerDamping", "Slower while you shoot", 0, 100, 5, "%")}
        <PanelSectionRow>
          <SliderField
            label="Smoothing"
            description="Slow movement gets smoother, but later"
            value={Math.round(number("Gyro.SmoothingTime") * 1000)}
            min={0}
            max={200}
            step={5}
            valueSuffix=" ms"
            showValue
            onChange={(v) => change({ "Gyro.SmoothingTime": String(v / 1000) })}
          />
        </PanelSectionRow>
        {slider("Gyro.TighteningThreshold", "Calm shaking below", 0, 10, 0.1, "°/s")}
        {slider("Gyro.SpeedDeadzone", "Ignore below", 0, 5, 0.1, "°/s")}
      </PanelSection>
    </>
  );
}

const Icon = () => (
  <svg width="1em" height="1em" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
    <circle cx="12" cy="12" r="3" />
    <ellipse cx="12" cy="12" rx="10" ry="4" />
    <ellipse cx="12" cy="12" rx="4" ry="10" />
  </svg>
);

export default definePlugin(() => ({
  name: "GyroForAlly",
  titleView: <div className={staticClasses.Title}>GyroForAlly</div>,
  content: <Content />,
  icon: <Icon />,
}));
