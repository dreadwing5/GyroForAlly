import {
  ButtonItem,
  DropdownItem,
  PanelSection,
  PanelSectionRow,
  SliderField,
  ToggleField,
  staticClasses,
} from "@decky/ui";
import { callable, definePlugin, toaster } from "@decky/api";
import { useEffect, useRef, useState } from "react";

type Settings =
  | { found: true; path: string; values: Record<string, string> }
  | { found: false; reason: string };

const getSettings = callable<[], Settings>("get_settings");
const setSetting = callable<[section: string, key: string, value: string], { ok: boolean; error?: string }>(
  "set_setting",
);

const MODES = [
  { data: "WhileHeld", label: "While button is held" },
  { data: "OffWhileHeld", label: "Always on, off while held" },
  { data: "Toggle", label: "Toggle with button" },
  { data: "Always", label: "Always on" },
];

// Steam-style names. "data" is the name written to TR2013Gyro.ini.
const BUTTONS = [
  { data: "lefttrigger", label: "LT", long: "Left trigger" },
  { data: "righttrigger", label: "RT", long: "Right trigger" },
  { data: "leftshoulder", label: "LB", long: "Left bumper" },
  { data: "rightshoulder", label: "RB", long: "Right bumper" },
  { data: "l4", label: "L4", long: "Left back button" },
  { data: "r4", label: "R4", long: "Right back button" },
  { data: "leftstick", label: "L3", long: "Left stick click" },
  { data: "rightstick", label: "R3", long: "Right stick click" },
  { data: "a", label: "A", long: "A button" },
  { data: "b", label: "B", long: "B button" },
  { data: "x", label: "X", long: "X button" },
  { data: "y", label: "Y", long: "Y button" },
  { data: "view", label: "View", long: "View button" },
  { data: "menu", label: "Menu", long: "Menu button" },
  { data: "dpup", label: "D-pad Up", long: "D-pad up" },
  { data: "dpdown", label: "D-pad Down", long: "D-pad down" },
  { data: "dpleft", label: "D-pad Left", long: "D-pad left" },
  { data: "dpright", label: "D-pad Right", long: "D-pad right" },
];
// Older ini names -> current names.
const ALIASES: Record<string, string> = { paddle2: "l4", paddle1: "r4", back: "view", start: "menu" };

const captureButton = callable<[timeout: number], { ok: boolean; button?: string; error?: string }>(
  "capture_button",
);

function parseButtons(value: string | undefined): string[] {
  const names = (value ?? "lefttrigger")
    .split(",")
    .map((n) => n.trim().toLowerCase())
    .filter(Boolean)
    .map((n) => ALIASES[n] ?? n);
  return [...new Set(names)];
}

function buttonLabel(name: string): string {
  return BUTTONS.find((b) => b.data === name)?.label ?? name;
}

function num(values: Record<string, string>, key: string, fallback: number): number {
  const v = parseFloat(values[key]);
  return Number.isFinite(v) ? v : fallback;
}

