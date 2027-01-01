import { ButtonItem, DropdownItem, Field, Focusable, PanelSection, PanelSectionRow, Router, SliderField, ToggleField, staticClasses } from "@decky/ui";
import { callable, definePlugin, routerHook, toaster, useQuickAccessVisible } from "@decky/api";
import { ReactNode, useEffect, useRef, useState } from "react";
import { setDevice, shortNames } from "./buttons";
import { COLORS, Crosshair, Drawing, SHAPES } from "./Crosshair";
import { CHOOSER_ROUTE, Chooser, openChooser } from "./Chooser";

/** In ms. After a longer pause the menu starts from its first page. */
const FORGET_PAGE = 30_000;

/** The service sees in the game itself whether the player aims. */
const ACTIVE_MODES = [
  { data: "0", label: "Always" },
  { data: "1", label: "ADS Only" },
];

type Values = Record<string, string>;
type Answer<T> = { values?: T; error?: string; trouble?: string };

/** The words after "gyro-for-ally settings". */
const run = callable<[words: string[]], Answer<unknown>>("settings");

// The words are Steam's own, so that nobody has to learn them twice.
const BEHAVIORS = [
  { data: "WhileHeld", label: "Hold to Enable Gyro" },
  { data: "OffWhileHeld", label: "Hold to Suppress Gyro" },
  { data: "Toggle", label: "Toggle Gyro On/Off" },
];

const NO_MOTION = "No gyro found. Set the controller type of this device to Steam Deck, and restart it.";

type Page = "main" | "crosshair" | "advanced";

const say = (body: string) => toaster.toast({ title: "GyroForAlly", body });

const nameOf = (game: number): string =>
  (window as any).appStore?.GetAppOverviewByAppID?.(game)?.display_name ?? `Game ${game}`;

/** A line that opens something. */
const Opener = ({ label, value, focused, onOpen, description }: { label: string; description?: string; value?: string; focused?: boolean; onOpen: () => void }) => {
  const line = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (focused) line.current?.focus();
  }, []);
  return (
    <PanelSectionRow>
      <Field ref={line} label={label} description={description} focusable highlightOnFocus onActivate={onOpen}>
        {value} ›
      </Field>
    </PanelSectionRow>
  );
};

/** B goes back, as everywhere in Steam. */
const SubPage = ({ title, onBack, children }: { title: string; onBack: () => void; children: ReactNode }) => (
  <Focusable onCancel={onBack}>
    <PanelSection title={title}>
      {children}
      <PanelSectionRow>
        <ButtonItem layout="below" onClick={onBack}>
          Done
        </ButtonItem>
      </PanelSectionRow>
    </PanelSection>
  </Focusable>
);

