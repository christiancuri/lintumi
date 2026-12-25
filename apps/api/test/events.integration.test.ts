import { readFile } from "node:fs/promises";
import type { AddressInfo } from "node:net";

import { afterAll, beforeAll, describe, expect, it } from "vitest";

import { API_PREFIX } from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { PhoneService } from "../src/modules/phone/phone.service.ts";
import { noPush } from "../src/modules/push/push-sender.ts";
import { PushService } from "../src/modules/push/push.service.ts";
import { TestApi, errorOf, messageInput } from "./harness.ts";

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
  await api.server.listen({ port: 0, host: "127.0.0.1" });
});
afterAll(async () => {
  await api.stop();
});

/** Reads a real event stream; `next` resolves with the following event. */
async function open(as: Session) {
  const { port } = api.server.server.address() as AddressInfo;
  const abort = new AbortController();
  const response = await fetch(`http://127.0.0.1:${port}${API_PREFIX}/events`, {
    headers: { authorization: `Bearer ${as.accessToken}` },
    signal: abort.signal,
  });
  expect(response.headers.get("content-type")).toMatch(/^text\/event-stream/);
  const reader = response
    .body!.pipeThrough(new TextDecoderStream())
    .getReader();
  let buffer = "";
  return {
    close: () => abort.abort(),
    /** Null once the server ended the stream. */
    next: async (): Promise<[string, unknown] | null> => {
      for (;;) {
        const end = buffer.indexOf("\n\n");
        if (end >= 0) {
          const block = buffer.slice(0, end);
          buffer = buffer.slice(end + 2);
          const match = /^event: (.+)\ndata: (.+)$/.exec(block);
          if (match) return [match[1] ?? "", JSON.parse(match[2] ?? "")];
          continue;
        }
        const { done, value } = await reader.read();
        if (done) return null;
        buffer += value;
      }
    },
  };
}

describe("event stream", () => {
  it("starts with where things stand, then follows the changes", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const stream = await open(web);
    expect(await stream.next()).toEqual([
      "phone",
      { online: false, lastSeenAt: phone.device.lastSeenAt },
    ]);
    expect(await stream.next()).toEqual(["change", { seq: 0 }]);

    await api.call("PUT", "/sync/messages", {
      as: phone,
      body: { messages: [messageInput("a"), messageInput("b")], deleted: [] },
    });
    expect(await stream.next()).toEqual(["change", { seq: 2 }]);
    await api.sendCommand(web);
    expect(await stream.next()).toEqual(["change", { seq: 3 }]);
    stream.close();
  });

  it("says when the phone comes and goes", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const stream = await open(web);
    await stream.next();
    await stream.next();
    const phoneStream = await open(phone);
    expect(await stream.next()).toMatchObject(["phone", { online: true }]);
    phoneStream.close();
    expect(await stream.next()).toMatchObject(["phone", { online: false }]);
    stream.close();
  });

  it("counts a phone that a push can wake as online, until it does not answer", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    PushService.use({ wake: async () => "sent" });
    PhoneService.useAnswerTime(200);
    const stream = await open(web);
    /** Skips the news about the commands themselves. */
    const nextPhone = async () => {
      for (;;) {
        const event = await stream.next();
        if (event?.[0] !== "change") return event;
      }
    };
    try {
      expect(await nextPhone()).toMatchObject(["phone", { online: false }]);
      await api.call("PUT", "/devices/me/push", {
        as: phone,
        body: { token: "push-token-of-a-sleeping-phone" },
      });
      expect(await nextPhone()).toMatchObject(["phone", { online: true }]);
      await api.sendCommand(web);
      expect(await nextPhone()).toMatchObject(["phone", { online: false }]);
      await api.call("GET", "/commands/pending", { as: phone });
      expect(await nextPhone()).toMatchObject(["phone", { online: true }]);
    } finally {
      PushService.use(noPush);
      PhoneService.useAnswerTime();
      stream.close();
    }
  });

  it("ends when the device is unlinked", async () => {
    const phone = await api.register();
    const web = await api.link(phone);
    const stream = await open(web);
    await stream.next();
    await stream.next();
    await api.call("DELETE", `/devices/${web.device.id}`, { as: phone });
    expect(await stream.next()).toBeNull();
  });

  it("carries nothing from another account", async () => {
    const [ana, bia] = [await api.register(), await api.register()];
    const stream = await open(ana);
    await stream.next();
    await stream.next();
    await api.call("PUT", "/sync/messages", {
      as: bia,
      body: { messages: [messageInput("a"), messageInput("b")], deleted: [] },
    });
    await api.sendCommand(ana);
    expect(await stream.next()).toEqual(["change", { seq: 1 }]);
    stream.close();
  });
});

describe("server", () => {
  it("answers health, and unknown routes with a code", async () => {
    const health = await api.server.inject("/health");
    // One number for every app and the server.
    const root = new URL("../../../", import.meta.url);
    const version = (await readFile(new URL("VERSION", root), "utf8")).trim();
    expect(health.json()).toEqual({ ok: true, version });
    const web = await readFile(new URL("apps/web/package.json", root), "utf8");
    expect(JSON.parse(web)).toMatchObject({ version });
    expect(errorOf(await api.call("GET", "/nope"))).toEqual([404, "not_found"]);
  });
});
