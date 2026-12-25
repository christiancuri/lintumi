import { openDB } from "idb";
import type { DBSchema, IDBPDatabase } from "idb";

import type {
  ChangesResponse,
  Command,
  Contact,
  CreateCommandBody,
  Message,
  Sim,
} from "@lintumi/common";

import { useClient } from "./store.ts";

/** A command the server may not have yet. Its payload is already encrypted. */
export interface OutboxRecord {
  id: string;
  body: CreateCommandBody;
  createdAt: number;
  /** Encrypted files that have to be on the server first. */
  uploads: { id: string; epoch: number; bytes: Uint8Array<ArrayBuffer> }[];
  cancelled: boolean;
  /** Why the server refused it; it is not tried again. */
  error: string | null;
}

/**
 * What this browser keeps. Records stay exactly as the server sent them, so a
 * copy of the disk shows no more than the server can see.
 */
interface Schema extends DBSchema {
  /** See vault.ts. */
  vault: { key: string; value: unknown };
  messages: { key: string; value: Message };
  contacts: { key: string; value: Contact };
  sims: { key: string; value: Sim };
  commands: { key: string; value: Command };
  outbox: { key: string; value: OutboxRecord };
  /** Ids of deleted messages, to not show the command that made one. */
  deleted: { key: string; value: string };
  /** Ids of failed commands that the user dismissed. */
  hidden: { key: string; value: string };
  state: { key: "cursor"; value: number };
}

const STORES = [
  "vault",
  "messages",
  "contacts",
  "sims",
  "commands",
  "outbox",
  "deleted",
  "hidden",
  "state",
] as const;

let opened: Promise<IDBPDatabase<Schema>> | undefined;

export function database(): Promise<IDBPDatabase<Schema>> {
  opened ??= openDB<Schema>("lintumi", 2, {
    upgrade(db, from, _to, tx) {
      if (from < 1) {
        for (const name of ["vault", "deleted", "hidden", "state"] as const) {
          db.createObjectStore(name);
        }
        for (const name of [
          "messages",
          "contacts",
          "commands",
          "outbox",
        ] as const) {
          db.createObjectStore(name, { keyPath: "id" });
        }
      }
      if (from < 2) {
        db.createObjectStore("sims", { keyPath: "id" });
        // A tab of 0.3.0 may have read past SIMs without keeping them, so
        // everything is read again, over what is here.
        void tx.objectStore("state").delete("cursor");
      }
    },
    /** A tab with the version before has it open. Goes on when it closes. */
    blocked() {
      useClient.setState({ link: "blocked" });
    },
  });
  return opened;
}

/** Saves one page of changes and the place to go on from, together. */
export async function saveChanges(changes: ChangesResponse): Promise<void> {
  const db = await database();
  const tx = db.transaction(
    ["messages", "contacts", "sims", "commands", "outbox", "deleted", "state"],
    "readwrite",
  );
  const messages = tx.objectStore("messages");
  const deleted = tx.objectStore("deleted");
  const contacts = tx.objectStore("contacts");
  const sims = tx.objectStore("sims");
  for (const record of changes.messages) {
    if ("deleted" in record) {
      void messages.delete(record.id);
      void deleted.put(record.id, record.id);
    } else {
      void messages.put(record);
      void deleted.delete(record.id);
    }
  }
  for (const record of changes.contacts) {
    if ("deleted" in record) void contacts.delete(record.id);
    else void contacts.put(record);
  }
  for (const record of changes.sims) {
    if ("deleted" in record) void sims.delete(record.id);
    else void sims.put(record);
  }
  for (const command of changes.commands) {
    void tx.objectStore("commands").put(command);
    void tx.objectStore("outbox").delete(command.id);
  }
  void tx.objectStore("state").put(changes.seq, "cursor");
  await tx.done;
}

/** Saves the server's answer about one command, unless a newer one is here. */
export async function saveCommand(command: Command): Promise<void> {
  const db = await database();
  const tx = db.transaction(["commands", "outbox"], "readwrite");
  const commands = tx.objectStore("commands");
  const known = await commands.get(command.id);
  if (!known || known.seq < command.seq) void commands.put(command);
  void tx.objectStore("outbox").delete(command.id);
  await tx.done;
}

/** Leaves nothing behind: keys, session and texts. */
export async function wipe(): Promise<void> {
  const db = await database();
  const tx = db.transaction(STORES, "readwrite");
  for (const name of STORES) void tx.objectStore(name).clear();
  await tx.done;
}
