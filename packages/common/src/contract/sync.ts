import { z } from "zod";

import { commandSchema } from "./commands.ts";
import {
  envelopeSchema,
  recordIdSchema,
  seqSchema,
  timestampSchema,
} from "./primitives.ts";

export const MAX_MESSAGES_PER_PUT = 200;
export const MAX_CONTACTS_PER_PUT = 500;
export const MAX_SIMS_PER_PUT = 50;
export const MAX_CHANGES_PER_PAGE = 500;
export const MAX_ATTACHMENT_BYTES = 5 * 1024 * 1024;
export const MAX_ATTACHMENTS_PER_MESSAGE = 100;

/** Request and response header with the key epoch of an attachment. */
export const EPOCH_HEADER = "x-lintumi-epoch";

export const messageStatusSchema = z.enum([
  "received",
  "pending",
  "sent",
  "delivered",
  "failed",
]);
export type MessageStatus = z.infer<typeof messageStatusSchema>;

export const messageInputSchema = z.object({
  id: recordIdSchema,
  conversationId: recordIdSchema,
  direction: z.enum(["in", "out"]),
  at: timestampSchema,
  read: z.boolean(),
  status: messageStatusSchema,
  payload: envelopeSchema.max(64 * 1024),
});
export type MessageInput = z.infer<typeof messageInputSchema>;

export const messageSchema = messageInputSchema.extend({ seq: seqSchema });
export type Message = z.infer<typeof messageSchema>;

export const contactInputSchema = z.object({
  id: recordIdSchema,
  payload: envelopeSchema.max(8 * 1024),
});
export type ContactInput = z.infer<typeof contactInputSchema>;

export const contactSchema = contactInputSchema.extend({ seq: seqSchema });
export type Contact = z.infer<typeof contactSchema>;

/** A line of the phone. Its fields are inside the envelope. */
export const simInputSchema = z.object({
  id: recordIdSchema,
  payload: envelopeSchema.max(8 * 1024),
});
export type SimInput = z.infer<typeof simInputSchema>;

export const simSchema = simInputSchema.extend({ seq: seqSchema });
export type Sim = z.infer<typeof simSchema>;

export const deletedRecordSchema = z.object({
  id: recordIdSchema,
  deleted: z.literal(true),
  seq: seqSchema,
});
export type DeletedRecord = z.infer<typeof deletedRecordSchema>;

/** What the phone sends: `attachments` stays on the server, for deleting them. */
export const putMessageSchema = messageInputSchema.extend({
  /** Ids of its attachments, already uploaded. Phones up to 0.3.0 leave it out. */
  attachments: z
    .array(recordIdSchema)
    .max(MAX_ATTACHMENTS_PER_MESSAGE)
    .optional(),
});
export type PutMessage = z.infer<typeof putMessageSchema>;

export const putMessagesBodySchema = z.object({
  messages: z.array(putMessageSchema).max(MAX_MESSAGES_PER_PUT),
  deleted: z.array(recordIdSchema).max(MAX_MESSAGES_PER_PUT),
});
export type PutMessagesBody = z.infer<typeof putMessagesBodySchema>;

export const putContactsBodySchema = z.object({
  contacts: z.array(contactInputSchema).max(MAX_CONTACTS_PER_PUT),
  deleted: z.array(recordIdSchema).max(MAX_CONTACTS_PER_PUT),
});
export type PutContactsBody = z.infer<typeof putContactsBodySchema>;

export const putSimsBodySchema = z.object({
  sims: z.array(simInputSchema).max(MAX_SIMS_PER_PUT),
  deleted: z.array(recordIdSchema).max(MAX_SIMS_PER_PUT),
});
export type PutSimsBody = z.infer<typeof putSimsBodySchema>;

/** Nothing to say yet; an object, so that fields can come later. */
export const resetSyncBodySchema = z.object({});
export type ResetSyncBody = z.infer<typeof resetSyncBodySchema>;

export const seqResponseSchema = z.object({ seq: seqSchema });
export type SeqResponse = z.infer<typeof seqResponseSchema>;

export const changesQuerySchema = z.object({
  since: z.coerce.number().pipe(seqSchema).default(0),
  limit: z.coerce
    .number()
    .pipe(z.int().min(1).max(MAX_CHANGES_PER_PAGE))
    .default(MAX_CHANGES_PER_PAGE),
});
export type ChangesQuery = z.infer<typeof changesQuerySchema>;

export const changesResponseSchema = z.object({
  messages: z.array(z.union([deletedRecordSchema, messageSchema])),
  contacts: z.array(z.union([deletedRecordSchema, contactSchema])),
  /** Servers up to 0.3.0 leave it out. */
  sims: z.array(z.union([deletedRecordSchema, simSchema])).default([]),
  commands: z.array(commandSchema),
  /** The `since` of the next call. */
  seq: seqSchema,
  hasMore: z.boolean(),
});
export type ChangesResponse = z.infer<typeof changesResponseSchema>;
