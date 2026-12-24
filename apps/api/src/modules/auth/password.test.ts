import { describe, expect, it } from "vitest";

import { hashPassword, verifyDummy, verifyPassword } from "./password.ts";

const pepper = "a-pepper-for-unit-tests-only-000";

describe("password", () => {
  it("uses argon2id with a salt per hash", async () => {
    const [first, second] = await Promise.all([
      hashPassword("correct horse", pepper),
      hashPassword("correct horse", pepper),
    ]);
    expect(first).toMatch(/^v1\$\$argon2id\$/);
    expect(first).not.toBe(second);
  });

  it("needs the same password and the same pepper", async () => {
    const stored = await hashPassword("correct horse", pepper);
    expect(await verifyPassword(stored, "correct horse", pepper)).toBe(true);
    expect(await verifyPassword(stored, "wrong horse", pepper)).toBe(false);
    expect(await verifyPassword(stored, "correct horse", `${pepper}x`)).toBe(
      false,
    );
  });

  it("answers false for unknown versions and malformed hashes", async () => {
    expect(await verifyPassword("v2$whatever", "x", pepper)).toBe(false);
    expect(await verifyPassword("v1$not-a-hash", "x", pepper)).toBe(false);
    await expect(verifyDummy("x", pepper)).resolves.toBeUndefined();
  });
});
