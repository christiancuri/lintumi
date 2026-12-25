import type { AccountBundle } from "@lintumi/common";

import { database } from "./db.ts";
import {
  readCommand,
  readContact,
  readMessage,
  readOutbox,
  readSim,
} from "./model.ts";
import { learnCountry } from "./numbers.ts";
import { patched, useClient } from "./store.ts";

/** Moves records from IndexedDB, encrypted, to the store, readable. */

const CHUNK = 400;

export interface RecordIds {
  messages: string[];
  contacts: string[];
  sims: string[];
  commands: string[];
}

async function showMessages(bundle: AccountBundle, ids: string[]) {
  const db = await database();
  const tx = db.transaction("messages");
  const records = await Promise.all(ids.map((id) => tx.store.get(id)));
  const read = await Promise.all(
    records.map(async (record) => record && readMessage(bundle, record)),
  );
  learnCountry(read.flatMap((text) => text?.addresses ?? []));
  useClient.setState(({ texts, deleted }) => {
    const gone = new Set(deleted);
    ids.forEach((id, i) => (read[i] ? gone.delete(id) : gone.add(id)));
    return {
      texts: patched(
        texts,
        ids.map((id, i) => [id, read[i] ?? null] as const),
      ),
      deleted: gone,
    };
  });
}

async function showContacts(bundle: AccountBundle, ids: string[]) {
  const db = await database();
  const entries = await Promise.all(
    ids.map(async (id) => {
      const record = await db.get("contacts", id);
      return [id, record ? await readContact(bundle, record) : null] as const;
    }),
  );
  useClient.setState(({ contacts }) => ({
    contacts: patched(contacts, entries),
  }));
}

async function showSims(bundle: AccountBundle, ids: string[]) {
  const db = await database();
  const entries = await Promise.all(
    ids.map(async (id) => {
      const record = await db.get("sims", id);
      return [id, record ? await readSim(bundle, record) : null] as const;
    }),
  );
  useClient.setState(({ sims }) => ({ sims: patched(sims, entries) }));
}

async function showCommands(bundle: AccountBundle, ids: string[]) {
  const db = await database();
  const entries = await Promise.all(
    ids.map(async (id) => {
      const record = await db.get("commands", id);
      return [id, record ? await readCommand(bundle, record) : null] as const;
    }),
  );
  useClient.setState(({ commands }) => ({
    commands: patched(commands, entries),
  }));
}

/** What is waiting to be sent, and what the user dismissed. */
export async function showOutbox(bundle: AccountBundle): Promise<void> {
  const db = await database();
  const [records, hidden] = await Promise.all([
    db.getAll("outbox"),
    db.getAllKeys("hidden"),
  ]);
  const read = await Promise.all(
    records.map((record) => readOutbox(bundle, record)),
  );
  useClient.setState({
    outbox: new Map(read.flatMap((item) => (item ? [[item.id, item]] : []))),
    hidden: new Set(hidden),
  });
}

export async function showRecords(
  bundle: AccountBundle,
  ids: RecordIds,
): Promise<void> {
  if (ids.contacts.length > 0) await showContacts(bundle, ids.contacts);
  if (ids.sims.length > 0) await showSims(bundle, ids.sims);
  if (ids.messages.length > 0) await showMessages(bundle, ids.messages);
  if (ids.commands.length > 0) await showCommands(bundle, ids.commands);
  await showOutbox(bundle);
}

/** Everything, the newest texts first. */
export async function showAll(bundle: AccountBundle): Promise<void> {
  const db = await database();
  const [messages, contacts, sims, commands, deleted] = await Promise.all([
    db.getAll("messages"),
    db.getAllKeys("contacts"),
    db.getAllKeys("sims"),
    db.getAllKeys("commands"),
    db.getAllKeys("deleted"),
  ]);
  useClient.setState({ deleted: new Set(deleted) });
  await showContacts(bundle, contacts);
  await showSims(bundle, sims);
  const ids = messages.toSorted((a, b) => b.at - a.at).map(({ id }) => id);
  for (let i = 0; i < ids.length; i += CHUNK) {
    await showMessages(bundle, ids.slice(i, i + CHUNK));
    useClient.setState({ ready: true });
  }
  await showCommands(bundle, commands);
  await showOutbox(bundle);
}
