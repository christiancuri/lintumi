import { afterAll, beforeAll, describe, expect, it } from "vitest";

import { sessionSchema } from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import { hashOpaqueToken } from "../src/infra/tokens.ts";
import { AccountService } from "../src/modules/auth/account.service.ts";
import {
  PASSWORD,
  TestApi,
  commandInput,
  errorOf,
  fakeEnvelope,
  messageInput,
  newAddress,
  phoneInput,
} from "./harness.ts";

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
});
afterAll(async () => {
  await api.stop();
});

const refresh = (session: Session) =>
  api.call("POST", "/auth/refresh", {
    body: { refreshToken: session.refreshToken },
  });

/** Moves the rotation of a token into the past. */
async function rotatedAgo(session: Session, ms: number) {
  await Db.data().refreshTokens.updateOne(
    { _id: hashOpaqueToken(session.refreshToken) },
    { $set: { rotatedAt: Date.now() - ms } },
  );
}

describe("accounts", () => {
  it("registers once per email, whatever its case", async () => {
    const session = await api.register("Ana@Example.com ");
    expect(session.user.email).toBe("ana@example.com");
    expect(session.device).toMatchObject({ kind: "android", current: true });
    const again = await api.call("POST", "/auth/register", {
      body: {
        email: "ana@example.com",
        password: PASSWORD,
        device: phoneInput(),
      },
    });
    expect(errorOf(again)).toEqual([409, "email_taken"]);
  });

  it("registers one account when two requests race", async () => {
    const body = {
      email: "race@example.com",
      password: PASSWORD,
      device: phoneInput(),
    };
    const answers = await Promise.all(
      [1, 2, 3].map(() => api.call("POST", "/auth/register", { body })),
    );
    expect(
      answers.map((answer) => answer.status).toSorted((a, b) => a - b),
    ).toEqual([201, 409, 409]);
  });

  it("only lets a phone register or sign in", async () => {
    for (const path of ["/auth/register", "/auth/login"]) {
      const answer = await api.call("POST", path, {
        body: {
          email: "web@example.com",
          password: PASSWORD,
          device: { ...phoneInput(), kind: "web" },
        },
      });
      expect(errorOf(answer)).toEqual([400, "invalid_request"]);
    }
  });

  it("answers the same for a wrong password and an unknown email", async () => {
    const { user } = await api.register();
    for (const email of [user.email, "nobody@example.com"]) {
      const answer = await api.call("POST", "/auth/login", {
        body: { email, password: "wrong password", device: phoneInput() },
      });
      expect(errorOf(answer)).toEqual([401, "invalid_credentials"]);
    }
  });

  it("limits password guesses", async () => {
    const ip = newAddress();
    const guess = () =>
      api.call("POST", "/auth/login", {
        ip,
        body: {
          email: "limit@example.com",
          password: "guess",
          device: phoneInput(),
        },
      });
    for (let i = 0; i < 10; i++) expect((await guess()).status).toBe(401);
    const limited = await guess();
    expect(errorOf(limited)).toEqual([429, "rate_limited"]);
    expect(limited.headers).toHaveProperty("retry-after");
  });

  it("keeps one phone: another one signs the first out", async () => {
    const first = await api.register();
    const web = await api.link(first);
    const login = await api.call("POST", "/auth/login", {
      body: {
        email: first.user.email,
        password: PASSWORD,
        device: phoneInput(),
      },
    });
    const second = sessionSchema.parse(login.body);
    expect(second.device.id).not.toBe(first.device.id);
    expect(errorOf(await api.call("GET", "/me", { as: first }))).toEqual([
      401,
      "session_revoked",
    ]);
    expect(errorOf(await refresh(first))).toEqual([
      401,
      "invalid_refresh_token",
    ]);
    expect((await api.call("GET", "/me", { as: web })).status).toBe(200);
  });

  it("keeps the device id when the same installation signs in", async () => {
    const device = phoneInput();
    const email = "same-install@example.com";
    const sign = async (path: string) => {
      const body = { email, password: PASSWORD, device };
      return sessionSchema.parse((await api.call("POST", path, { body })).body);
    };
    const first = await sign("/auth/register");
    const second = await sign("/auth/login");
    expect(second.device.id).toBe(first.device.id);
  });

  it("logs out for good", async () => {
    const session = await api.register();
    const answer = await api.call("POST", "/auth/logout", { as: session });
    expect(answer.status).toBe(204);
    expect((await api.call("GET", "/me", { as: session })).status).toBe(401);
    expect((await refresh(session)).status).toBe(401);
  });

  it("refuses a missing, broken or foreign token", async () => {
    expect(errorOf(await api.call("GET", "/me"))).toEqual([
      401,
      "unauthorized",
    ]);
    const session = await api.register();
    const forged = { ...session, accessToken: `${session.accessToken}x` };
    expect(errorOf(await api.call("GET", "/me", { as: forged }))).toEqual([
      401,
      "unauthorized",
    ]);
  });
});

