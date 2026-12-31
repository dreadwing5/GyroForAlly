import { Dropdown, ModalRoot, showModal } from "@decky/ui";
import { useState } from "react";
import { Ally, namesOf } from "./Ally";

type Behavior = { data: string; label: string };
type Choice = { chosen: string[]; behavior?: string };
type Props = {
  title: string;
  /** What it says when nothing is chosen. */
  none: string;
  hint?: string;
  behaviors?: Behavior[];
  start: Choice;
  onChange: (choice: Choice) => void;
};

/** Keeps its own state, because the panel that opened it may be gone by the time a button is pressed. */
const Chooser = ({ title, none, hint, behaviors, start, onChange, closeModal }: Props & { closeModal?: () => void }) => {
  const [choice, setChoice] = useState(start);
  const change = (next: Choice) => {
    setChoice(next);
    onChange(next);
  };
  const { chosen, behavior } = choice;
  return (
    <ModalRoot closeModal={closeModal} bAllowFullSize className="ally-dialog" modalClassName="ally-dialog">
      <style>{".ally-dialog { width: 860px !important; max-width: 94vw !important; box-sizing: border-box; }"}</style>
      <div>
        <Ally
          chosen={chosen}
          onPress={(button) => change({ ...choice, chosen: chosen.includes(button) ? chosen.filter((b) => b !== button) : [...chosen, button] })}
        >
          <div style={{ opacity: 0.7 }}>{title}</div>
          <div style={{ fontSize: "24px", fontWeight: 700, lineHeight: 1.1 }}>{namesOf(chosen) || none}</div>
          {hint && <div style={{ fontSize: "13px", opacity: 0.7 }}>{hint}</div>}
          {behaviors && chosen.length > 0 && (
            <div style={{ width: "240px" }}>
              <Dropdown rgOptions={behaviors} selectedOption={behavior} onChange={(o) => change({ ...choice, behavior: o.data })} />
            </div>
          )}
        </Ally>
      </div>
    </ModalRoot>
  );
};

export const openChooser = (props: Props) => showModal(<Chooser {...props} />);
