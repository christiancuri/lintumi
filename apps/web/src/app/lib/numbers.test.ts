import { describe, expect, it } from "vitest";

import {
  canReplyTo,
  formatAddress,
  isPhoneNumber,
  learnCountry,
  normalizeAddress,
} from "./numbers.ts";

describe("numbers", () => {
  it("keeps short codes and names, and lower-cases names", () => {
    expect(normalizeAddress(" AuroraBank ")).toBe("aurorabank");
    expect(normalizeAddress("5550")).toBe("5550");
    expect(formatAddress("5550")).toBe("5550");
  });

  it("reads local numbers as the inbox's country", () => {
    learnCountry(["+551155500118", "+551155500103", "+12025550123"]);
    expect(normalizeAddress("(11) 5550-0142")).toBe("+551155500142");
    expect(normalizeAddress("+55 11 5550-0142")).toBe("+551155500142");
    expect(formatAddress("+551155500142")).toBe("+55 11 5550-0142");
    expect(formatAddress("+12025550123")).toBe("+1 202 555-0123");
    expect(formatAddress("+442079460958")).toBe("+44 20 7946 0958");
  });

  it("knows what can be answered and dialled", () => {
    expect(canReplyTo("5550")).toBe(true);
    expect(canReplyTo("AURORA")).toBe(false);
    expect(isPhoneNumber("+55 (11) 5550-0142")).toBe(true);
    expect(isPhoneNumber("Marina")).toBe(false);
  });
});
