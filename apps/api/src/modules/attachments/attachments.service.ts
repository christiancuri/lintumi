import { Binary } from "mongodb";

import { Db } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";

/** Stores the ciphertext. The same id again replaces it. */
export async function put(
  userId: string,
  id: string,
  epoch: number,
  data: Buffer,
): Promise<void> {
  // In a transaction only so that a deleted account gets nothing new.
  await Db.accountTransaction(userId, async ({ session }) => {
    await Db.data().attachments.updateOne(
      { _id: Db.recordKey(userId, id) },
      {
        $set: { userId, epoch, data: new Binary(data), createdAt: Date.now() },
      },
      { upsert: true, session },
    );
  });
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
