import { expect, it } from "vitest";

import { describeError } from "./logger.ts";

it("logs what an error is and where, never what it says", () => {
  const error = Object.assign(new Error("dup key: ana@example.com\n second"), {
    code: 11000,
  });
  const described = describeError(error);
  expect(described).toMatchObject({ type: "Error", code: 11000 });
  expect(described.frames).not.toHaveLength(0);
  expect(JSON.stringify(described)).not.toContain("ana@example.com");
});
