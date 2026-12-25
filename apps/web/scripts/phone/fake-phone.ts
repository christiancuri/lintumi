import { randomUUID } from "node:crypto";

import {
  API_PREFIX,
  EPOCH_HEADER,
  approvePairingResponseSchema,
  commandKind,
  contactIdText,
  conversationIdText,
  createBundle,
  deletePayloadSchema,
  errorBodySchema,
  markReadPayloadSchema,
  messageIdText,
  openAttachment,
  openEnvelope,
  pairContext,
  pairingSchema,
  parsePairingLink,
  pendingCommandsResponseSchema,
  recordId,
  rotateBundle,
  rotateContext,
  sealAttachment,
  sealEnvelope,
  sendPayloadSchema,
  sessionSchema,
  simIdText,
  wrapBundle,
} from "@lintumi/common";
import type {
  AttachmentInfo,
  Command,
  CommandStateBody,
  MessageInput,
  MessagePayload,
  Session,
  SimPayload,
} from "@lintumi/common";

import { EventParser } from "../../src/app/lib/event-parser.ts";
import type { FakeConversation } from "./conversations.ts";

/** How it answers a text it is asked to send. */
export type Answer =
  | "deliver"
  | "fail"
  | "missing"
  | "uncertain"
  | "expire"
  | "hold";

interface StoredText {
  payload: MessagePayload;
  record: Omit<MessageInput, "payload">;
}

/** Plays the part of the Android app against a local API. */
export class FakePhone {
  answer: Answer = "deliver";
  /** Texts and requests it carried out, to check against. */
  readonly sent: {
    addresses: string[];
    body: string;
    files: number[];
    sim: 1 | 2 | null;
  }[] = [];

  readonly #api: string;
  readonly #password = randomUUID();
  readonly #installId = randomUUID();
  readonly #texts = new Map<string, StoredText>();
  /** Ids of the lines, by slot. */
  readonly #simIds = new Map<number, string>();
  /** Public keys read from QR codes, by device. */
  readonly #deviceKeys = new Map<string, string>();
  readonly #done = new Set<string>();
  #session: Session | undefined;
  #bundle = createBundle();
  #rows = 0;
  #stream: AbortController | undefined;
  #working: Promise<void> = Promise.resolve();

  constructor(api: string) {
    const { hostname } = new URL(api);
    if (!["localhost", "127.0.0.1", "[::1]"].includes(hostname)) {
      throw new Error("The fake phone only talks to an API on this machine");
    }
    this.#api = api + API_PREFIX;
  }

