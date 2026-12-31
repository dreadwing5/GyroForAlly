import { readFileSync } from "node:fs";
import deckyPlugin from "@decky/rollup";

/** The drawing goes into index.js itself, so that a new version of the panel is a single file. */
const drawings = {
  name: "drawings",
  load: (id) => (id.endsWith(".svg") ? `export default ${JSON.stringify(readFileSync(id, "utf8"))};` : null),
};

const config = deckyPlugin({});
config.plugins = [drawings, ...config.plugins.filter((p) => p.name !== "assets")];

export default config;
