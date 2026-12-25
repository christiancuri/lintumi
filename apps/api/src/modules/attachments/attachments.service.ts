import { Binary } from "mongodb";
import type { ClientSession } from "mongodb";

import type { PutMessagesBody } from "@lintumi/common";

import type { Auth } from "../../infra/auth-hook.ts";
import { Db } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";

/** How long an attachment without a message stays. */
const UNLINKED_TTL_MS = 7 * 24 * 60 * 60 * 1000;

const unlinkedExpiry = () => new Date(Date.now() + UNLINKED_TTL_MS);

/**
 * Stores the ciphertext. The same id again replaces it. One from a linked
 * device is only there for the phone to send: the phone uploads its own copy.
 */
export async function put(
  { userId, kind }: Pick<Auth, "userId" | "kind">,
  id: string,
  epoch: number,
  data: Buffer,
): Promise<void> {
  // In a transaction only so that a deleted account gets nothing new.
  await Db.accountTransaction(userId, async ({ session }) => {
    await Db.data().attachments.updateOne(
      { _id: Db.recordKey(userId, id) },
      {
        $set: {
          userId,
          epoch,
          data: new Binary(data),
          createdAt: Date.now(),
          ...(kind !== "android" && { expiresAt: unlinkedExpiry() }),
        },
        ...(kind === "android" && { $unset: { expiresAt: "" } }),
      },
      { upsert: true, session },
    );
  });
}

/**
 * Ties attachments to the messages just written, and deletes those of the
 * deleted ones. A phone that names attachments names all it needs, so what it
 * left unnamed (from an older app, or an upload cut short) starts to expire.
 */
export async function followMessages(
  userId: string,
  { messages, deleted }: PutMessagesBody,
  session: ClientSession,
): Promise<void> {
  const { attachments } = Db.data();
  for (const { id: messageId, attachments: ids } of messages) {
    if (!ids?.length) continue;
    await attachments.updateMany(
      { _id: { $in: ids.map((id) => Db.recordKey(userId, id)) } },
      { $set: { messageId }, $unset: { expiresAt: "" } },
      { session },
    );
  }
  if (messages.some((message) => message.attachments)) {
    await attachments.updateMany(
      {
        userId,
        messageId: { $exists: false },
        expiresAt: { $exists: false },
      },
      { $set: { expiresAt: unlinkedExpiry() } },
      { session },
    );
  }
  if (deleted.length > 0) {
    await attachments.deleteMany(
      { userId, messageId: { $in: deleted } },
      { session },
    );
  }
}

export async function get(
  userId: string,
  id: string,
): Promise<{ epoch: number; data: Buffer }> {
  const doc = await Db.data().attachments.findOne({
    _id: Db.recordKey(userId, id),
  });
  if (!doc) throw new ApiError(404, "attachment_not_found");
  return { epoch: doc.epoch, data: Buffer.from(doc.data.value()) };
}

export * as AttachmentsService from "./attachments.service.ts";
