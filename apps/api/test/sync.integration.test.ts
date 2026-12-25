import { setTimeout } from "node:timers/promises";

import { afterAll, beforeAll, describe, expect, it } from "vitest";

import { changesResponseSchema, seqResponseSchema } from "@lintumi/common";
import type { ChangesResponse, MessageInput, Session } from "@lintumi/common";

import {
  TestApi,
  errorOf,
  fakeEnvelope,
  fakeWrap,
  messageInput,
} from "./harness.ts";

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
});
afterAll(async () => {
  await api.stop();
});

async function put(
  as: Session,
  messages: MessageInput[],
  deleted: string[] = [],
): Promise<number> {
  const answer = await api.call("PUT", "/sync/messages", {
    as,
    body: { messages, deleted },
  });
  return seqResponseSchema.parse(answer.body).seq;
}

async function changes(
  as: Session,
  since = 0,
  limit = 500,
): Promise<ChangesResponse> {
  const answer = await api.call(
    "GET",
    `/sync/changes?since=${since}&limit=${limit}`,
    { as },
  );
  return changesResponseSchema.parse(answer.body);
}

const allSeqs = (page: ChangesResponse) =>
  [...page.messages, ...page.contacts, ...page.sims, ...page.commands].map(
    ({ seq }) => seq,
  );

describe("writing", () => {
  it("numbers each change, and nothing that stayed the same", async () => {
    const phone = await api.register();
    const [a, b] = [messageInput("a"), messageInput("b")];
    expect(await put(phone, [a, b])).toBe(2);
    expect(await put(phone, [a, b])).toBe(2);
    expect(await put(phone, [{ ...a, read: true }, b])).toBe(3);
    const page = await changes(phone);
    expect(page.messages).toEqual([
      { ...b, seq: 2 },
      { ...a, read: true, seq: 3 },
    ]);
    expect(page).toMatchObject({ seq: 3, hasMore: false });
  });

  it("keeps a deleted record as an empty mark", async () => {
    const phone = await api.register();
    await put(phone, [messageInput("a")]);
    expect(await put(phone, [], ["a", "never-existed"])).toBe(2);
    expect(await put(phone, [], ["a"])).toBe(2);
    expect((await changes(phone)).messages).toEqual([
      { id: "a", deleted: true, seq: 2 },
    ]);
  });

  it("accepts a full batch and refuses a larger one", async () => {
    const phone = await api.register();
    const batch = Array.from({ length: 201 }, (_, i) => messageInput(`m${i}`));
    expect(await put(phone, batch.slice(0, 200))).toBe(200);
    const answer = await api.call("PUT", "/sync/messages", {
      as: phone,
      body: { messages: batch, deleted: [] },
    });
    expect(errorOf(answer)).toEqual([400, "invalid_request"]);
  });

  it("refuses a payload that is not an envelope, and a browser", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const send = (as: Session, payload: string) =>
      api.call("PUT", "/sync/messages", {
        as,
        body: { messages: [messageInput("a", { payload })], deleted: [] },
      });
    expect(errorOf(await send(phone, "hello in the clear"))).toEqual([
      400,
      "invalid_request",
    ]);
    expect(errorOf(await send(web, fakeEnvelope()))).toEqual([
      403,
      "forbidden",
    ]);
  });
});

