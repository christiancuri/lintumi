import { describe, expect, it } from "vitest";

import { canMoveCommand, commandStateSchema } from "./commands.ts";

describe("canMoveCommand", () => {
  it("moves a text forward only", () => {
    expect(canMoveCommand("send", "queued", "accepted")).toBe(true);
    expect(canMoveCommand("send", "accepted", "sent")).toBe(true);
    expect(canMoveCommand("send", "sent", "delivered")).toBe(true);
    expect(canMoveCommand("send", "accepted", "uncertain")).toBe(true);
    expect(canMoveCommand("send", "sent", "failed")).toBe(true);
    expect(canMoveCommand("send", "sent", "accepted")).toBe(false);
    expect(canMoveCommand("send", "sent", "uncertain")).toBe(false);
  });

  it.each(["delivered", "failed", "expired", "uncertain"] as const)(
    "never leaves %s",
    (from) => {
      for (const to of commandStateSchema.options) {
        expect(canMoveCommand("send", from, to)).toBe(false);
      }
    },
  );

  it("ends mark_read and delete in sent", () => {
    expect(canMoveCommand("mark_read", "accepted", "sent")).toBe(true);
    expect(canMoveCommand("delete", "accepted", "delivered")).toBe(false);
    expect(canMoveCommand("delete", "sent", "failed")).toBe(false);
  });
});
