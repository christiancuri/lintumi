import { z } from "zod";

import { seqSchema, timestampSchema } from "./primitives.ts";

/** Data of `event: change`. */
export const changeEventSchema = z.object({ seq: seqSchema });
export type ChangeEvent = z.infer<typeof changeEventSchema>;

/** Data of `event: phone`. */
export const phoneEventSchema = z.object({
  /** The phone has an event stream open right now. */
  online: z.boolean(),
  /** Null when the account has no phone. */
  lastSeenAt: timestampSchema.nullable(),
});
export type PhoneEvent = z.infer<typeof phoneEventSchema>;