function Content() {
  const [settings, setSettings] = useState<Settings | null>(null);
  const timers = useRef<Record<string, ReturnType<typeof setTimeout>>>({});
  const [capturing, setCapturing] = useState(false);
  const [showAll, setShowAll] = useState(false);

  useEffect(() => {
    getSettings().then(setSettings);
  }, []);

  if (!settings) {
    return (
      <PanelSection>
        <PanelSectionRow>Loading…</PanelSectionRow>
      </PanelSection>
    );
  }
  if (!settings.found) {
    return (
      <PanelSection>
        <PanelSectionRow>{settings.reason}</PanelSectionRow>
      </PanelSection>
    );
  }

  const values = settings.values;

  // Update the UI immediately; write to the ini once the value stops changing (sliders send many events).
  const update = (section: string, key: string, value: string, delay = 250) => {
    const full = `${section}.${key}`;
    setSettings((prev) => (prev && prev.found ? { ...prev, values: { ...prev.values, [full]: value } } : prev));
    clearTimeout(timers.current[full]);
    timers.current[full] = setTimeout(async () => {
      const result = await setSetting(section, key, value);
      if (!result.ok) toaster.toast({ title: "TR2013 Gyro", body: result.error ?? "Could not save" });
    }, delay);
  };

  const sens = num(values, "Gyro.Sensitivity", 2);
  const accel = num(values, "Gyro.AccelSensitivity", sens);

  const enabled = values["Gyro.Enabled"] !== "0";
  const selected = parseButtons(values["Button.Button"]);

  const setButtons = (names: string[]) => {
    if (!names.length) {
      toaster.toast({ title: "TR2013 Gyro", body: "Keep at least one button, or set Gyro mode to Always on" });
      return;
    }
    update("Button", "Button", names.join(","), 0);
  };

  const capture = async () => {
    setCapturing(true);
    try {
      const result = await captureButton(6);
      if (result.ok && result.button) {
        setButtons([result.button]);
        toaster.toast({ title: "TR2013 Gyro", body: `Gyro button set to ${buttonLabel(result.button)}` });
      } else {
        toaster.toast({ title: "TR2013 Gyro", body: result.error ?? "No button detected" });
      }
    } finally {
      setCapturing(false);
    }
  };

  return (
    <>
      <PanelSection>
        <PanelSectionRow>
          <ToggleField
            label="Gyro enabled"
            description={enabled ? undefined : "Gyro is off; the settings below are kept"}
            checked={enabled}
            onChange={(c) => update("Gyro", "Enabled", c ? "1" : "0", 0)}
          />
        </PanelSectionRow>
      </PanelSection>

      <PanelSection title="Activation">
        <PanelSectionRow>
          <DropdownItem
            label="Gyro mode"
            rgOptions={MODES}
            selectedOption={values["Button.Mode"] ?? "WhileHeld"}
            onChange={(o) => update("Button", "Mode", String(o.data), 0)}
          />
        </PanelSectionRow>
      </PanelSection>

      {values["Button.Mode"] !== "Always" && (
        <PanelSection title="Gyro activation buttons">
          <PanelSectionRow>
            <div>
              {selected.length ? selected.map(buttonLabel).join("  +  ") : "None"}
              <div style={{ fontSize: "12px", opacity: 0.7 }}>Gyro reacts while any of these is held</div>
            </div>
          </PanelSectionRow>
          <PanelSectionRow>
            <ButtonItem layout="below" disabled={capturing} onClick={capture}>
              {capturing ? "Press a button on your controller…" : "Set by pressing a button"}
            </ButtonItem>
          </PanelSectionRow>
          <PanelSectionRow>
            <ToggleField label="Choose buttons from a list" checked={showAll} onChange={setShowAll} />
          </PanelSectionRow>
          {showAll &&
            BUTTONS.map((b) => (
              <PanelSectionRow key={b.data}>
                <ToggleField
                  label={b.label}
                  description={b.long}
                  checked={selected.includes(b.data)}
                  onChange={(on) => setButtons(on ? [...selected, b.data] : selected.filter((n) => n !== b.data))}
                />
              </PanelSectionRow>
            ))}
        </PanelSection>
      )}

      <PanelSection title="Sensitivity">
        <PanelSectionRow>
          <SliderField
            label="Sensitivity"
            description="Camera degrees per degree you turn the controller"
            value={sens}
            min={0.5}
            max={6}
            step={0.1}
            showValue
            editableValue
            onChange={(v) => {
              update("Gyro", "Sensitivity", v.toFixed(1));
              // keep acceleration off when it was off (AccelSensitivity == Sensitivity)
              if (Math.abs(accel - sens) < 0.001) update("Gyro", "AccelSensitivity", v.toFixed(1));
            }}
          />
        </PanelSectionRow>
        <PanelSectionRow>
          <SliderField
            label="Vertical sensitivity"
            description="Up/down speed relative to left/right"
            value={num(values, "Gyro.VerticalScale", 0.8)}
            min={0.3}
            max={1.5}
            step={0.05}
            showValue
            onChange={(v) => update("Gyro", "VerticalScale", v.toFixed(2))}
          />
        </PanelSectionRow>
        <PanelSectionRow>
          <ToggleField
            label="Invert left/right"
            checked={values["Gyro.InvertX"] === "1"}
            onChange={(c) => update("Gyro", "InvertX", c ? "1" : "0", 0)}
          />
        </PanelSectionRow>
        <PanelSectionRow>
          <ToggleField
            label="Invert up/down"
            checked={values["Gyro.InvertY"] === "1"}
            onChange={(c) => update("Gyro", "InvertY", c ? "1" : "0", 0)}
          />
        </PanelSectionRow>
      </PanelSection>

      <PanelSection title="Feel">
        <PanelSectionRow>
          <SliderField
            label="Tightening"
            description="Ignores hand shake below this speed (deg/s)"
            value={num(values, "Gyro.TighteningThreshold", 3)}
            min={0}
            max={10}
            step={0.5}
            showValue
            onChange={(v) => update("Gyro", "TighteningThreshold", v.toFixed(1))}
          />
        </PanelSectionRow>
        <PanelSectionRow>
          <SliderField
            label="Smoothing"
            description="Smooths movement slower than this (deg/s)"
            value={num(values, "Gyro.SmoothingThreshold", 6)}
            min={0}
            max={15}
            step={0.5}
            showValue
            onChange={(v) => update("Gyro", "SmoothingThreshold", v.toFixed(1))}
          />
        </PanelSectionRow>
        <PanelSectionRow>
          <SliderField
            label="Acceleration"
            description="Sensitivity at fast turns (equal to Sensitivity = off)"
            value={accel}
            min={0.5}
            max={8}
            step={0.1}
            showValue
            onChange={(v) => update("Gyro", "AccelSensitivity", v.toFixed(1))}
          />
        </PanelSectionRow>
        <PanelSectionRow>
          <SliderField
            label="Output scale"
            description="Mouse counts per degree; tune so Sensitivity 1.0 feels 1:1"
            value={num(values, "Output.MouseCountsPerDegree", 10)}
            min={1}
            max={40}
            step={0.5}
            showValue
            onChange={(v) => update("Output", "MouseCountsPerDegree", v.toFixed(1))}
          />
        </PanelSectionRow>
      </PanelSection>
    </>
  );
}

function GyroIcon() {
  return (
    <svg width="1em" height="1em" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2">
      <circle cx="12" cy="12" r="3" />
      <ellipse cx="12" cy="12" rx="10" ry="4" />
      <ellipse cx="12" cy="12" rx="4" ry="10" />
    </svg>
  );
}

export default definePlugin(() => ({
  name: "TR2013 Gyro",
  titleView: <div className={staticClasses.Title}>TR2013 Gyro</div>,
  content: <Content />,
  icon: <GyroIcon />,
}));