describe("reading", () => {
  it("pages through every kind of record in one order", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    for (let i = 0; i < 4; i++) {
      await put(phone, [messageInput(`m${i}`), messageInput(`n${i}`)]);
      await api.call("PUT", "/sync/contacts", {
        as: phone,
        body: {
          contacts: [{ id: `c${i}`, payload: fakeEnvelope() }],
          deleted: [],
        },
      });
      await api.call("PUT", "/sync/sims", {
        as: phone,
        body: {
          sims: [{ id: `s${i}`, payload: fakeEnvelope() }],
          deleted: [],
        },
      });
      await api.sendCommand(web);
    }

    const seen: number[] = [];
    let since = 0;
    for (;;) {
      const page = await changes(web, since, 3);
      const seqs = allSeqs(page).toSorted((a, b) => a - b);
      expect(seqs.length).toBeLessThanOrEqual(3);
      seen.push(...seqs);
      expect(page.seq).toBe(seqs.at(-1));
      since = page.seq;
      if (!page.hasMore) break;
    }
    expect(seen).toEqual(Array.from({ length: 20 }, (_, i) => i + 1));
    expect(await changes(web, since)).toMatchObject({
      messages: [],
      seq: 20,
      hasMore: false,
    });
  });

  it("never skips a change while others are being written", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const WRITERS = 8;
    const ROUNDS = 12;

    let writing = true;
    const received = new Map<string, number>();
    const reader = (async () => {
      let since = 0;
      for (;;) {
        // Read before the call: the last round must see everything.
        const last = !writing;
        const page = await changes(web, since, 7);
        for (const { id, seq } of [...page.messages, ...page.commands]) {
          expect(seq).toBeGreaterThan(since);
          received.set(id, seq);
        }
        expect(page.seq).toBeGreaterThanOrEqual(since);
        since = page.seq;
        if (last && !page.hasMore) return since;
        // On a slow machine, a reader without a pause meets the rate limit.
        await setTimeout(10);
      }
    })();

    const written: string[] = [];
    await Promise.all(
      Array.from({ length: WRITERS }, async (_, writer) => {
        for (let round = 0; round < ROUNDS; round++) {
          if (writer % 2 === 0) {
            const ids = [0, 1, 2].map((i) => `w${writer}r${round}i${i}`);
            await put(
              phone,
              ids.map((id) => messageInput(id)),
            );
            written.push(...ids);
          } else {
            written.push((await api.sendCommand(web)).id);
          }
        }
      }),
    );
    writing = false;
    const lastSeq = await reader;

    expect([...received.keys()].toSorted()).toEqual(written.toSorted());
    // Every number was given out exactly once.
    expect(new Set(received.values()).size).toBe(written.length);
    expect(lastSeq).toBe(written.length);
  });

  it.each(["since=-1", "since=x", "limit=0", "limit=501"])(
    "refuses %s",
    async (query) => {
      const phone = await api.register();
      const answer = await api.call("GET", `/sync/changes?${query}`, {
        as: phone,
      });
      expect(errorOf(answer)).toEqual([400, "invalid_request"]);
    },
  );
});

describe("attachments", () => {
  const upload = (as: Session, id: string, bytes: Buffer, epoch = "3") =>
    api.call("POST", `/attachments/${id}`, {
      as,
      headers: {
        "content-type": "application/octet-stream",
        "x-lintumi-epoch": epoch,
      },
      body: bytes,
    });

  it("come back byte for byte, from any device", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const bytes = Buffer.from(Array.from({ length: 1000 }, (_, i) => i % 256));
    expect((await upload(web, "a1", bytes)).status).toBe(201);
    const answer = await api.call("GET", "/attachments/a1", { as: phone });
    expect(answer.headers["x-lintumi-epoch"]).toBe("3");
    expect(bytes.equals(answer.body as Buffer)).toBe(true);
  });

  it("take 5 MB and not a byte more, and need an epoch", async () => {
    const phone = await api.register();
    const max = 5 * 1024 * 1024;
    expect((await upload(phone, "big", Buffer.alloc(max))).status).toBe(201);
    expect(errorOf(await upload(phone, "big", Buffer.alloc(max + 1)))).toEqual([
      413,
      "payload_too_large",
    ]);
    expect(errorOf(await upload(phone, "a", Buffer.alloc(99), "0"))).toEqual([
      400,
      "invalid_request",
    ]);
  });
});

describe("another account", () => {
  it("shares nothing, and foreign ids answer 404", async () => {
    const [ana, bia] = [await api.register(), await api.register()];
    const anaWeb = await api.link(ana);
    await put(ana, [messageInput("same-id")]);
    await api.call("POST", "/attachments/same-id", {
      as: ana,
      headers: {
        "content-type": "application/octet-stream",
        "x-lintumi-epoch": "1",
      },
      body: Buffer.alloc(100),
    });

    expect(await changes(bia)).toMatchObject({ messages: [], seq: 0 });
    expect(
      errorOf(await api.call("GET", "/attachments/same-id", { as: bia })),
    ).toEqual([404, "attachment_not_found"]);
    expect(
      errorOf(
        await api.call("DELETE", `/devices/${anaWeb.device.id}`, { as: bia }),
      ),
    ).toEqual([404, "device_not_found"]);
    expect(
      errorOf(
        await api.call("POST", "/keys/rotate", {
          as: bia,
          body: {
            epoch: 2,
            entries: [{ deviceId: anaWeb.device.id, ...fakeWrap() }],
          },
        }),
      ),
    ).toEqual([404, "device_not_found"]);

    // Writing or deleting the same id stays inside the account.
    await put(bia, [messageInput("same-id", { read: true })]);
    await put(bia, [], ["same-id"]);
    expect((await changes(ana)).messages).toMatchObject([
      { id: "same-id", read: false, seq: 1 },
    ]);
  });
});
