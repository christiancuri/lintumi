import { z } from "zod";

import { recordIdSchema, timestampSchema } from "./primitives.ts";
import { MAX_ATTACHMENT_BYTES } from "./sync.ts";

/** What the envelopes hold. Only clients ever see these. */

const simSchema = z.union([z.literal(1), z.literal(2)]).nullable();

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
  sim: simSchema,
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
  sim: simSchema,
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
