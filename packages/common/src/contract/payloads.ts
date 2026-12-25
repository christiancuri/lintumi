import { z } from "zod";

import { recordIdSchema, timestampSchema } from "./primitives.ts";
import { MAX_ATTACHMENT_BYTES } from "./sync.ts";

/** What the envelopes hold. Only clients ever see these. */

const slotSchema = z.union([z.literal(1), z.literal(2)]).nullable();

/** Names, so each client picks shades that suit it. Orange is kept for codes. */
export const simColorSchema = z.enum([
  "blue",
  "violet",
  "pink",
  "green",
  "gray",
]);
export type SimColor = z.infer<typeof simColorSchema>;

/** A line of the phone. It stays after its SIM is taken out: old texts name it. */
export const simPayloadSchema = z.object({
  /** Where it is now; null when it is not in the phone. */
  slot: slotSchema,
  /** The name the user gave it, like "Work". */
  label: z.string().nullable(),
  /** The carrier or, without one, the network it is on. */
  carrier: z.string().nullable(),
  /** From the SIM or typed by the user. Many SIMs do not say it. */
  number: z.string().nullable(),
  /** A color this client does not know becomes gray. */
  color: simColorSchema.catch("gray"),
});
export type SimPayload = z.infer<typeof simPayloadSchema>;

export const attachmentInfoSchema = z.object({
  id: recordIdSchema,
  mime: z.string(),
  name: z.string(),
  size: z.int().nonnegative().max(MAX_ATTACHMENT_BYTES),
});
export type AttachmentInfo = z.infer<typeof attachmentInfoSchema>;

export const messagePayloadSchema = z.object({
  addresses: z.array(z.string()),
  from: z.string().nullable(),
  body: z.string(),
  sim: slotSchema,
  /** The record of the line. Phones up to 0.3.0 leave it out. */
  simId: recordIdSchema.nullish(),
  commandId: z.uuid().optional(),
  attachments: z.array(attachmentInfoSchema).optional(),
});
export type MessagePayload = z.infer<typeof messagePayloadSchema>;

export const contactPayloadSchema = z.object({
  address: z.string(),
  name: z.string(),
});
export type ContactPayload = z.infer<typeof contactPayloadSchema>;

export const sendPayloadSchema = z.object({
  addresses: z.array(z.string()).min(1),
  body: z.string(),
  sim: slotSchema,
  /** The line to send with. It wins over `sim`, whose SIM may have changed. */
  simId: recordIdSchema.nullish(),
  attachments: z.array(attachmentInfoSchema).optional(),
});
export type SendPayload = z.infer<typeof sendPayloadSchema>;

export const markReadPayloadSchema = z.object({
  conversationId: recordIdSchema,
  upTo: timestampSchema,
});
export type MarkReadPayload = z.infer<typeof markReadPayloadSchema>;

export const deletePayloadSchema = z.union([
  z.object({ messageIds: z.array(recordIdSchema).min(1) }),
  z.object({ conversationId: recordIdSchema }),
]);
export type DeletePayload = z.infer<typeof deletePayloadSchema>;
