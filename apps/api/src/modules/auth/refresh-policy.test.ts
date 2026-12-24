import { describe, expect, it } from "vitest";

import { judgeRefresh } from "./refresh-policy.ts";

const judge = (
  age: number | null,
  { replaced = false, successorUnused = false } = {},
) =>
  judgeRefresh(
    {
      rotatedAt: age === null ? null : 100_000 - age,
      replaced,
      successorUnused,
    },
    100_000,
  );

describe("judgeRefresh", () => {
  it("rotates a token that was never used", () => {
    expect(judge(null)).toBe("rotate");
  });

  it("forgives an old token for 30 seconds once its successor is in use", () => {
    expect(judge(0)).toBe("concurrent");
    expect(judge(30_000)).toBe("concurrent");
    expect(judge(30_001)).toBe("reused");
  });

  it("rotates an old token again when its successor was never used", () => {
    const lost = { successorUnused: true };
    expect(judge(10_000, lost)).toBe("concurrent");
    expect(judge(10_001, lost)).toBe("rotate");
    expect(judge(50 * 24 * 3_600_000, lost)).toBe("rotate");
  });

  it("never accepts a replaced token", () => {
    expect(judge(null, { replaced: true })).toBe("reused");
  });
});
