import { beforeEach, describe, expect, it, vi } from "vitest";

import {
  createBundle,
  createDeviceKeyPair,
  rotateBundle,
  rotateContext,
  wrapBundle,
} from "@lintumi/common";
import type { AccountBundle, DeviceKeyPair } from "@lintumi/common";

import { continues, fetchBundle } from "./keys.ts";

const DEVICE_ID = "device";
const mocks = vi.hoisted(() => ({
  saved: vi.fn<(bundle: AccountBundle) => Promise<void>>(),
  device: vi.fn<() => Promise<DeviceKeyPair>>(),
  answer: vi.fn<() => Promise<Response>>(),
}));
vi.mock("./vault.ts", () => ({
  loadSession: async () => ({ device: { id: "device" } }),
  deviceKey: mocks.device,
  saveBundle: mocks.saved,
}));
vi.mock("./session.ts", () => ({ authorized: mocks.answer }));

const old = createBundle();
const next = rotateBundle(old);
const stranger = createBundle();

describe("continues", () => {
  it("accepts the phone's rotations, one or several at once", () => {
    expect(continues(old, next)).toBe(true);
    expect(continues(old, rotateBundle(next))).toBe(true);
  });
});

describe("fetchBundle", () => {
  beforeEach(() => mocks.saved.mockReset());

  /** What the server can do: wrap anything for this browser's public key. */
  async function serve(bundle: AccountBundle, epoch = bundle.epoch) {
    const device = await createDeviceKeyPair();
    const context = rotateContext(DEVICE_ID, epoch);
    const wrapped = await wrapBundle(bundle, device.publicKey, context);
    mocks.device.mockResolvedValue(device);
    mocks.answer.mockResolvedValue(Response.json({ epoch, ...wrapped }));
  }

  it("takes and stores the phone's new bundle", async () => {
    await serve(next);
    expect(await fetchBundle(old)).toEqual(next);
    expect(mocks.saved).toHaveBeenCalledWith(next);
  });

  it.each<[string, AccountBundle, number?]>([
    ["made by somebody else", rotateBundle(stranger)],
    ["with another convKey", { ...next, convKey: stranger.convKey }],
    [
      "with an old key changed",
      {
        ...next,
        keys: { ...next.keys, "1": stranger.keys["1"] ?? "" },
      },
    ],
    ["without an old key", { ...next, keys: { "2": next.keys["2"] ?? "" } }],
    ["of an epoch that is not higher", old, 2],
  ])("refuses a bundle %s", async (_name, forged, epoch) => {
    await serve(forged, epoch);
    expect(await fetchBundle(old)).toBeNull();
    expect(mocks.saved).not.toHaveBeenCalled();
  });
});
