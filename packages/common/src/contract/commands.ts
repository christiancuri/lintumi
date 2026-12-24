import { z } from "zod";

import {
  envelopeSchema,
  recordIdSchema,
  seqSchema,
  timestampSchema,
} from "./primitives.ts";

/** A command may expire at most this far ahead. */
export const COMMAND_MAX_TTL_MS = 24 * 60 * 60 * 1000;

/** `GET /commands/pending` answers at most this many. */
export const PENDING_COMMANDS_LIMIT = 500;

export const commandTypeSchema = z.enum(["send", "mark_read", "delete"]);
export type CommandType = z.infer<typeof commandTypeSchema>;

export const commandStateSchema = z.enum([
  "queued",
  "accepted",
  "sent",
  "delivered",
  "failed",
  "expired",
  "uncertain",
]);
export type CommandState = z.infer<typeof commandStateSchema>;

export const commandErrorCodeSchema = z.string().regex(/^[a-z0-9_]{1,64}$/);

/**
 * Lower case only (Swift makes upper-case ones): the id is part of what the
 * envelope authenticates, so it must stay exactly as the sender wrote it.
 */
export const commandIdSchema = z.uuid().regex(/^[0-9a-f-]+$/);

export const commandSchema = z.object({
  id: z.uuid(),
  type: commandTypeSchema,
  payload: envelopeSchema,
  state: commandStateSchema,
  errorCode: commandErrorCodeSchema.nullable(),
  messageId: recordIdSchema.nullable(),
  createdAt: timestampSchema,
  expiresAt: timestampSchema,
  /** The device that created it. */
  deviceId: z.uuid(),
  seq: seqSchema,
});
export type Command = z.infer<typeof commandSchema>;

export const createCommandBodySchema = z.object({
  id: commandIdSchema,
  type: commandTypeSchema,
  payload: envelopeSchema.max(64 * 1024),
  expiresAt: timestampSchema,
});
export type CreateCommandBody = z.infer<typeof createCommandBodySchema>;

export const commandStateBodySchema = z.object({
  state: commandStateSchema.exclude(["queued"]),
  errorCode: commandErrorCodeSchema.optional(),
  messageId: recordIdSchema.optional(),
});
export type CommandStateBody = z.infer<typeof commandStateBodySchema>;

export const pendingCommandsResponseSchema = z.object({
  commands: z.array(commandSchema),
});
export type PendingCommandsResponse = z.infer<
  typeof pendingCommandsResponseSchema
>;

const NEXT_STATES: Record<CommandState, readonly CommandState[]> = {
  queued: ["accepted", "sent", "delivered", "failed", "expired", "uncertain"],
  accepted: ["sent", "delivered", "failed", "expired", "uncertain"],
  // A delivery report can still say that the text did not arrive.
  sent: ["delivered", "failed"],
  delivered: [],
  failed: [],
  expired: [],
  uncertain: [],
};

/** Whether a command may move from `from` to `to`. Repeats are not moves. */
export function canMoveCommand(
  type: CommandType,
  from: CommandState,
  to: CommandState,
): boolean {
  if (type !== "send" && (from === "sent" || to === "delivered")) return false;
  return NEXT_STATES[from].includes(to);
}
