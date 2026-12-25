import { afterAll, beforeAll, describe, expect, it } from "vitest";

import {
  changesResponseSchema,
  devicesResponseSchema,
  seqResponseSchema,
  sessionSchema,
} from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import {
  PASSWORD,
  TestApi,
  errorOf,
  fakeEnvelope,
  fakeWrap,
  messageInput,
  phoneInput,
} from "./harness.ts";

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
});
afterAll(async () => {
  await api.stop();
});

const reset = (as: Session) =>
  api.call("POST", "/sync/reset", { as, body: {} });

const devices = async (as: Session) =>
  devicesResponseSchema.parse((await api.call("GET", "/devices", { as })).body);

const changes = async (as: Session) =>
  changesResponseSchema.parse(
    (await api.call("GET", "/sync/changes", { as })).body,
  );

const rotate = (as: Session, epoch: number, deviceId: string) =>
  api.call("POST", "/keys/rotate", {
    as,
    body: { epoch, entries: [{ deviceId, ...fakeWrap() }] },
  });

/** Something of every kind: seq 4, one linked device, epoch 2. */
async function filledAccount() {
  const phone = await api.register();
  const web = await api.link(phone);
  await api.call("PUT", "/sync/messages", {
    as: phone,
    body: { messages: [messageInput("m1")], deleted: [] },
  });
  await api.call("PUT", "/sync/contacts", {
    as: phone,
    body: { contacts: [{ id: "c1", payload: fakeEnvelope() }], deleted: [] },
  });
  await api.call("PUT", "/sync/sims", {
    as: phone,
    body: { sims: [{ id: "s1", payload: fakeEnvelope() }], deleted: [] },
  });
  const command = await api.sendCommand(web);
  await api.call("POST", "/attachments/a1", {
    as: phone,
    headers: {
      "content-type": "application/octet-stream",
      "x-lintumi-epoch": "1",
    },
    body: Buffer.alloc(100),
  });
  expect((await rotate(phone, 2, web.device.id)).status).toBe(204);
  return { phone, web, command };
}

/** How many documents of each kind the account has. */
async function stored(userId: string) {
  const c = Db.data();
  const count = async (name: "messages" | "contacts" | "sims" | "commands") =>
    c[name].countDocuments({ userId });
  return {
    messages: await count("messages"),
    contacts: await count("contacts"),
    sims: await count("sims"),
    commands: await count("commands"),
    attachments: await c.attachments.countDocuments({ userId }),
    pairings: await c.pairings.countDocuments({ userId }),
    devices: await c.devices.countDocuments({ userId }),
    sessions: (await c.refreshTokens.distinct("deviceId", { userId })).length,
  };
}

describe("epoch", () => {
  it("is 1 from the start, and a device can be linked at it", async () => {
    const phone = await api.register();
    expect((await devices(phone)).epoch).toBe(1);
    const web = await api.link(phone);
    expect((await api.call("GET", "/me", { as: web })).status).toBe(200);
    expect((await devices(phone)).epoch).toBe(1);
  });

  it("does not get in the way of linking after a rotation", async () => {
    const { phone } = await filledAccount();
    const later = await api.link(phone);
    const list = await devices(phone);
    expect(list.epoch).toBe(2);
    expect(list.devices.map(({ id }) => id)).toContain(later.device.id);
  });
});

describe("reset", () => {
  it("clears the account for a new phone and keeps seq growing", async () => {
    const { web, phone: old, command } = await filledAccount();
    const userId = old.user.id;
    expect(await stored(userId)).toEqual({
      messages: 1,
      contacts: 1,
      sims: 1,
      commands: 1,
      attachments: 1,
      pairings: 1,
      devices: 2,
      sessions: 2,
    });

    const login = await api.call("POST", "/auth/login", {
      body: { email: old.user.email, password: PASSWORD, device: phoneInput() },
    });
    const phone = sessionSchema.parse(login.body);
    expect((await reset(phone)).status).toBe(204);

    expect(await stored(userId)).toEqual({
      messages: 0,
      contacts: 0,
      sims: 0,
      commands: 0,
      attachments: 0,
      pairings: 0,
      devices: 1,
      sessions: 1,
    });
    expect(errorOf(await api.call("GET", "/me", { as: web }))).toEqual([
      401,
      "session_revoked",
    ]);
    expect(await changes(phone)).toMatchObject({
      messages: [],
      contacts: [],
      sims: [],
      commands: [],
      seq: command.seq,
    });

    // The new bundle's life starts: same id, next seq, epoch 1, then 2.
    const put = await api.call("PUT", "/sync/messages", {
      as: phone,
      body: { messages: [messageInput("m1")], deleted: [] },
    });
    expect(seqResponseSchema.parse(put.body).seq).toBe(command.seq + 1);
    expect((await devices(phone)).epoch).toBe(1);
    const linked = await api.link(phone);
    expect(errorOf(await api.call("GET", "/keys/me", { as: linked }))).toEqual([
      404,
      "no_key",
    ]);
    expect((await rotate(phone, 2, linked.device.id)).status).toBe(204);
  });

  it("can be repeated, also on a new account", async () => {
    const phone = await api.register();
    for (let i = 0; i < 2; i++) expect((await reset(phone)).status).toBe(204);
    expect((await api.call("GET", "/me", { as: phone })).status).toBe(200);
  });

  it("stops a pairing that was approved but not claimed", async () => {
    const phone = await api.register();
    const { id, pollToken } = await api.createPairing();
    await api.call("POST", `/pairings/${id}/approve`, {
      as: phone,
      body: fakeWrap(),
    });
    await reset(phone);
    const claim = await api.call("POST", `/pairings/${id}/claim`, {
      body: { pollToken },
    });
    expect(errorOf(claim)).toEqual([404, "pairing_not_found"]);
  });

  it("is for the phone, and for its own account only", async () => {
    const { phone, web } = await filledAccount();
    expect(errorOf(await reset(web))).toEqual([403, "forbidden"]);
    const before = await stored(phone.user.id);
    await reset(await api.register());
    expect(await stored(phone.user.id)).toEqual(before);
  });
});
