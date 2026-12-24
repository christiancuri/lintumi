import { create } from "zustand";

import { createTimes } from "../lib/times.ts";
import type { Times } from "../lib/times.ts";
import { en } from "./en.ts";
import type { Dictionary } from "./en.ts";
import { pt } from "./pt.ts";

export type Language = "en" | "pt";
export type LanguageChoice = Language | "system";

const DICTIONARIES: Record<Language, Dictionary> = { en, pt };
const STORAGE_KEY = "lintumi.language";

/** The first language of the browser that lintumi speaks, else English. */
export function pickLanguage(preferred: readonly string[]): {
  language: Language;
  locale: string;
} {
  for (const locale of preferred) {
    const language = locale.toLowerCase().split("-")[0];
    // The Portuguese here is Brazilian, dates included.
    if (language === "pt") return { language, locale: "pt-BR" };
    if (language === "en") return { language, locale };
  }
  return { language: "en", locale: "en" };
}

interface LanguageState {
  choice: LanguageChoice;
  language: Language;
  t: Dictionary;
  times: Times;
}

function stateOf(choice: LanguageChoice): LanguageState {
  const preferred = navigator.languages.filter(
    (locale) => choice === "system" || locale.startsWith(choice),
  );
  const { language, locale } = pickLanguage(
    preferred.length > 0 || choice === "system" ? preferred : [choice],
  );
  const t = DICTIONARIES[language];
  document.documentElement.lang = language === "pt" ? "pt-BR" : "en";
  return { choice, language, t, times: createTimes(locale, t.time) };
}

function savedChoice(): LanguageChoice {
  const saved = localStorage.getItem(STORAGE_KEY);
  return saved === "en" || saved === "pt" ? saved : "system";
}

export const useLanguage = create<LanguageState>(() => stateOf(savedChoice()));

export function chooseLanguage(choice: LanguageChoice): void {
  if (choice === "system") localStorage.removeItem(STORAGE_KEY);
  else localStorage.setItem(STORAGE_KEY, choice);
  useLanguage.setState(stateOf(choice));
}

globalThis.addEventListener("languagechange", () => {
  useLanguage.setState(({ choice }) => stateOf(choice));
});

export const useT = (): Dictionary => useLanguage((state) => state.t);
export const useTimes = (): Times => useLanguage((state) => state.times);
