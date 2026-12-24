import type { Dictionary } from "../i18n/en.ts";

const BROWSERS: [RegExp, string][] = [
  [/Edg\//, "Edge"],
  [/OPR\//, "Opera"],
  [/Firefox\//, "Firefox"],
  [/Chrome\//, "Chrome"],
  [/Safari\//, "Safari"],
];

const SYSTEMS: [RegExp, string][] = [
  [/iPhone|iPad/, "iOS"],
  [/Android/, "Android"],
  [/Mac OS X/, "macOS"],
  [/Windows/, "Windows"],
  [/CrOS/, "ChromeOS"],
  [/Linux/, "Linux"],
];

const find = (table: [RegExp, string][], agent: string) =>
  table.find(([pattern]) => pattern.test(agent))?.[1];

/** What the phone's list of linked devices shows: "Chrome on macOS". */
export function deviceName(agent: string, t: Dictionary["link"]): string {
  const browser = find(BROWSERS, agent) ?? t.browser;
  const system = find(SYSTEMS, agent);
  return system ? t.device(browser, system) : browser;
}