describe("refresh", () => {
  it("rotates the token and keeps the device", async () => {
    const session = await api.register();
    const next = sessionSchema.parse((await refresh(session)).body);
    expect(next.refreshToken).not.toBe(session.refreshToken);
    expect(next.device.id).toBe(session.device.id);
    expect((await api.call("GET", "/me", { as: next })).status).toBe(200);
  });

  it("lets one of several concurrent requests win, and revokes nothing", async () => {
    const session = await api.register();
    const answers = await Promise.all([1, 2, 3, 4].map(() => refresh(session)));
    const won = answers.filter((answer) => answer.status === 200);
    const lost = answers.filter((answer) => answer.status !== 200);
    expect(won).toHaveLength(1);
    for (const answer of lost) {
      expect(errorOf(answer)).toEqual([409, "refresh_conflict"]);
    }
    const winner = sessionSchema.parse(won[0]?.body);
    expect((await refresh(winner)).status).toBe(200);
  });

  it("revokes the device when an old token comes back", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const next = sessionSchema.parse((await refresh(web)).body);
    await api.call("GET", "/me", { as: next });
    await rotatedAgo(web, 31_000);

    expect(errorOf(await refresh(web))).toEqual([401, "invalid_refresh_token"]);
    expect((await refresh(next)).status).toBe(401);
    expect((await api.call("GET", "/me", { as: next })).status).toBe(401);
    // Only that device.
    expect((await api.call("GET", "/me", { as: phone })).status).toBe(200);
  });

  it("survives lost answers, however many", async () => {
    const session = await api.register();
    const lost: Session[] = [];
    for (let i = 0; i < 3; i++) {
      lost.push(sessionSchema.parse((await refresh(session)).body));
      // Too soon to tell it from a second tab.
      expect(errorOf(await refresh(session))).toEqual([
        409,
        "refresh_conflict",
      ]);
      await rotatedAgo(session, 11_000);
    }
    const arrived = sessionSchema.parse((await refresh(session)).body);
    expect(arrived.device.id).toBe(session.device.id);
    expect((await api.call("GET", "/me", { as: arrived })).status).toBe(200);
    expect((await refresh(arrived)).status).toBe(200);

    // A lost one that turns up after all is in someone else's hands.
    expect(errorOf(await refresh(lost[0] ?? session))).toEqual([
      401,
      "invalid_refresh_token",
    ]);
    expect((await refresh(arrived)).status).toBe(401);
  });

  it("gives one new session when retries after a lost answer race", async () => {
    const session = await api.register();
    await refresh(session);
    await rotatedAgo(session, 11_000);
    const answers = await Promise.all([1, 2, 3].map(() => refresh(session)));
    expect(
      answers.map((answer) => answer.status).toSorted((a, b) => a - b),
    ).toEqual([200, 409, 409]);
  });

  it("counts a refresh of the new session as using it", async () => {
    const session = await api.register();
    const next = sessionSchema.parse((await refresh(session)).body);
    await refresh(next);
    await rotatedAgo(session, 31_000);
    expect((await refresh(session)).status).toBe(401);
    expect(
      await Db.data().devices.findOne({ _id: session.device.id }),
    ).toBeNull();
  });

  it("does not count requests with the previous access token", async () => {
    const session = await api.register();
    await refresh(session);
    await api.call("GET", "/me", { as: session });
    await rotatedAgo(session, 3_600_000);
    expect((await refresh(session)).status).toBe(200);
  });
});

describe("account deletion", () => {
  it("needs the phone and the password", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const remove = (as: Session, password: string) =>
      api.call("DELETE", "/me", { as, body: { password } });
    expect(errorOf(await remove(web, PASSWORD))).toEqual([403, "forbidden"]);
    expect(errorOf(await remove(phone, "wrong"))).toEqual([
      403,
      "invalid_password",
    ]);
  });

  it("leaves nothing behind", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    await api.call("PUT", "/sync/messages", {
      as: phone,
      body: { messages: [messageInput("m1")], deleted: [] },
    });
    await api.call("PUT", "/sync/contacts", {
      as: phone,
      body: { contacts: [], deleted: [] },
    });
    await api.call("PUT", "/sync/sims", {
      as: phone,
      body: { sims: [{ id: "s1", payload: fakeEnvelope() }], deleted: [] },
    });
    await api.call("POST", "/commands", { as: web, body: commandInput() });
    await api.call("POST", "/attachments/a1", {
      as: phone,
      headers: {
        "content-type": "application/octet-stream",
        "x-lintumi-epoch": "1",
      },
      body: Buffer.alloc(100),
    });

    const answer = await api.call("DELETE", "/me", {
      as: phone,
      body: { password: PASSWORD },
    });
    expect(answer.status).toBe(204);
    const userId = phone.user.id;
    const c = Db.data();
    expect(await c.users.countDocuments({ _id: userId })).toBe(0);
    for (const collection of [
      c.devices,
      c.refreshTokens,
      c.pairings,
      c.messages,
      c.contacts,
      c.sims,
      c.commands,
      c.attachments,
    ]) {
      expect(await collection.countDocuments({ userId })).toBe(0);
    }
    expect((await api.call("GET", "/me", { as: web })).status).toBe(401);
  });

  it("is finished at the next start when it was interrupted", async () => {
    const phone = await api.register();
    await Db.data().users.updateOne(
      { _id: phone.user.id },
      { $set: { deleting: true } },
    );
    await AccountService.finishDeletions();
    expect(
      await Db.data().devices.countDocuments({ userId: phone.user.id }),
    ).toBe(0);
  });
});
