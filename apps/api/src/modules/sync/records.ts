import { isDeepStrictEqual } from "node:util";

import type { ClientSession, Collection } from "mongodb";

import { Db } from "../../infra/db.ts";
import type { SyncedDoc } from "../../infra/db.ts";

export interface WriteResult {
  /** The account's last change number. */
  seq: number;
  changed: boolean;
}

/**
 * Upserts and deletes records, giving each its own new seq. One that is
 * already as asked keeps the seq it has. An id in both lists ends deleted.
 * `alongside` runs in the same transaction, also when nothing changed.
 */
export async function writeRecords<Fields extends object>(
  collection: Collection<SyncedDoc<Fields>>,
  userId: string,
  upserts: { id: string; fields: Fields }[],
  deleted: string[],
  alongside?: (session: ClientSession) => Promise<void>,
): Promise<WriteResult> {
  const wanted = new Map<string, Fields | null>();
  for (const { id, fields } of upserts) wanted.set(id, fields);
  for (const id of deleted) wanted.set(id, null);

  return Db.accountTransaction(userId, async (tx) => {
    await alongside?.(tx.session);
    const current = new Map<string, Fields | null>();
    const stored = collection.find<Pick<SyncedDoc<Fields>, "id" | "fields">>(
      { userId, id: { $in: [...wanted.keys()] } },
      { session: tx.session },
    );
    for await (const doc of stored) current.set(doc.id, doc.fields);

    const changes = [...wanted].filter(([id, fields]) =>
      // An unknown record needs no deletion.
      fields === null
        ? (current.get(id) ?? null) !== null
        : !isDeepStrictEqual(fields, current.get(id)),
    );
    if (changes.length === 0) return { seq: tx.user.seq, changed: false };

    const first = await tx.takeSeqs(changes.length);
    await collection.bulkWrite(
      changes.map(([id, fields], index) => ({
        updateOne: {
          filter: { _id: Db.recordKey(userId, id) },
          update: { $set: { userId, id, seq: first + index, fields } },
          upsert: true,
        },
      })),
      { session: tx.session, ordered: false },
    );
    return { seq: first + changes.length - 1, changed: true };
  });
}
