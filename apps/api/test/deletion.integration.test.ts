import { afterAll, beforeAll, describe, expect, it } from "vitest";

import { changesResponseSchema } from "@lintumi/common";
import type { PutMessage, Session } from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import { CommandsService } from "../src/modules/commands/commands.service.ts";
import { TestApi, commandInput, errorOf, messageInput } from "./harness.ts";

const DAY_MS = 24 * 60 * 60 * 1000;

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
});
afterAll(async () => {
  await api.stop();
});

async function put(
  phone: Session,
  messages: PutMessage[],
  deleted: string[] = [],
): Promise<void> {
  const answer = await api.call("PUT", "/sync/messages", {
    as: phone,
    body: { messages, deleted },
  });
  expect(answer.status).toBe(200);
}

async function upload(as: Session, ...ids: string[]): Promise<void> {
  for (const id of ids) {
    const answer = await api.call("POST", `/attachments/${id}`, {
      as,
      headers: {
        "content-type": "application/octet-stream",
        "x-lintumi-epoch": "1",
      },
      body: Buffer.alloc(100),
    });
    expect(answer.status).toBe(201);
  }
}

const withFiles = (id: string, ...attachments: string[]): PutMessage => ({
  ...messageInput(id),
  attachments,
});

/** Each attachment of the account, and in how many days it goes away. */
async function stored(as: Session): Promise<Record<string, number | null>> {
  const userId = as.user.id;
  const docs = await Db.data().attachments.find({ userId }).toArray();
  return Object.fromEntries(
    docs.map(({ _id, expiresAt }) => [
      _id.slice(userId.length + 1),
      expiresAt
        ? Math.round((expiresAt.getTime() - Date.now()) / DAY_MS)
        : null,
    ]),
  );
}

const changes = async (as: Session, since = 0) =>
  changesResponseSchema.parse(
    (await api.call("GET", `/sync/changes?since=${since}`, { as })).body,
  );

describe("attachments of a deleted message", () => {
  it("go with it, and only those", async () => {
    const phone = await api.register();
    const other = await api.register();
    await upload(phone, "a0", "a1", "b0");
    await upload(other, "a0");
    await put(phone, [withFiles("a", "a0", "a1"), withFiles("b", "b0")]);
    await put(other, [withFiles("a", "a0")]);

    await put(phone, [], ["a"]);
    expect(await stored(phone)).toEqual({ b0: null });
    expect(await stored(other)).toEqual({ a0: null });
    expect(
      errorOf(await api.call("GET", "/attachments/a0", { as: phone })),
    ).toEqual([404, "attachment_not_found"]);
  });

  it("go at once when the message comes and goes in one call", async () => {
    const phone = await api.register();
    await upload(phone, "a0");
    await put(phone, [withFiles("a", "a0")], ["a"]);
    expect(await stored(phone)).toEqual({});
  });

  it("never show up in what clients read", async () => {
    const phone = await api.register();
    await upload(phone, "a0");
    const { attachments, ...message } = withFiles("a", "a0");
    await put(phone, [{ ...message, attachments: attachments ?? [] }]);
    const answer = await api.call("GET", "/sync/changes", { as: phone });
    expect(answer.body).toMatchObject({ messages: [{ ...message, seq: 1 }] });
    expect(JSON.stringify(answer.body)).not.toContain("attachments");
  });

  it("are tied also when the message itself stayed the same", async () => {
    const phone = await api.register();
    await upload(phone, "a0");
    const message = messageInput("a");
    await put(phone, [message]);
    await put(phone, [{ ...message, attachments: ["a0"] }]);
    expect((await changes(phone)).seq).toBe(1);
    await put(phone, [], ["a"]);
    expect(await stored(phone)).toEqual({});
  });
});

describe("attachments of no message", () => {
  it("expire when they came from a linked device", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    await upload(web, "w0");
    expect(await stored(phone)).toEqual({ w0: 7 });
  });

  it("stay for an app that does not name them", async () => {
    const phone = await api.register();
    await upload(phone, "a0");
    await put(phone, [messageInput("a")]);
    await put(phone, [], ["a"]);
    expect(await stored(phone)).toEqual({ a0: null });
  });

  it("expire once the app names them, unless claimed later", async () => {
    const phone = await api.register();
    await upload(phone, "orphan", "a0", "b0");
    // The first message after the update, without attachments of its own.
    await put(phone, [withFiles("text")]);
    expect(await stored(phone)).toEqual({ orphan: 7, a0: 7, b0: 7 });

    await upload(phone, "a0");
    await put(phone, [withFiles("a", "a0")]);
    // Claimed without a new upload.
    await put(phone, [withFiles("b", "b0")]);
    expect(await stored(phone)).toEqual({ orphan: 7, a0: null, b0: null });
  });

  it("are removed by an index of the database", async () => {
    const indexes = await Db.data().attachments.indexes();
    expect(indexes).toContainEqual(
      expect.objectContaining({ key: { expiresAt: 1 }, expireAfterSeconds: 0 }),
    );
  });
});

describe("old commands", () => {
  const age = (id: string, days: number) =>
    Db.data().commands.updateOne(
      { id },
      { $set: { createdAt: Date.now() - days * DAY_MS } },
    );

  it("are removed after 7 days, in any state", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const states = ["accepted", "sent", "failed", "expired"] as const;
    for (const state of states) {
      const { id } = await api.sendCommand(web);
      await api.call("POST", `/commands/${id}/state`, {
        as: phone,
        body: { state },
      });
      await age(id, 7);
    }
    const recent = await api.sendCommand(web);
    await age(recent.id, 6.9);

    expect(await CommandsService.removeOld()).toBe(states.length);
    const { commands } = await changes(web);
    expect(commands.map(({ id }) => id)).toEqual([recent.id]);
  });

  it("leave no gap for a reader that is halfway", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const old = await api.sendCommand(web);
    await put(phone, [messageInput("a")]);
    const { seq } = await changes(web);
    await age(old.id, 8);
    await CommandsService.removeOld();
    expect(await changes(web, seq)).toMatchObject({ commands: [], seq });

    const next = await api.sendCommand(web);
    expect(next.seq).toBe(seq + 1);
    const page = await changes(web, seq);
    expect(page.commands.map(({ id }) => id)).toEqual([next.id]);
    // One that starts over still gets everything that is left.
    const all = await changes(web);
    expect(all.messages.map(({ id }) => id)).toEqual(["a"]);
    expect(all).toMatchObject({ seq: seq + 1, hasMore: false });
  });

  it("cannot come back, and a late report is let go", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const body = commandInput();
    await api.call("POST", "/commands", { as: web, body });
    await age(body.id, 8);
    await CommandsService.removeOld();
    // The code that phones up to 0.3.0 take as "stop reporting it".
    const report = await api.call("POST", `/commands/${body.id}/state`, {
      as: phone,
      body: { state: "delivered" },
    });
    expect(errorOf(report)).toEqual([404, "not_found"]);
    const again = await api.call("POST", "/commands", {
      as: web,
      body: { ...body, expiresAt: Date.now() - 6 * DAY_MS },
    });
    expect(errorOf(again)).toEqual([400, "invalid_expiry"]);
  });
});
