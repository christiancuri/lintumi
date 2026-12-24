import { describe, expect, it } from "vitest";

import {
  DecryptionError,
  commandKind,
  createBundle,
  createDeviceKeyPair,
  envelopeEpoch,
  envelopeSchema,
  fromBase64url,
  openEnvelope,
  openRotatedBundle,
  openWrappedBundle,
  pairContext,
  parsePairingLink,
  publicKeySchema,
  randomBytes,
  rotateBundle,
  rotateContext,
  sealEnvelope,
  toBase64url,
  wrapBundle,
  wrappedSchema,
} from "../index.ts";

describe("base64url", () => {
  it("round-trips every length, and large inputs", () => {
    for (const length of [0, 1, 2, 3, 4, 31, 100_000]) {
      const bytes = randomBytes(Math.min(length, 65_536));
      expect(fromBase64url(toBase64url(bytes))).toEqual(bytes);
    }
  });

  it.each(["a", "a+b/", "ab==", "a b"])("rejects %j", (text) => {
    expect(() => fromBase64url(text)).toThrow("Invalid base64url");
  });
});

describe("envelope", () => {
  it("opens only as the same kind and id", async () => {
    const bundle = createBundle();
    const kind = commandKind("send", 1000);
    const envelope = await sealEnvelope(bundle, kind, "a", "hi");
    expect(envelopeSchema.safeParse(envelope).success).toBe(true);
    expect(await openEnvelope(bundle, kind, "a", envelope)).toBe("hi");
    for (const [otherKind, id] of [
      [kind, "b"],
      [commandKind("send", 1001), "a"],
      [commandKind("delete", 1000), "a"],
      ["message", "a"],
    ] as const) {
      await expect(
        openEnvelope(bundle, otherKind, id, envelope),
      ).rejects.toThrow(DecryptionError);
    }
  });

  it("stays readable after a rotation, but not for the old bundle", async () => {
    const old = createBundle();
    const next = rotateBundle(old);
    const before = await sealEnvelope(old, "message", "a", "before");
    const after = await sealEnvelope(next, "message", "a", "after");
    expect(envelopeEpoch(after)).toBe(2);
    expect(await openEnvelope(next, "message", "a", before)).toBe("before");
    await expect(openEnvelope(old, "message", "a", after)).rejects.toThrow(
      DecryptionError,
    );
  });

  it.each(["", "v1.1", "v2.1.AAAAAAAAAAAAAAAA.AAAAAAAAAAAAAAAAAAAAAA"])(
    "rejects %j",
    async (text) => {
      await expect(
        openEnvelope(createBundle(), "message", "a", text),
      ).rejects.toThrow(DecryptionError);
    },
  );
});

describe("wrapped bundle", () => {
  it("opens only with the right key, secret and pairing", async () => {
    const bundle = createBundle();
    const device = await createDeviceKeyPair();
    const secret = randomBytes(32);
    const wrapped = await wrapBundle(
      bundle,
      device.publicKey,
      pairContext("p1", secret),
    );
    expect(publicKeySchema.safeParse(wrapped.publicKey).success).toBe(true);
    expect(wrappedSchema.safeParse(wrapped.wrapped).success).toBe(true);
    expect(
      await openWrappedBundle(device, wrapped, pairContext("p1", secret)),
    ).toEqual(bundle);

    await expect(
      openWrappedBundle(device, wrapped, pairContext("p1", randomBytes(32))),
    ).rejects.toThrow(DecryptionError);
    await expect(
      openWrappedBundle(device, wrapped, pairContext("p2", secret)),
    ).rejects.toThrow(DecryptionError);
    await expect(
      openWrappedBundle(
        await createDeviceKeyPair(),
        wrapped,
        pairContext("p1", secret),
      ),
    ).rejects.toThrow(DecryptionError);
  });

  it("refuses a rotation whose epoch is not the one inside", async () => {
    const device = await createDeviceKeyPair();
    const wrapped = await wrapBundle(
      createBundle(),
      device.publicKey,
      rotateContext("d", 2),
    );
    await expect(
      openRotatedBundle(device, "d", { epoch: 2, ...wrapped }),
    ).rejects.toThrow(DecryptionError);
  });
});

describe("pairing link", () => {
  it.each(["", "https://example.com", "lintumi://link?id=abc&k=x&s=y"])(
    "rejects %j",
    (text) => {
      expect(parsePairingLink(text)).toBeNull();
    },
  );
});
