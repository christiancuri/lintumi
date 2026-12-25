import {
  changeEventSchema,
  changesResponseSchema,
  envelopeEpoch,
  phoneEventSchema,
} from "@lintumi/common";
import type { ChangesResponse } from "@lintumi/common";

import { currentBundle, setBundle } from "./bundle.ts";
import { database, saveChanges } from "./db.ts";
import { EventParser } from "./event-parser.ts";
import { fetchBundle } from "./keys.ts";
import { flushOutbox } from "./outbox.ts";
import { showAll, showRecords } from "./records.ts";
import { UnlinkedError, authorized } from "./session.ts";
import { useClient } from "./store.ts";
import type { ClientState } from "./store.ts";
import { tellTabs } from "./tabs.ts";

/** The server pings every 20 seconds; after this the stream is dead. */
const SILENCE_MS = 50_000;
const MAX_WAIT_MS = 30_000;

type Status = Pick<
  ClientState,
  "phone" | "connection" | "syncedAt" | "ready" | "keyRefused"
>;

export function tellStatus(): void {
  const { phone, connection, syncedAt, ready, keyRefused } =
    useClient.getState();
  tellTabs({
    type: "status",
    phone,
    connection,
    syncedAt,
    ready,
    keyRefused,
  });
}

function setStatus(status: Partial<Status>): void {
  useClient.setState(status);
  tellStatus();
}

/** Looks for a rotation. True when there are new keys. */
async function updateKeys(): Promise<boolean> {
  const old = currentBundle();
  const next = await fetchBundle(old);
  setStatus({ keyRefused: next === null });
  if (!next || next === old) return false;
  setBundle(next);
  tellTabs({ type: "keys" });
  return true;
}

function newestEpoch(changes: ChangesResponse) {
  const { messages, contacts, sims, commands } = changes;
  const envelopes = [...messages, ...contacts, ...sims, ...commands].flatMap(
    (record) => ("payload" in record ? [envelopeEpoch(record.payload)] : []),
  );
  return envelopes.reduce((a, b) => Math.max(a, b), 0);
}

async function pull(signal: AbortSignal): Promise<void> {
  const db = await database();
  let hasMore = true;
  while (hasMore && !signal.aborted) {
    const since = (await db.get("state", "cursor")) ?? 0;
    const response = await authorized(`/sync/changes?since=${since}`, {
      signal,
    });
    const changes = changesResponseSchema.parse(await response.json());
    if (newestEpoch(changes) > currentBundle().epoch && (await updateKeys())) {
      await showAll(currentBundle());
    }
    signal.throwIfAborted();
    await saveChanges(changes);
    const ids = {
      messages: changes.messages.map(({ id }) => id),
      contacts: changes.contacts.map(({ id }) => id),
      sims: changes.sims.map(({ id }) => id),
      commands: changes.commands.map(({ id }) => id),
    };
    tellTabs({ type: "records", ids });
    await showRecords(currentBundle(), ids);
    hasMore = changes.hasMore;
  }
  setStatus({ ready: true, syncedAt: Date.now() });
}

/** Follows the event stream until it ends. */
async function follow(signal: AbortSignal, onOpen: () => void): Promise<void> {
  const dead = new AbortController();
  const stop = AbortSignal.any([signal, dead.signal]);
  let timer = setTimeout(() => dead.abort(), SILENCE_MS);
  const cut = () => dead.abort();
  globalThis.addEventListener("offline", cut);
  // One pull at a time; news during one means another right after it.
  let pulling: Promise<void> | null = null;
  let again = false;
  const pullSoon = () => {
    if (pulling) {
      again = true;
      return;
    }
    pulling = pull(stop)
      .catch(() => dead.abort())
      .finally(() => {
        pulling = null;
        if (again && !stop.aborted) {
          again = false;
          pullSoon();
        }
      });
  };

  try {
    const response = await authorized("/events", { signal: stop });
    if (!response.body) return;
    onOpen();
    const parser = new EventParser();
    const reader = response.body
      .pipeThrough(new TextDecoderStream())
      .getReader();
    for (;;) {
      const { done, value } = await reader.read();
      if (done) return;
      clearTimeout(timer);
      timer = setTimeout(() => dead.abort(), SILENCE_MS);
      for (const { event, data } of parser.push(value)) {
        if (event === "change") {
          changeEventSchema.parse(JSON.parse(data));
          pullSoon();
        } else if (event === "phone") {
          setStatus({ phone: phoneEventSchema.parse(JSON.parse(data)) });
        }
      }
    }
  } finally {
    globalThis.removeEventListener("offline", cut);
    clearTimeout(timer);
    dead.abort();
  }
}

/** Waits, but not once the network is back. */
async function pause(ms: number, signal: AbortSignal): Promise<void> {
  await new Promise<void>((resolve) => {
    const done = () => {
      clearTimeout(timer);
      globalThis.removeEventListener("online", done);
      signal.removeEventListener("abort", done);
      resolve();
    };
    const timer = setTimeout(done, ms);
    globalThis.addEventListener("online", done);
    signal.addEventListener("abort", done);
  });
}

async function lead(signal: AbortSignal): Promise<void> {
  let wait = 1000;
  let checkedKeys = false;
  while (!signal.aborted) {
    let opened = false;
    try {
      if (!checkedKeys) {
        if (await updateKeys()) await showAll(currentBundle());
        checkedKeys = true;
      }
      await follow(signal, () => {
        opened = true;
        wait = 1000;
        setStatus({ connection: "open" });
        void flushOutbox();
      });
    } catch (error) {
      if (error instanceof UnlinkedError) return;
    }
    if (signal.aborted) return;
    setStatus({ connection: opened ? "connecting" : "lost" });
    await pause(wait, signal);
    wait = Math.min(wait * 2, MAX_WAIT_MS);
  }
}

/** One tab of the browser stays connected; the others get news from it. */
export function startSync(signal: AbortSignal): void {
  navigator.locks
    .request("lintumi:sync", { signal }, () => lead(signal))
    .catch(() => {});
}
