import { describe, expect, it } from "vitest";

import vectors from "../../vectors/crypto.json" with { type: "json" };
import {
  buildPairingLink,
  conversationIdText,
  contactIdText,
  simIdText,
  accountBundleSchema,
  envelopeAad,
  fromBase64url,
  hkdfSha256,
  messageIdText,
  openAttachment,
  openEnvelope,
  openRotatedBundle,
  openWrappedBundle,
  pairContext,
  parsePairingLink,
  recordId,
  rotateContext,
  sealAttachment,
  sealEnvelope,
  toBase64url,
  wrapBundle,
} from "../index.ts";
import type { AccountBundle, DeviceKeyPair, EnvelopeKind } from "../index.ts";

const bundle = accountBundleSchema.parse(vectors.bundle);
const at = (epoch: number): AccountBundle => ({ ...bundle, epoch });

async function keyPair(
  privateKey: string,
  publicKey: string,
): Promise<DeviceKeyPair> {
  const point = fromBase64url(publicKey);
  return {
    publicKey,
    privateKey: await crypto.subtle.importKey(
      "jwk",
      {
        kty: "EC",
        crv: "P-256",
        d: privateKey,
        x: toBase64url(point.slice(1, 33)),
        y: toBase64url(point.slice(33)),
      },
      { name: "ECDH", namedCurve: "P-256" },
      false,
      ["deriveBits"],
    ),
  };
}

function idText(testCase: (typeof vectors.ids.cases)[number]): string {
  switch (testCase.kind) {
    case "conversation":
      return conversationIdText(testCase.addresses ?? []);
    case "message":
      return messageIdText(
        testCase.installId ?? "",
        testCase.provider === "mms" ? "mms" : "sms",
        testCase.rowId ?? "",
      );
    case "sim":
      return simIdText(testCase.installId ?? "", testCase.subscriptionId ?? "");
    default:
      return contactIdText(testCase.address ?? "");
  }
}

describe("crypto vectors", () => {
  it.each(vectors.hkdf)("HKDF: $name", async ({ ikm, salt, info, okm }) => {
    const key = await hkdfSha256(fromBase64url(ikm), fromBase64url(salt), info);
    expect(toBase64url(key)).toBe(okm);
  });

  it.each(vectors.envelopes)("envelope: $name", async (vector) => {
    const kind = vector.kind as EnvelopeKind;
    expect(envelopeAad(kind, vector.id)).toBe(vector.aad);
    expect(
      await sealEnvelope(
        at(vector.epoch),
        kind,
        vector.id,
        vector.plaintext,
        fromBase64url(vector.nonce),
      ),
    ).toBe(vector.envelope);
    expect(await openEnvelope(bundle, kind, vector.id, vector.envelope)).toBe(
      vector.plaintext,
    );
  });

  it.each(vectors.attachments)("attachment $id", async (vector) => {
    const sealed = await sealAttachment(
      at(vector.epoch),
      vector.id,
      fromBase64url(vector.plaintext),
      fromBase64url(vector.nonce),
    );
    expect(toBase64url(sealed.bytes)).toBe(vector.body);
    const opened = await openAttachment(bundle, vector.id, sealed);
    expect(toBase64url(opened)).toBe(vector.plaintext);
  });

  it.each(vectors.ids.cases)("id of $text", async (testCase) => {
    expect(idText(testCase)).toBe(testCase.text);
    expect(await recordId(vectors.ids.convKey, testCase.text)).toBe(
      testCase.id,
    );
  });

  it("pairing link and wrap", async () => {
    const v = vectors.pairing;
    const link = parsePairingLink(v.link);
    expect(link).toEqual({
      pairingId: v.pairingId,
      publicKey: v.devicePublicKey,
      secret: fromBase64url(v.secret),
    });
    expect(link && buildPairingLink(link)).toBe(v.link);

    const context = pairContext(v.pairingId, fromBase64url(v.secret));
    expect(context.info).toBe(v.info);
    const wrapped = await wrapBundle(
      accountBundleSchema.parse(JSON.parse(v.bundleJson)),
      v.devicePublicKey,
      context,
      {
        ephemeral: await keyPair(v.phonePrivateKey, v.phonePublicKey),
        nonce: fromBase64url(v.nonce),
      },
    );
    expect(wrapped).toEqual({
      publicKey: v.phonePublicKey,
      wrapped: v.wrapped,
    });

    const device = await keyPair(v.devicePrivateKey, v.devicePublicKey);
    expect(await openWrappedBundle(device, wrapped, context)).toEqual(
      JSON.parse(v.bundleJson),
    );
  });

  it("rotation wrap", async () => {
    const v = vectors.rotation;
    const context = rotateContext(v.deviceId, v.epoch);
    expect(context.info).toBe(v.info);
    const wrapped = await wrapBundle(bundle, v.devicePublicKey, context, {
      ephemeral: await keyPair(v.phonePrivateKey, v.phonePublicKey),
      nonce: fromBase64url(v.nonce),
    });
    expect(wrapped).toEqual({
      publicKey: v.phonePublicKey,
      wrapped: v.wrapped,
    });

    const device = await keyPair(v.devicePrivateKey, v.devicePublicKey);
    expect(
      await openRotatedBundle(device, v.deviceId, {
        epoch: v.epoch,
        ...wrapped,
      }),
    ).toEqual(JSON.parse(v.bundleJson));
  });
});
