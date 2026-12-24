import { SignJWT, createLocalJWKSet, exportJWK, generateKeyPair } from "jose";
import { afterAll, afterEach, beforeAll, describe, expect, it } from "vitest";

import { sessionSchema } from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import { Env } from "../src/infra/env.ts";
import { GoogleService } from "../src/modules/auth/google.service.ts";
import { googleKeys } from "../src/modules/auth/google.ts";
import {
  PASSWORD,
  TestApi,
  errorOf,
  newAddress,
  phoneInput,
} from "./harness.ts";

const pair = await generateKeyPair("RS256");
const clientIds = Env.GOOGLE_CLIENT_IDS;

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
  const key = { ...(await exportJWK(pair.publicKey)), kid: "k", alg: "RS256" };
  GoogleService.use(createLocalJWKSet({ keys: [key] }));
});
afterEach(() => {
  Env.GOOGLE_CLIENT_IDS = clientIds;
  Env.REGISTRATION_OPEN = true;
});
afterAll(async () => {
  GoogleService.use(googleKeys);
  await api.stop();
});

/** A token as Google makes it, for one person. */
const idToken = (sub: string, email = `${sub}@example.com`, ageMs = 0) => {
  const iat = Math.floor((Date.now() - ageMs) / 1000);
  return new SignJWT({ email, email_verified: true })
    .setProtectedHeader({ alg: "RS256", kid: "k" })
    .setIssuer("https://accounts.google.com")
    .setAudience("web.test")
    .setSubject(sub)
    .setIssuedAt(iat)
    .setExpirationTime(iat + 3600)
    .sign(pair.privateKey);
};

const google = (token: string, device = phoneInput(), ip = newAddress()) =>
  api.call("POST", "/auth/google", { ip, body: { idToken: token, device } });

const signIn = async (sub: string, email?: string) =>
  sessionSchema.parse((await google(await idToken(sub, email))).body);

const usersWith = (email: string) =>
  Db.data().users.countDocuments({ email: email.toLowerCase() });

const remove = (as: Session, body: object) =>
  api.call("DELETE", "/me", { as, body });

describe("signing in", () => {
  it("creates the account once, then finds it by Google's id", async () => {
    const first = await signIn("ana", "Ana@Example.com");
    expect(first.user.email).toBe("ana@example.com");
    expect(first.device).toMatchObject({ kind: "android", current: true });
    expect((await api.call("GET", "/me", { as: first })).status).toBe(200);

    // Another phone, after the email changed at Google.
    const second = await signIn("ana", "ana.new@example.com");
    expect(second.user).toEqual(first.user);
    expect(errorOf(await api.call("GET", "/me", { as: first }))).toEqual([
      401,
      "session_revoked",
    ]);
  });

  it("creates one account when two requests race", async () => {
    const device = phoneInput();
    const token = await idToken("racer");
    const answers = await Promise.all(
      [1, 2, 3].map(() => google(token, device)),
    );
    const users = answers.map(
      (answer) => sessionSchema.parse(answer.body).user,
    );
    expect(new Set(users.map((user) => user.id)).size).toBe(1);
    expect(await usersWith("racer@example.com")).toBe(1);
  });

  it("refuses a bad token, a browser and a server without client ids", async () => {
    expect(errorOf(await google("garbage"))).toEqual([
      401,
      "invalid_google_token",
    ]);
    const token = await idToken("web");
    expect(
      errorOf(await google(token, { ...phoneInput(), kind: "web" })),
    ).toEqual([400, "invalid_request"]);
    Env.GOOGLE_CLIENT_IDS = [];
    expect(errorOf(await google(token))).toEqual([403, "google_disabled"]);
    Env.GOOGLE_CLIENT_IDS = ["another-app"];
    expect(errorOf(await google(token))).toEqual([401, "invalid_google_token"]);
  });

  it("creates nothing while registration is closed", async () => {
    const known = await signIn("early");
    Env.REGISTRATION_OPEN = false;
    expect(errorOf(await google(await idToken("late")))).toEqual([
      403,
      "registration_closed",
    ]);
    expect((await signIn("early")).user).toEqual(known.user);
  });

  it("shares the limit per address with the password", async () => {
    const ip = newAddress();
    for (let i = 0; i < 50; i++) {
      expect((await google("garbage", phoneInput(), ip)).status).toBe(401);
    }
    expect(errorOf(await google("garbage", phoneInput(), ip))).toEqual([
      429,
      "rate_limited",
    ]);
    const login = await api.call("POST", "/auth/login", {
      ip,
      body: { email: "a@example.com", password: "x", device: phoneInput() },
    });
    expect(errorOf(login)).toEqual([429, "rate_limited"]);
  });
});

