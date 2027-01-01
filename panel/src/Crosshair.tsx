import { Router } from "@decky/ui";
import { addEventListener, callable, removeEventListener } from "@decky/api";
import { useEffect, useState } from "react";

export type Look = Record<string, string>;

export const SHAPES = [
  { data: "None", label: "Off" },
  { data: "Dot", label: "Dot" },
  { data: "Circle", label: "Circle" },
  { data: "CircleDot", label: "Circle with Dot" },
  { data: "Cross", label: "Cross" },
  { data: "CrossDot", label: "Cross with Dot" },
];

export const COLORS = [
  { data: "FFFFFF", label: "White" },
  { data: "00FF66", label: "Green" },
  { data: "00E5FF", label: "Cyan" },
  { data: "FFE600", label: "Yellow" },
  { data: "FF8A00", label: "Orange" },
  { data: "FF3030", label: "Red" },
  { data: "FF4FD8", label: "Pink" },
  { data: "000000", label: "Black" },
];

const EDGE = 1.5;

export const Drawing = ({ look }: { look: Look }) => {
  const number = (name: string) => parseFloat(look[`Crosshair.${name}`]);
  const shape = look["Crosshair.Shape"] ?? "None";
  const color = `#${look["Crosshair.Color"]}`;
  const [size, thickness, gap] = [number("Size") / 2, number("Thickness"), number("Gap")];
  if (shape === "None") return null;

  const reach = (shape.startsWith("Cross") ? gap + size : size) + thickness + EDGE;
  const parts = (paint: string, more: number) => (
    <g fill="none" stroke={paint} strokeWidth={thickness + 2 * more}>
      {shape.startsWith("Circle") && <circle r={size} />}
      {shape === "Dot" && <circle r={size + more} fill={paint} stroke="none" />}
      {shape.endsWith("Dot") && shape !== "Dot" && <circle r={thickness + more} fill={paint} stroke="none" />}
      {shape.startsWith("Cross") &&
        [0, 90, 180, 270].map((turn) => <line key={turn} x1={gap - more} x2={gap + size + more} transform={`rotate(${turn})`} />)}
    </g>
  );
  return (
    <svg
      width={2 * reach}
      height={2 * reach}
      viewBox={`${-reach} ${-reach} ${2 * reach} ${2 * reach}`}
      style={{ display: "block", opacity: number("Opacity") / 100 }}
    >
      {look["Crosshair.Outline"] === "1" && parts(color === "#000000" ? "#fff" : "#000", EDGE)}
      {parts(color, 0)}
    </svg>
  );
};

/** Steam draws itself over the game only while something asks for it, as its notifications do. The game keeps the controls. */
const NOTIFICATION = 1;
const NAME = "GyroForAlly";
type Composition = {
  AddMinimumCompositionStateRequest(state: number, name: string): void;
  RemoveMinimumCompositionStateRequest(state: number, name: string): void;
};

const OverGame = ({ look }: { look: Look }) => {
  // From the middle to where the aim will be, in heights of the screen.
  const place = (name: string) => parseFloat(look[name]) || 0;
  useEffect(() => {
    const composition: Composition | undefined = (Router.WindowStore?.GamepadUIMainWindowInstance as any)?.CompositionStateStore;
    composition?.AddMinimumCompositionStateRequest(NOTIFICATION, NAME);
    return () => composition?.RemoveMinimumCompositionStateRequest(NOTIFICATION, NAME);
  }, []);
  return (
    <div
      style={{
        position: "fixed",
        left: `calc(50% + ${100 * place("Right")}vh)`,
        top: `calc(50% - ${100 * place("Up")}vh)`,
        transform: "translate(-50%, -50%)",
        transition: "left 60ms linear, top 60ms linear",
        zIndex: 7002,
        pointerEvents: "none",
      }}
    >
      <Drawing look={look} />
    </div>
  );
};

const lookNow = callable<[], Look>("crosshair");

/** The service says when to show it and how it looks. */
export const Crosshair = () => {
  const [look, setLook] = useState<Look>({});
  useEffect(() => {
    let isNew = true; // An event is newer than the answer to the question.
    const listener = addEventListener<[Look]>("crosshair", (next) => {
      isNew = false;
      setLook(next);
    });
    lookNow().then((now) => isNew && setLook(now));
    return () => {
      isNew = false;
      removeEventListener("crosshair", listener);
    };
  }, []);
  return look["Crosshair.Shape"] ? <OverGame look={look} /> : null;
};
