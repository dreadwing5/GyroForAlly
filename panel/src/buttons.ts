/** The buttons that can switch the gyro: their name in the settings file, Steam's word for them, and Steam's own sign. */
export type Button = { name: string; label: string; short: string; sign?: string };

const button = (name: string, label: string, short: string, sign?: string): Button => ({ name, label, short, sign });

export const LEFT = [button("lefttrigger", "Left Trigger", "LT", "xbox_lt"), button("leftshoulder", "Left Bumper", "LB", "xbox_lb")];
export const RIGHT = [button("righttrigger", "Right Trigger", "RT", "xbox_rt"), button("rightshoulder", "Right Bumper", "RB", "xbox_rb")];
export const LEFT_STICK = button("leftstick", "Left Stick Click", "L3", "shared_l3");
export const RIGHT_STICK = button("rightstick", "Right Stick Click", "R3", "shared_r3");
export const MIDDLE = [button("view", "View", "View", "sd_button_view"), button("menu", "Menu", "Menu", "sd_button_menu")];
/** The Ally has M2 and M1 printed on them, M1 under the right hand. Other devices say L4 and R4. */
export const BACK = [button("l4", "Left Back Button", "L4"), button("r4", "Right Back Button", "R4")];

let onAlly = false;

/** The ROG Ally and the Ally X look alike from the front. */
export const setDevice = (board: string) => {
  onAlly = /^RC7[12]L/.test(board);
  BACK[0].short = onAlly ? "M2" : "L4";
  BACK[1].short = onAlly ? "M1" : "R4";
};

export const isAlly = () => onAlly;

/** Up, left, right, down. */
export const DPAD = [
  button("dpup", "D-Pad Up", "↑", "shared_dpad_up"),
  button("dpleft", "D-Pad Left", "←", "shared_dpad_left"),
  button("dpright", "D-Pad Right", "→", "shared_dpad_right"),
  button("dpdown", "D-Pad Down", "↓", "shared_dpad_down"),
];
export const FACE = [
  button("y", "Y Button", "Y", "shared_button_y"),
  button("x", "X Button", "X", "shared_button_x"),
  button("b", "B Button", "B", "shared_button_b"),
  button("a", "A Button", "A", "shared_button_a"),
];

const ALL = [...LEFT, ...RIGHT, LEFT_STICK, RIGHT_STICK, ...MIDDLE, ...BACK, ...DPAD, ...FACE];

export const buttonNamed = (name: string) => ALL.find((b) => b.name === name) ?? button(name, name, name);

export const shortNames = (names: string[]) => names.map((name) => buttonNamed(name).short).join(", ");
