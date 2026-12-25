import { describe, expect, it } from "vitest";

import { lineOf, linesInPhone, nameLines, usualLine } from "./sims.ts";
import type { Sim } from "./sims.ts";

function sim(id: string, more: Partial<Sim> = {}): Sim {
  return {
    id,
    slot: 1,
    label: null,
    carrier: null,
    number: null,
    color: "blue",
    ...more,
  };
}

const names = (...sims: Sim[]) =>
  [...nameLines(sims).values()].map(({ name }) => name);

describe("nameLines", () => {
  it("takes the label, then the carrier, then the slot", () => {
    const number = "+55 11 5555-1234";
    expect(
      names(sim("a", { label: "Work", carrier: "Claro", number })),
    ).toEqual(["Work · 1234"]);
    expect(names(sim("a", { carrier: "Claro", number }))).toEqual([
      "Claro · 1234",
    ]);
    expect(names(sim("a", { carrier: "Claro" }))).toEqual(["Claro"]);
    expect(names(sim("a", { slot: 2 }))).toEqual(["SIM 2"]);
    expect(names(sim("a", { label: " ", carrier: "", number: "" }))).toEqual([
      "SIM 1",
    ]);
  });

  it("tells two equal ones in the phone apart by their slot", () => {
    const carrier = "Claro";
    expect(
      names(
        sim("a", { carrier }),
        sim("b", { carrier, slot: 2 }),
        sim("c", { carrier, slot: null }),
      ),
    ).toEqual(["Claro · SIM 1", "Claro · SIM 2", "Claro"]);
    expect(
      names(sim("a", { carrier }), sim("b", { carrier, slot: null })),
    ).toEqual(["Claro", "Claro"]);
  });

  it("names one that is not in the phone", () => {
    expect(
      names(
        sim("a", { slot: null }),
        sim("b", { slot: null, number: "+15555550167" }),
      ),
    ).toEqual(["SIM", "SIM · 0167"]);
  });
});

const lines = nameLines([
  sim("second", { slot: 2, label: "Work" }),
  sim("first", { carrier: "Claro" }),
  sim("gone", { slot: null, carrier: "Vivo" }),
]);

describe("lineOf", () => {
  const name = (simId: string | null, slot: 1 | 2 | null, sending = false) =>
    lineOf({ simId, sim: slot }, lines, sending)?.name;

  it("goes by the id, also for one that was taken out", () => {
    expect(name("second", 1)).toBe("Work");
    expect(name("gone", 1)).toBe("Vivo");
  });

  it("goes by the slot only for a text being sent", () => {
    expect(name(null, 2, true)).toBe("Work");
    expect(name("unknown", 2, true)).toBe("Work");
    expect(name("unknown", 2)).toBe("SIM 2");
    expect(name(null, 2)).toBeUndefined();
    expect(name(null, null, true)).toBeUndefined();
  });
});

describe("usualLine", () => {
  it("is the last one used while it is in the phone, else the first", () => {
    const inPhone = linesInPhone(lines);
    const usual = (simId: string | null, slot: 1 | 2 | null) =>
      usualLine(inPhone, { simId, sim: slot })?.id;
    expect(inPhone.map(({ id }) => id)).toEqual(["first", "second"]);
    expect(usual("second", 1)).toBe("second");
    expect(usual("gone", 2)).toBe("first");
    expect(usual(null, 2)).toBe("second");
    expect(usual(null, null)).toBe("first");
    expect(usualLine([], { simId: "first", sim: 1 })).toBeUndefined();
  });
});