  async #call(
    method: string,
    path: string,
    body?: object,
    headers: Record<string, string> = {},
  ): Promise<Response> {
    const bytes = body instanceof Uint8Array ? new Uint8Array(body) : undefined;
    const response = await fetch(this.#api + path, {
      method,
      headers: {
        "content-type": bytes ? "application/octet-stream" : "application/json",
        ...(this.#session && {
          authorization: `Bearer ${this.#session.accessToken}`,
        }),
        ...headers,
      },
      ...(body && { body: bytes ? new Blob([bytes]) : JSON.stringify(body) }),
    });
    if (response.ok) return response;
    const error = errorBodySchema.safeParse(await response.json());
    const code = error.success ? error.data.error.code : "unknown";
    if (code === "token_expired" && this.#session) {
      const { refreshToken } = this.#session;
      this.#session = undefined;
      const next = await this.#call("POST", "/auth/refresh", { refreshToken });
      this.#session = sessionSchema.parse(await next.json());
      return this.#call(method, path, body, headers);
    }
    throw new Error(`${method} ${path}: ${response.status} ${code}`);
  }

  async register(): Promise<void> {
    const response = await this.#call("POST", "/auth/register", {
      email: `fake-phone-${randomUUID()}@example.com`,
      password: this.#password,
      device: {
        kind: "android",
        name: "Fake Phone",
        installId: this.#installId,
      },
    });
    this.#session = sessionSchema.parse(await response.json());
  }

  /** Leaves nothing of the test account on the server. */
  async deleteAccount(): Promise<void> {
    this.disconnect();
    await this.#working;
    await this.#call("DELETE", "/me", { password: this.#password });
  }

  // --- Texts ---

  async #put(ids: string[]): Promise<void> {
    const messages: MessageInput[] = [];
    for (const id of ids) {
      const text = this.#texts.get(id);
      if (!text) continue;
      messages.push({
        ...text.record,
        payload: await sealEnvelope(
          this.#bundle,
          "message",
          id,
          JSON.stringify(text.payload),
        ),
      });
    }
    for (let i = 0; i < messages.length; i += 200) {
      await this.#call("PUT", "/sync/messages", {
        messages: messages.slice(i, i + 200),
        deleted: [],
      });
    }
  }

  async #store(
    payload: MessagePayload,
    record: Pick<MessageInput, "direction" | "at" | "read" | "status">,
  ): Promise<string> {
    const { convKey } = this.#bundle;
    const text = messageIdText(this.#installId, "sms", ++this.#rows);
    const id = await recordId(convKey, text);
    const conversationId = await recordId(
      convKey,
      conversationIdText(payload.addresses.map((item) => item.toLowerCase())),
    );
    this.#texts.set(id, { payload, record: { id, conversationId, ...record } });
    return id;
  }

  /** Its lines. Without them it is like a phone with 0.3.0. */
  async putSims(list: SimPayload[]): Promise<void> {
    const sims = [];
    for (const [index, sim] of list.entries()) {
      const text = simIdText(this.#installId, index + 1);
      const id = await recordId(this.#bundle.convKey, text);
      if (sim.slot) this.#simIds.set(sim.slot, id);
      const json = JSON.stringify(sim);
      const payload = await sealEnvelope(this.#bundle, "sim", id, json);
      sims.push({ id, payload });
    }
    await this.#call("PUT", "/sync/sims", { sims, deleted: [] });
  }

  /** The line in a slot, as a text says it. */
  #line(sim: 1 | 2 | null): Pick<MessagePayload, "sim" | "simId"> {
    const simId = sim && this.#simIds.get(sim);
    return simId ? { sim, simId } : { sim };
  }

  async addConversations(list: FakeConversation[]): Promise<void> {
    const ids: string[] = [];
    const contacts = new Map<string, { address: string; name: string }>();
    for (const { addresses, names, sim, texts } of list) {
      for (const [index, address] of addresses.entries()) {
        const name = names[index];
        if (name) contacts.set(address, { address, name });
      }
      for (const { mine, body, minutesAgo, read = true, from } of texts) {
        ids.push(
          await this.#store(
            {
              addresses,
              from: mine ? null : (from ?? addresses[0] ?? null),
              body,
              ...this.#line(sim),
            },
            {
              direction: mine ? "out" : "in",
              at: Date.now() - minutesAgo * 60_000,
              read,
              status: mine ? "delivered" : "received",
            },
          ),
        );
      }
    }
    const records = [];
    for (const contact of contacts.values()) {
      const id = await recordId(
        this.#bundle.convKey,
        contactIdText(contact.address.toLowerCase()),
      );
      const json = JSON.stringify(contact);
      const payload = await sealEnvelope(this.#bundle, "contact", id, json);
      records.push({ id, payload });
    }
    await this.#call("PUT", "/sync/contacts", {
      contacts: records,
      deleted: [],
    });
    await this.#put(ids);
  }

  /** A text arrives on the phone. */
  async receive(
    from: string,
    body: string,
    file?: { name: string; mime: string; bytes: Uint8Array<ArrayBuffer> },
  ): Promise<void> {
    const attachments: AttachmentInfo[] = [];
    if (file) {
      const id = randomUUID();
      const sealed = await sealAttachment(this.#bundle, id, file.bytes);
      await this.#call("POST", `/attachments/${id}`, sealed.bytes, {
        [EPOCH_HEADER]: String(sealed.epoch),
      });
      const { name, mime, bytes } = file;
      attachments.push({ id, name, mime, size: bytes.length });
    }
    const id = await this.#store(
      {
        addresses: [from],
        from,
        body,
        ...this.#line(1),
        ...(file && { attachments }),
      },
      { direction: "in", at: Date.now(), read: false, status: "received" },
    );
    await this.#put([id]);
  }

  unreadIn(address: string): number {
    return [...this.#texts.values()].filter(
      ({ payload, record }) =>
        payload.addresses.join() === address && !record.read,
    ).length;
  }

  countIn(address: string): number {
    return [...this.#texts.values()].filter(
      ({ payload }) => payload.addresses.join() === address,
    ).length;
  }

  // --- Devices ---

  /** Links the browser that shows this QR code. */
  async approve(qrText: string): Promise<string> {
    const link = parsePairingLink(qrText);
    if (!link) throw new Error("Not a lintumi QR code");
    const answer = await this.#call("GET", `/pairings/${link.pairingId}`);
    const pairing = pairingSchema.parse(await answer.json());
    if (pairing.publicKey !== link.publicKey) {
      throw new Error("The server changed the public key");
    }
    const wrapped = await wrapBundle(
      this.#bundle,
      link.publicKey,
      pairContext(link.pairingId, link.secret),
    );
    const approved = await this.#call(
      "POST",
      `/pairings/${link.pairingId}/approve`,
      wrapped,
    );
    const { device } = approvePairingResponseSchema.parse(
      await approved.json(),
    );
    this.#deviceKeys.set(device.id, link.publicKey);
    return device.id;
  }

  async unlink(deviceId: string): Promise<void> {
    await this.#call("DELETE", `/devices/${deviceId}`);
    this.#deviceKeys.delete(deviceId);
  }

  /** A new key, as after an unlink, for every device still linked. */
  async rotate(): Promise<void> {
    const next = rotateBundle(this.#bundle);
    const entries = [];
    for (const [deviceId, publicKey] of this.#deviceKeys) {
      const context = rotateContext(deviceId, next.epoch);
      const wrapped = await wrapBundle(next, publicKey, context);
      entries.push({ deviceId, ...wrapped });
    }
    await this.#call("POST", "/keys/rotate", { epoch: next.epoch, entries });
    this.#bundle = next;
  }

  /** What a dishonest server could answer to `GET /keys/me`. */
  async forgeKey(deviceId: string): Promise<object> {
    const publicKey = this.#deviceKeys.get(deviceId);
    if (!publicKey) throw new Error("This device is not linked");
    const forged = { ...createBundle(), epoch: this.#bundle.epoch + 1 };
    forged.keys = { [forged.epoch]: Object.values(forged.keys)[0] ?? "" };
    const context = rotateContext(deviceId, forged.epoch);
    const wrapped = await wrapBundle(forged, publicKey, context);
    return { epoch: forged.epoch, ...wrapped };
  }

  // --- Commands ---

  /** Goes online: the event stream, and an answer to every command. */
  connect(): void {
    this.#stream ??= new AbortController();
    const { signal } = this.#stream;
    this.#follow(signal).catch((error: unknown) => {
      if (!signal.aborted) throw error;
    });
  }

  disconnect(): void {
    this.#stream?.abort();
    this.#stream = undefined;
  }

  async #follow(signal: AbortSignal): Promise<void> {
    const response = await fetch(`${this.#api}/events`, {
      headers: { authorization: `Bearer ${this.#session?.accessToken}` },
      signal,
    });
    if (!response.body) throw new Error("No event stream");
    const parser = new EventParser();
    const decoder = new TextDecoder();
    for await (const chunk of response.body) {
      const events = parser.push(decoder.decode(chunk, { stream: true }));
      if (events.some(({ event }) => event === "change")) void this.work();
    }
  }

  /** Carries out what is pending, one run at a time. */
  async work(): Promise<void> {
    const run = async () => {
      if (this.answer === "hold") return;
      const response = await this.#call("GET", "/commands/pending");
      const { commands } = pendingCommandsResponseSchema.parse(
        await response.json(),
      );
      for (const command of commands) {
        if (this.#done.has(command.id)) continue;
        this.#done.add(command.id);
        await this.#execute(command);
      }
    };
    this.#working = this.#working.then(run, run);
    return this.#working;
  }

  async #report(id: string, state: CommandStateBody): Promise<void> {
    await this.#call("POST", `/commands/${id}/state`, state);
  }

  async #execute(command: Command): Promise<void> {
    const { id, type, expiresAt, payload } = command;
    const kind = commandKind(type, expiresAt);
    const content: unknown = JSON.parse(
      await openEnvelope(this.#bundle, kind, id, payload),
    );
    if (type === "send") {
      await this.#send(id, content);
      return;
    }
    await this.#report(id, { state: "accepted" });
    if (type === "mark_read") {
      const { conversationId, upTo } = markReadPayloadSchema.parse(content);
      const changed = [...this.#texts.values()]
        .map(({ record }) => record)
        .filter(
          (record) =>
            record.conversationId === conversationId &&
            record.at <= upTo &&
            !record.read,
        );
      for (const record of changed) record.read = true;
      await this.#put(changed.map((record) => record.id));
    } else {
      const target = deletePayloadSchema.parse(content);
      const deleted = [...this.#texts.values()]
        .map(({ record }) => record)
        .filter((record) =>
          "messageIds" in target
            ? target.messageIds.includes(record.id)
            : record.conversationId === target.conversationId,
        )
        .map((record) => record.id);
      for (const gone of deleted) this.#texts.delete(gone);
      await this.#call("PUT", "/sync/messages", { messages: [], deleted });
    }
    await this.#report(id, { state: "sent" });
  }

  async #send(commandId: string, content: unknown): Promise<void> {
    const { addresses, body, sim, simId, attachments } =
      sendPayloadSchema.parse(content);
    const inSlot = [...this.#simIds].find(([, id]) => id === simId)?.[0];
    const slot = inSlot === 1 || inSlot === 2 ? inSlot : sim;
    if (this.answer === "expire") {
      await this.#report(commandId, { state: "expired" });
      return;
    }
    await this.#report(commandId, { state: "accepted" });
    if (this.answer === "uncertain") {
      await this.#report(commandId, { state: "uncertain" });
      return;
    }
    if (this.answer === "fail") {
      // Like the real one when the SIM refuses: with no reason.
      await this.#report(commandId, { state: "failed" });
      return;
    }
    if (this.answer === "missing") {
      const errorCode = "sim_missing";
      await this.#report(commandId, { state: "failed", errorCode });
      return;
    }
    const files: number[] = [];
    for (const { id } of attachments ?? []) {
      const response = await this.#call("GET", `/attachments/${id}`);
      const file = await openAttachment(this.#bundle, id, {
        epoch: Number(response.headers.get(EPOCH_HEADER)),
        bytes: new Uint8Array(await response.arrayBuffer()),
      });
      files.push(file.length);
    }
    this.sent.push({ addresses, body, files, sim: slot });
    const messageId = await this.#store(
      {
        addresses,
        from: null,
        body,
        ...this.#line(slot ?? 1),
        commandId,
        ...(attachments && { attachments }),
      },
      { direction: "out", at: Date.now(), read: true, status: "sent" },
    );
    await this.#put([messageId]);
    await this.#report(commandId, { state: "sent", messageId });
    const stored = this.#texts.get(messageId);
    if (stored) stored.record.status = "delivered";
    await this.#put([messageId]);
    await this.#report(commandId, { state: "delivered", messageId });
  }
}
