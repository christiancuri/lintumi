import { afterAll, beforeAll, describe, expect, it } from "vitest";

import {
  claimedPairingSchema,
  createBundle,
  createDeviceKeyPair,
  createPairingResponseSchema,
  deviceKeySchema,
  devicesResponseSchema,
  openRotatedBundle,
  openWrappedBundle,
  pairContext,
  pairingSchema,
  randomBytes,
  rotateBundle,
  rotateContext,
  wrapBundle,
} from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import { TestApi, errorOf, fakeWrap, newAddress } from "./harness.ts";

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
});
afterAll(async () => {
  await api.stop();
});

const approve = (as: Session, id: string, body: object = fakeWrap()) =>
  api.call("POST", `/pairings/${id}/approve`, { as, body });
const claim = (id: string, pollToken: string) =>
  api.call("POST", `/pairings/${id}/claim`, { body: { pollToken } });
const rotate = (as: Session, epoch: number, deviceIds: string[]) =>
  api.call("POST", "/keys/rotate", {
    as,
    body: {
      epoch,
      entries: deviceIds.map((deviceId) => ({ deviceId, ...fakeWrap() })),
    },
  });

describe("pairing", () => {
  it("hands the account key to a new device, end to end", async () => {
    const phone = await api.register();
    const bundle = createBundle();

    // The new device.
    const device = await createDeviceKeyPair();
    const secret = randomBytes(32);
    const created = createPairingResponseSchema.parse(
      (
        await api.call("POST", "/pairings", {
          body: { publicKey: device.publicKey, kind: "macos", name: "Mac" },
        })
      ).body,
    );
    expect(await claim(created.id, created.pollToken)).toMatchObject({
      status: 202,
      body: { state: "pending" },
    });

    // The phone.
    const seen = pairingSchema.parse(
      (await api.call("GET", `/pairings/${created.id}`, { as: phone })).body,
    );
    expect(seen).toMatchObject({ kind: "macos", publicKey: device.publicKey });
    const context = pairContext(created.id, secret);
    const approved = await approve(
      phone,
      created.id,
      await wrapBundle(bundle, seen.publicKey, context),
    );
    expect(approved.status).toBe(200);

    // The new device again.
    const claimed = claimedPairingSchema.parse(
      (await claim(created.id, created.pollToken)).body,
    );
    expect(await openWrappedBundle(device, claimed, context)).toEqual(bundle);
    expect(claimed.session.device).toMatchObject({
      name: "Mac",
      kind: "macos",
    });

    // A rotation reaches it too.
    const deviceId = claimed.session.device.id;
    const next = rotateBundle(bundle);
    const wrapped = await wrapBundle(
      next,
      device.publicKey,
      rotateContext(deviceId, 2),
    );
    const rotated = await api.call("POST", "/keys/rotate", {
      as: phone,
      body: { epoch: 2, entries: [{ deviceId, ...wrapped }] },
    });
    expect(rotated.status).toBe(204);
    const key = deviceKeySchema.parse(
      (await api.call("GET", "/keys/me", { as: claimed.session })).body,
    );
    expect(await openRotatedBundle(device, deviceId, key)).toEqual(next);
  });

  it("links a Windows PC, and a kind it does not know is refused", async () => {
    const phone = await api.register();
    const { publicKey } = await createDeviceKeyPair();
    const pair = (kind: string) =>
      api.call("POST", "/pairings", { body: { publicKey, kind, name: "PC" } });
    const { id, pollToken } = createPairingResponseSchema.parse(
      (await pair("windows")).body,
    );
    expect((await approve(phone, id)).body).toMatchObject({
      device: { kind: "windows", name: "PC" },
    });
    const { session } = claimedPairingSchema.parse(
      (await claim(id, pollToken)).body,
    );
    expect(session.device.kind).toBe("windows");
    const list = devicesResponseSchema.parse(
      (await api.call("GET", "/devices", { as: phone })).body,
    );
    expect(list.devices.map((device) => device.kind).toSorted()).toEqual([
      "android",
      "windows",
    ]);
    for (const kind of ["android", "linux"]) {
      expect(errorOf(await pair(kind))).toEqual([400, "invalid_request"]);
    }
  });

  it("gives the session once, even to concurrent claims", async () => {
    const phone = await api.register();
    const { id, pollToken } = await api.createPairing();
    await approve(phone, id);
    const answers = await Promise.all(
      [1, 2, 3, 4, 5].map(() => claim(id, pollToken)),
    );
    expect(answers.filter((answer) => answer.status === 200)).toHaveLength(1);
    for (const answer of answers.filter(({ status }) => status !== 200)) {
      expect(errorOf(answer)).toEqual([409, "pairing_used"]);
    }
    const stored = await Db.data().pairings.findOne({ _id: id });
    expect(stored).not.toHaveProperty("answer");
  });

  it("is approved by one account only", async () => {
    const [ana, bia] = [await api.register(), await api.register()];
    const { id } = await api.createPairing();
    expect((await approve(ana, id)).status).toBe(200);
    expect(errorOf(await approve(ana, id))).toEqual([409, "pairing_used"]);
    expect(errorOf(await approve(bia, id))).toEqual([404, "pairing_not_found"]);
    expect(
      errorOf(await api.call("GET", `/pairings/${id}`, { as: bia })),
    ).toEqual([404, "pairing_not_found"]);
  });

  it("needs the poll token", async () => {
    const { id } = await api.createPairing();
    expect(errorOf(await claim(id, "wrong"))).toEqual([
      404,
      "pairing_not_found",
    ]);
  });

  it("expires, and takes an unclaimed device with it", async () => {
    const phone = await api.register();
    const { id, pollToken } = await api.createPairing();
    await approve(phone, id);
    const past = new Date(Date.now() - 1000);
    await Db.data().pairings.updateOne(
      { _id: id },
      { $set: { expiresAt: past } },
    );
    await Db.data().devices.updateOne(
      { userId: phone.user.id, kind: "web" },
      { $set: { unclaimedUntil: past } },
    );
    expect((await claim(id, pollToken)).status).toBe(404);
    const { devices } = devicesResponseSchema.parse(
      (await api.call("GET", "/devices", { as: phone })).body,
    );
    expect(devices).toHaveLength(1);
  });

  it("is refused to browsers, and limited by address", async () => {
    const web = await api.link(await api.register());
    const { id } = await api.createPairing();
    expect(errorOf(await approve(web, id))).toEqual([403, "forbidden"]);

    const ip = newAddress();
    const { publicKey } = await createDeviceKeyPair();
    const create = () =>
      api.call("POST", "/pairings", {
        ip,
        body: { publicKey, kind: "web", name: "Chrome" },
      });
    for (let i = 0; i < 20; i++) expect((await create()).status).toBe(201);
    expect(errorOf(await create())).toEqual([429, "rate_limited"]);
  });
});

