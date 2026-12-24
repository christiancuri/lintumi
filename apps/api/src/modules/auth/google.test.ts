import { SignJWT, createLocalJWKSet, exportJWK, generateKeyPair } from "jose";
import type { JWTPayload, JWTVerifyGetKey } from "jose";
import { describe, expect, it } from "vitest";

import { verifyGoogleIdToken } from "./google.ts";

const google = await generateKeyPair("RS256");
const stranger = await generateKeyPair("RS256");
const keys = createLocalJWKSet({
  keys: [{ ...(await exportJWK(google.publicKey)), kid: "k", alg: "RS256" }],
});
const now = Math.floor(Date.now() / 1000);

const token = (claims: JWTPayload = {}, key = google.privateKey) =>
  new SignJWT({
    iss: "https://accounts.google.com",
    aud: "web",
    sub: "123",
    email: "Ana@Example.com",
    email_verified: true,
    iat: now,
    exp: now + 3600,
    ...claims,
  })
    .setProtectedHeader({ alg: "RS256", kid: "k" })
    .sign(key);

const verify = (idToken: string, source: JWTVerifyGetKey = keys) =>
  verifyGoogleIdToken(idToken, ["web", "other"], source);

describe("verifyGoogleIdToken", () => {
  it("says who it is", async () => {
    const identity = {
      sub: "123",
      email: "ana@example.com",
      issuedAt: now * 1000,
    };
    expect(await verify(await token())).toEqual(identity);
    expect(
      await verify(await token({ iss: "accounts.google.com", aud: "other" })),
    ).toEqual(identity);
  });

  it.each<[string, JWTPayload]>([
    ["another app", { aud: "evil" }],
    ["another issuer", { iss: "https://evil.example" }],
    ["an expired token", { exp: now - 60 }],
    ["a token that never expires", { exp: undefined }],
    ["an unverified email", { email_verified: false }],
    ["an email verified in words", { email_verified: "true" }],
    ["no email", { email: undefined }],
    ["no sub", { sub: undefined }],
  ])("refuses %s", async (_name, claims) => {
    expect(await verify(await token(claims))).toBeNull();
  });

  it("refuses other keys, other algorithms and garbage", async () => {
    expect(await verify(await token({}, stranger.privateKey))).toBeNull();
    const [, payload] = (await token()).split(".");
    const header = Buffer.from('{"alg":"none"}').toString("base64url");
    expect(await verify(`${header}.${payload}.`)).toBeNull();
    const symmetric = await new SignJWT({ sub: "123" })
      .setProtectedHeader({ alg: "HS256", kid: "k" })
      .sign(new Uint8Array(32));
    expect(await verify(symmetric)).toBeNull();
    expect(await verify("garbage")).toBeNull();
  });

  it("does not blame the token when Google's keys cannot be read", async () => {
    const down = async () => {
      throw new TypeError("fetch failed");
    };
    await expect(verify(await token(), down)).rejects.toThrow("fetch failed");
  });
});
