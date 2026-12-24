import { describe, expect, it } from "vitest";

import { en } from "../i18n/en.ts";
import { pt } from "../i18n/pt.ts";
import { createTimes } from "./times.ts";

const at = (day: number, hour = 14) =>
  new Date(2026, 11, day, hour, 32).getTime();

describe("createTimes", () => {
  const now = at(23, 15);
  const english = createTimes("en-US", en.time);
  const portuguese = createTimes("pt-BR", pt.time);

  it("says how long ago in both languages", () => {
    expect(english.ago(now - 1000, now)).toBe("just now");
    expect(portuguese.ago(now - 5 * 60_000, now)).toBe("há 5 min");
  });

  it("names days, then dates", () => {
    expect(english.day(at(23), now)).toBe("Today");
    expect(portuguese.day(at(22), now)).toBe("Ontem");
    expect(english.short(at(20), now)).toBe("Sun");
    expect(portuguese.short(at(20), now)).toBe("dom");
    expect(portuguese.day(at(20), now)).toBe("Domingo");
    expect(english.short(at(2), now)).toBe("Dec 2");
    expect(portuguese.day(at(2), now)).toBe("2 de dezembro");
  });
});
