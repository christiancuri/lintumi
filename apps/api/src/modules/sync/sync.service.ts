import type { Collection, Filter } from "mongodb";

import type {
  ChangesQuery,
  ChangesResponse,
  Contact,
  DeletedRecord,
  Message,
  PutContactsBody,
  PutMessagesBody,
  PutSimsBody,
  Sim,
} from "@lintumi/common";

import { Db } from "../../infra/db.ts";
import type { SyncedDoc } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";
import { AttachmentsService } from "../attachments/attachments.service.ts";
import { CommandsService } from "../commands/commands.service.ts";
import { EventsService } from "../events/events.service.ts";
import { writeRecords } from "./records.ts";
import type { WriteResult } from "./records.ts";

function announce(userId: string, { seq, changed }: WriteResult): number {
  if (changed) EventsService.changed(userId, seq);
  return seq;
}

export async function putMessages(
  userId: string,
  body: PutMessagesBody,
): Promise<number> {
  const result = await writeRecords(
    Db.data().messages,
    userId,
    body.messages.map(({ id, attachments: _, ...fields }) => ({ id, fields })),
    body.deleted,
    (session) => AttachmentsService.followMessages(userId, body, session),
  );
  return announce(userId, result);
}

export async function putContacts(
  userId: string,
  { contacts, deleted }: PutContactsBody,
): Promise<number> {
  const result = await writeRecords(
    Db.data().contacts,
    userId,
    contacts.map(({ id, ...fields }) => ({ id, fields })),
    deleted,
  );
  return announce(userId, result);
}

export async function putSims(
  userId: string,
  { sims, deleted }: PutSimsBody,
): Promise<number> {
  const result = await writeRecords(
    Db.data().sims,
    userId,
    sims.map(({ id, ...fields }) => ({ id, fields })),
    deleted,
  );
  return announce(userId, result);
}

export async function currentSeq(userId: string): Promise<number> {
  const user = await Db.data().users.findOne(
    { _id: userId },
    { projection: { seq: 1 } },
  );
  if (!user) throw new ApiError(401, "session_revoked");
  return user.seq;
}

function toRecord<Fields extends object>(
  doc: SyncedDoc<Fields>,
): DeletedRecord | (Fields & { id: string; seq: number }) {
  const { id, seq, fields } = doc;
  return fields ? { ...fields, id, seq } : { id, deleted: true, seq };
}

/**
 * One page of changes after `since`, in seq order.
 *
 * The counter is read first: everything numbered up to it is committed, so it
 * is a safe `since` for the next call. A record that changes while this runs
 * leaves the range and comes back later under its new, higher seq.
 */
export async function changes(
  userId: string,
  { since, limit }: ChangesQuery,
): Promise<ChangesResponse> {
  const c = Db.data();
  const until = await currentSeq(userId);

  // One more than the page, to know whether there is a next one.
  const read = async <Doc extends { userId: string; seq: number }>(
    collection: Collection<Doc>,
    filter: Filter<Doc>,
  ) =>
    collection
      .find(filter)
      .sort({ seq: 1 })
      .limit(limit + 1)
      .toArray();
  const range = { userId, seq: { $gt: since, $lte: until } };
  const [messages, contacts, sims, commands] = await Promise.all([
    read(c.messages, range),
    read(c.contacts, range),
    read(c.sims, range),
    read(c.commands, range),
  ]);

  const seqs = [...messages, ...contacts, ...sims, ...commands]
    .map((doc) => doc.seq)
    .sort((a, b) => a - b);
  const hasMore = seqs.length > limit;
  const last = hasMore ? (seqs[limit - 1] ?? until) : until;
  const inPage = (doc: { seq: number }) => doc.seq <= last;
  return {
    messages: messages
      .filter(inPage)
      .map((doc): Message | DeletedRecord => toRecord(doc)),
    contacts: contacts
      .filter(inPage)
      .map((doc): Contact | DeletedRecord => toRecord(doc)),
    sims: sims.filter(inPage).map((doc): Sim | DeletedRecord => toRecord(doc)),
    commands: commands.filter(inPage).map(CommandsService.toCommand),
    seq: last,
    hasMore,
  };
}

export * as SyncService from "./sync.service.ts";
