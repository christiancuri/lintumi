import { create } from "zustand";

export type ThemeChoice = "system" | "light" | "dark";

/** Also read by public/theme.js, before the first paint. */
const STORAGE_KEY = "lintumi.theme";
const dark = matchMedia("(prefers-color-scheme: dark)");

function saved(): ThemeChoice {
  const value = localStorage.getItem(STORAGE_KEY);
  return value === "light" || value === "dark" ? value : "system";
}

function apply(choice: ThemeChoice): void {
  const isDark = choice === "dark" || (choice === "system" && dark.matches);
  document.documentElement.dataset["theme"] = isDark ? "dark" : "light";
}

export const useTheme = create<{ choice: ThemeChoice }>(() => ({
  choice: saved(),
}));

export function chooseTheme(choice: ThemeChoice): void {
  if (choice === "system") localStorage.removeItem(STORAGE_KEY);
  else localStorage.setItem(STORAGE_KEY, choice);
  useTheme.setState({ choice });
  apply(choice);
}

dark.addEventListener("change", () => apply(useTheme.getState().choice));