describe("devices", () => {
  it("shows public keys to the phone only", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const list = async (as: Session) =>
      devicesResponseSchema.parse(
        (await api.call("GET", "/devices", { as })).body,
      );
    const forPhone = await list(phone);
    expect(forPhone.epoch).toBe(1);
    expect(
      forPhone.devices.find(({ id }) => id === web.device.id)?.publicKey,
    ).toMatch(/^B/);
    for (const device of (await list(web)).devices) {
      expect(device).not.toHaveProperty("publicKey");
    }
  });

  it("unlinks at once", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const path = `/devices/${web.device.id}`;
    expect((await api.call("DELETE", path, { as: phone })).status).toBe(204);
    expect(errorOf(await api.call("GET", "/me", { as: web }))).toEqual([
      401,
      "session_revoked",
    ]);
    expect(errorOf(await api.call("DELETE", path, { as: phone }))).toEqual([
      404,
      "device_not_found",
    ]);
  });
});

describe("key rotation", () => {
  it("takes the next epoch, for every linked device", async () => {
    const phone = await api.register();
    const [a, b] = [await api.link(phone), await api.link(phone)];
    const ids = [a.device.id, b.device.id];
    expect(errorOf(await api.call("GET", "/keys/me", { as: a }))).toEqual([
      404,
      "no_key",
    ]);
    expect(errorOf(await rotate(phone, 2, [a.device.id]))).toEqual([
      409,
      "entries_mismatch",
    ]);
    expect(errorOf(await rotate(phone, 3, ids))).toEqual([
      409,
      "epoch_conflict",
    ]);
    expect((await rotate(phone, 2, ids)).status).toBe(204);
    expect(errorOf(await rotate(phone, 2, ids))).toEqual([
      409,
      "epoch_conflict",
    ]);
    expect((await rotate(phone, 3, ids)).status).toBe(204);
  });

  it("accepts the very same rotation again", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const body = {
      epoch: 2,
      entries: [{ deviceId: web.device.id, ...fakeWrap() }],
    };
    for (let i = 0; i < 2; i++) {
      const answer = await api.call("POST", "/keys/rotate", {
        as: phone,
        body,
      });
      expect(answer.status).toBe(204);
    }
  });
});