function Content() {
  const running = Number(Router.MainRunningApp?.appid ?? 0);
  const [games, setGames] = useState<number[] | null>(null);
  const [supported, setSupported] = useState<number[]>([]);
  const [game, setGame] = useState(running);
  const [values, setValues] = useState<Values | null>(null);
  const [error, setError] = useState<string>();
  const [hint, setHint] = useState("");
  const [page, setPage] = useState<Page>("main");
  const [lastPage, setLastPage] = useState<Page>("main");
  const waiting = useRef<Values>({});
  const timer = useRef<ReturnType<typeof setTimeout>>();
  const choices = useRef(0); // How many there were, so that an older answer does not undo a newer choice.
  const visible = useQuickAccessVisible();
  const before = useRef({ running, hidden: Date.now() });

  const list = async () => {
    const answer = (await run([])) as Answer<{ games: number[]; supported: number[]; device: string; hasMotion: boolean }>;
    setHint(answer.trouble || (answer.values?.hasMotion === false ? NO_MOTION : ""));
    setDevice(answer.values?.device ?? "");
    setError(answer.error);
    const known = answer.values?.supported ?? [];
    setSupported(known);
    // Version 1.0.0 could make a file for any game.
    const found = (answer.values?.games ?? []).filter((g) => known.includes(g));
    setGames(found);
    if (!running && found.length) setGame((g) => g || found[0]);
  };

  // The panel stays when Steam's menu closes, and looks again when it opens.
  useEffect(() => {
    if (!visible) {
      before.current.hidden = Date.now();
      void latestSave.current();
      return;
    }
    if (Date.now() - before.current.hidden > FORGET_PAGE) {
      setPage("main");
      setLastPage("main");
    }
    if (running && running !== before.current.running) setGame(running);
    before.current.running = running;
    latestSave.current().then(list);
  }, [visible]);

  useEffect(() => setValues(null), [game]);

  useEffect(() => {
    let current = true;
    const known = choices.current;
    if (games?.includes(game))
      (run([String(game)]) as Promise<Answer<Values>>).then((answer) => {
        if (!current || known !== choices.current) return;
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
    choices.current++;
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

  const offered = [...new Set([...(running ? [running] : []), ...games])];
  const picker = (offered.length > 0 || hint) && (
    <PanelSectionRow>
      {hint && <Field label={hint} bottomSeparator="none" />}
      {offered.length > 0 && (
        <DropdownItem
          layout="below"
          bottomSeparator="none"
          rgOptions={offered.map((g) => ({ data: g, label: nameOf(g) }))}
          selectedOption={game}
          onChange={(o) => choose(o.data)}
        />
      )}
    </PanelSectionRow>
  );

  if (!games.includes(game))
    return (
      <PanelSection>
        {picker}
        {!offered.length && <PanelSectionRow>Start {supported.map(nameOf).join(" or ")} first.</PanelSectionRow>}
        {game > 0 && !supported.includes(game) && (
          <PanelSectionRow>The gyro doesn't work in this game yet. Steam's own gyro does.</PanelSectionRow>
        )}
        {supported.includes(game) && (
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
  const toggle = (name: string, label: string, description?: string) => (
    <PanelSectionRow>
      <ToggleField label={label} description={description} checked={values[name] === "1"} onChange={(on) => change({ [name]: on ? "1" : "0" })} />
    </PanelSectionRow>
  );

  // The file has the speed of fast turns in degrees, but as "times as fast" it stays right when the speed changes.
  const speed = number("Gyro.Sensitivity");
  const faster = speed > 0 ? number("Gyro.AccelSensitivity") / speed : 1;
  const setSpeed = (slow: number, times: number) =>
    change({
      "Gyro.Sensitivity": String(+slow.toFixed(2)),
      "Gyro.AccelSensitivity": String(+(+slow.toFixed(2) * times).toFixed(3)),
      // A file without it means the same as Sensitivity, and then it would move along.
      "Gyro.AimSensitivity": values["Gyro.AimSensitivity"],
    });
  const mode = values["Button.Mode"];
  // As in Steam: without a button the gyro is always on.
  const split = (names: string) => names.split(",").filter(Boolean);
  const buttons = mode === "Always" ? [] : split(values["Button.Button"]);
  const suppressing = split(values["Button.PauseButton"]);
  const adsOnly = values["Button.AimOnly"] === "1";
  const noButton = adsOnly ? "Not Needed" : "Always On";
  const activeWhen = adsOnly ? "Only while you aim down sights" : buttons.length ? "Whenever you use your gyro buttons" : "The gyro works all the time";
  const chooseButtons = () =>
    openChooser({
      title: "Choose Gyro Button(s)",
      none: noButton,
      behaviors: BEHAVIORS,
      start: { chosen: buttons, behavior: mode === "Always" ? "WhileHeld" : mode },
      onChange: ({ chosen, behavior }) =>
        change({ "Button.Button": chosen.join(","), "Button.Mode": chosen.length ? behavior! : "Always" }),
    });
  const chooseSuppressing = () =>
    openChooser({
      title: "Hold to Suppress Gyro",
      none: "None",
      start: { chosen: suppressing },
      onChange: ({ chosen }) => change({ "Button.PauseButton": chosen.join(",") }),
    });

  const open = (next: Page) => {
    setLastPage(page);
    setPage(next);
  };

  const dropdown = (name: string, label: string, options: { data: string; label: string }[], description?: string) => (
    <PanelSectionRow>
      <DropdownItem label={label} description={description} rgOptions={options} selectedOption={values[name]} strDefaultLabel={values[name]} onChange={(o) => change({ [name]: o.data })} />
    </PanelSectionRow>
  );
  const shape = values["Crosshair.Shape"];

  if (page === "crosshair")
    return (
      <SubPage title="Crosshair" onBack={() => open("advanced")}>
        {shape !== "None" && (
          <PanelSectionRow>
            <div style={{ height: 110, display: "flex", alignItems: "center", justifyContent: "center", background: "linear-gradient(90deg, #26313a, #5d6d5a 50%, #dfe7ec)" }}>
              <Drawing look={values} />
            </div>
          </PanelSectionRow>
        )}
        {dropdown("Crosshair.Shape", "Shape", SHAPES, "Goes away while you aim, when the game shows its own")}
        {shape !== "None" && (
          <>
            {dropdown("Crosshair.Color", "Color", COLORS)}
            {slider("Crosshair.Size", "Size", 2, 80, 1)}
            {shape !== "Dot" && slider("Crosshair.Thickness", "Thickness", 1, 8, 0.5)}
            {shape.startsWith("Cross") && slider("Crosshair.Gap", "Gap", 0, 30, 1)}
            {slider("Crosshair.Opacity", "Opacity", 10, 100, 5, "%")}
            {toggle("Crosshair.Outline", "Outline")}
            {toggle("Crosshair.KeepTarget", "Keep Target When Aiming", "You aim at what was under the crosshair")}
          </>
        )}
      </SubPage>
    );

  if (page === "advanced")
    return (
      <SubPage title="Advanced" onBack={() => open("main")}>
        <Opener label="Gyro Button(s)" description="Buttons that turn the gyro on or off" value={shortNames(buttons) || noButton} focused={lastPage !== "crosshair"} onOpen={chooseButtons} />
        <Opener
          label="Hold to Suppress Gyro"
          description="To move your hands back without turning the camera"
          value={shortNames(suppressing) || "None"} onOpen={chooseSuppressing} />
        <Opener
          label="Crosshair"
          description="Shows where you will aim, before you do"
          value={SHAPES.find((s) => s.data === shape)?.label}
          focused={lastPage === "crosshair"}
          onOpen={() => open("crosshair")}
        />
        {toggle("Gyro.ZoomScaling", "Zoom Scaling", "Slows the gyro the more you zoom in")}
        {slider("Gyro.VerticalScale", "Vertical Sensitivity Scale", 0.2, 1.5, 0.05, "×", "Up and down, compared with left and right")}
        <PanelSectionRow>
          <SliderField
            label="Acceleration"
            description="Makes fast turns go further"
            value={+faster.toFixed(1)}
            min={1}
            max={3}
            step={0.1}
            valueSuffix="×"
            showValue
            onChange={(v) => setSpeed(speed, +v.toFixed(1))}
          />
        </PanelSectionRow>
        {slider("Gyro.TriggerDamping", "Trigger Dampening Right", 0, 100, 5, "%", "Keeps your aim steady while you pull the right trigger")}
        <PanelSectionRow>
          <SliderField
            label="Smoothing"
            description="Less shaking, but the camera reacts a little later"
            value={Math.round(number("Gyro.SmoothingTime") * 1000)}
            min={0}
            max={200}
            step={5}
            valueSuffix=" ms"
            showValue
            onChange={(v) => change({ "Gyro.SmoothingTime": String(v / 1000) })}
          />
        </PanelSectionRow>
        {slider("Gyro.TighteningThreshold", "Gyro Precision Speed", 0, 10, 0.1, "°/s", "Steadies your aim while your hands move slower than this")}
        {toggle("Gyro.InvertX", "Invert X Output", "Swaps left and right")}
        {toggle("Gyro.InvertY", "Invert Y Output", "Swaps up and down")}
      </SubPage>
    );

  return (
    <PanelSection>
      {picker}
      {toggle("Gyro.Enabled", "Enable Gyro", "Turn the camera by moving the device")}
      {values["Gyro.Enabled"] === "1" && (
        <>
          {dropdown("Button.AimOnly", "Active Mode", ACTIVE_MODES, activeWhen)}
          {!adsOnly && (
            <PanelSectionRow>
              <SliderField
                label="Gyro Sensitivity"
                description="At 1× the camera turns as far as your hands"
                value={speed}
                min={0.5}
                max={8}
                step={0.1}
                valueSuffix="×"
                showValue
                onChange={(v) => setSpeed(v, faster)}
              />
            </PanelSectionRow>
          )}
          {slider("Gyro.AimSensitivity", "ADS Sensitivity", 0.5, 8, 0.1, "×", "Sensitivity while you aim down sights")}
          <Opener label="Advanced" focused={lastPage === "advanced"} onOpen={() => open("advanced")} />
        </>
      )}
    </PanelSection>
  );
}

const Icon = () => (
  <svg width="1em" height="1em" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
    <circle cx="12" cy="12" r="3" />
    <ellipse cx="12" cy="12" rx="10" ry="4" />
    <ellipse cx="12" cy="12" rx="4" ry="10" />
  </svg>
);

export default definePlugin(() => {
  routerHook.addRoute(CHOOSER_ROUTE, Chooser, { exact: true });
  routerHook.addGlobalComponent("GyroForAllyCrosshair", Crosshair);
  return {
    name: "GyroForAlly",
    titleView: <div className={staticClasses.Title}>GyroForAlly</div>,
    content: <Content />,
    // Decky takes the panel away while Steam's menu counts as hidden, and then a choice from a dropdown could get lost.
    alwaysRender: true,
    icon: <Icon />,
    onDismount: () => {
      routerHook.removeRoute(CHOOSER_ROUTE);
      routerHook.removeGlobalComponent("GyroForAllyCrosshair");
    },
  };
});
