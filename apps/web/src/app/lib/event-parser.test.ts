import { describe, expect, it } from "vitest";

import { EventParser } from "./event-parser.ts";

describe("EventParser", () => {
  it("joins events that arrive in pieces and skips pings", () => {
    const parser = new EventParser();
    expect(parser.push('event: phone\ndata: {"online"')).toEqual([]);
    expect(parser.push(":true}\n\n: ping\n\nevent: cha")).toEqual([
      { event: "phone", data: '{"online":true}' },
    ]);
    expect(parser.push('nge\ndata: {"seq":4}\n\n')).toEqual([
      { event: "change", data: '{"seq":4}' },
    ]);
  });
});
