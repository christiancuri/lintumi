import { describe, expect, it } from "vitest";

import { initialsOf, toneOf } from "./avatar.ts";

describe("avatar", () => {
  it.each([
    ["Marina Sales", "MS"],
    ["Dad", "DA"],
    ["Clínica do Horizonte", "CH"],
    ["+55 11 5550-0142", null],
  ])("letters of %s", (title, letters) => {
    expect(initialsOf(title)).toBe(letters);
  });

  it("keeps companies and unknown numbers grey", () => {
    expect(toneOf("Correio Express", false)).toBe("grey");
    expect(toneOf("+55 11 5550-0142", true)).toBe("grey");
    expect(toneOf("Marina Sales", true)).not.toBe("grey");
  });
});
