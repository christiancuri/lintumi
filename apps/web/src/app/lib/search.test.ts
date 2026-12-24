import { describe, expect, it } from "vitest";

import { matchesPerson, plain } from "./search.ts";

describe("search", () => {
  it("ignores case and accents", () => {
    expect(plain("Clínica São João")).toBe("clinica sao joao");
    expect(matchesPerson("tomas", "Tomás Rey", [])).toBe(true);
  });

  it("finds numbers however they are written", () => {
    const addresses = ["+551155500118"];
    expect(matchesPerson("5550-0118", "Marina", addresses)).toBe(true);
    expect(matchesPerson("55", "Marina", addresses)).toBe(false);
    expect(matchesPerson("room 555", "Marina", addresses)).toBe(false);
  });
});