describe("two accounts with one email", () => {
  it("never opens or changes an account that has a password", async () => {
    const owner = await api.register("victim@example.com");
    const before = await Db.data().users.findOne({ _id: owner.user.id });
    const answer = await google(await idToken("other", "Victim@example.com"));
    expect(errorOf(answer)).toEqual([409, "use_password"]);
    expect((await api.call("GET", "/me", { as: owner })).status).toBe(200);
    expect(await Db.data().users.findOne({ _id: owner.user.id })).toEqual({
      ...before,
      rev: expect.any(Number) as number,
    });
    expect(before).not.toHaveProperty("googleSub");
  });

  it("never puts a password on an account of Google", async () => {
    const owner = await signIn("googler");
    const { email } = owner.user;
    const body = { email, password: PASSWORD, device: phoneInput() };
    expect(errorOf(await api.call("POST", "/auth/register", { body }))).toEqual(
      [409, "email_taken"],
    );
    // Says no more than for an email that nobody has.
    expect(errorOf(await api.call("POST", "/auth/login", { body }))).toEqual([
      401,
      "invalid_credentials",
    ]);
    expect((await api.call("GET", "/me", { as: owner })).status).toBe(200);
  });

  it("keeps two Google users apart when an email changed hands", async () => {
    const first = await signIn("first", "shared@example.com");
    const answer = await google(await idToken("second", "shared@example.com"));
    expect(errorOf(answer)).toEqual([409, "email_taken"]);
    expect((await api.call("GET", "/me", { as: first })).status).toBe(200);
  });

  it("lets one of a password and a Google sign-in win a race", async () => {
    const email = "tie@example.com";
    const token = await idToken("tie", email);
    const answers = await Promise.all([
      google(token),
      api.call("POST", "/auth/register", {
        body: { email, password: PASSWORD, device: phoneInput() },
      }),
    ]);
    const lost = answers.filter((answer) => answer.status === 409);
    expect(lost).toHaveLength(1);
    expect(await usersWith(email)).toBe(1);
  });
});

describe("deleting an account of Google", () => {
  it("takes a fresh token of the same person", async () => {
    const session = await signIn("leaver");
    const refused = [403, "invalid_google_token"];
    const proof = async (sub: string, ageMs = 0) =>
      remove(session, { googleIdToken: await idToken(sub, undefined, ageMs) });
    expect(errorOf(await remove(session, { password: PASSWORD }))).toEqual([
      403,
      "invalid_password",
    ]);
    expect(errorOf(await proof("someone-else"))).toEqual(refused);
    expect(errorOf(await proof("leaver", 6 * 60_000))).toEqual(refused);
    expect((await proof("leaver")).status).toBe(204);
    expect(await usersWith("leaver@example.com")).toBe(0);
    // Coming back starts a new account.
    expect((await signIn("leaver")).user.id).not.toBe(session.user.id);
  });

  it("does not take a Google token for an account with a password", async () => {
    const session = await api.register("keeper@example.com");
    const answer = await remove(session, {
      googleIdToken: await idToken("keeper", "keeper@example.com"),
    });
    expect(errorOf(answer)).toEqual([403, "invalid_google_token"]);
  });
});
