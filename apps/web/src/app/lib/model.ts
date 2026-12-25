import {
  commandKind,
  contactPayloadSchema,
  conversationIdText,
  deletePayloadSchema,
  markReadPayloadSchema,
  messagePayloadSchema,
  openEnvelope,
  recordId,
  sendPayloadSchema,
  simPayloadSchema,
} from "@lintumi/common";
import type {
  AccountBundle,
  AttachmentInfo,
  Command,
  CommandState,
  CommandType,
  Contact,
  ContactPayload,
  DeletePayload,
  MarkReadPayload,
  Message,
  SendPayload,
  Sim as SimRecord,
} from "@lintumi/common";

import { findCode } from "./code-detector.ts";
import type { OutboxRecord } from "./db.ts";
import { normalizeAddress } from "./numbers.ts";
import type { Sim } from "./sims.ts";

/** Decrypted records, in memory only. */

export interface TextMessage extends Omit<Message, "payload"> {
  /** False when this browser has no key for it. */
  readable: boolean;
  addresses: string[];
  from: string | null;
  body: string;
  sim: 1 | 2 | null;
  simId: string | null;
  commandId: string | null;
  attachments: AttachmentInfo[];
  code: string | null;
}

export type Action =
  | { type: "send"; payload: SendPayload; conversationId: string }
  | { type: "mark_read"; payload: MarkReadPayload }
  | { type: "delete"; payload: DeletePayload };

/** `waiting` and `cancelling` are commands the server has not answered yet. */
export type PhoneCommandState = CommandState | "waiting" | "cancelling";

export interface PhoneCommand {
  id: string;
  state: PhoneCommandState;
  errorCode: string | null;
  messageId: string | null;
  createdAt: number;
  action: Action;
}

/** Null for a wrong key and for contents that do not follow the contract. */
async function open<T>(
  read: () => Promise<string>,
  schema: { parse(value: unknown): T },
): Promise<T | null> {
  try {
    return schema.parse(JSON.parse(await read()));
  } catch {
    return null;
  }
}

export async function readMessage(
  bundle: AccountBundle,
  { payload, ...message }: Message,
): Promise<TextMessage> {
  const content = await open(
    () => openEnvelope(bundle, "message", message.id, payload),
    messagePayloadSchema,
  );
  const body = content?.body ?? "";
  return {
    ...message,
    readable: content !== null,
    addresses: content?.addresses ?? [],
    from: content?.from ?? null,
    body,
    sim: content?.sim ?? null,
    simId: content?.simId ?? null,
    commandId: content?.commandId ?? null,
    attachments: content?.attachments ?? [],
    code: message.direction === "in" ? findCode(body) : null,
  };
}

export async function readContact(
  bundle: AccountBundle,
  { id, payload }: Contact,
): Promise<ContactPayload | null> {
  return open(
    () => openEnvelope(bundle, "contact", id, payload),
    contactPayloadSchema,
  );
}

export async function readSim(
  bundle: AccountBundle,
  { id, payload }: SimRecord,
): Promise<Sim | null> {
  const content = await open(
    () => openEnvelope(bundle, "sim", id, payload),
    simPayloadSchema,
  );
  return content && { id, ...content };
}

/** The id the phone gives to a conversation with these people. */
export async function conversationIdOf(
  bundle: AccountBundle,
  addresses: readonly string[],
): Promise<string> {
  return recordId(
    bundle.convKey,
    conversationIdText(addresses.map(normalizeAddress)),
  );
}

async function readAction(
  bundle: AccountBundle,
  id: string,
  type: CommandType,
  expiresAt: number,
  envelope: string,
): Promise<Action | null> {
  const read = () =>
    openEnvelope(bundle, commandKind(type, expiresAt), id, envelope);
  if (type === "send") {
    const payload = await open(read, sendPayloadSchema);
    if (!payload) return null;
    const conversationId = await conversationIdOf(bundle, payload.addresses);
    return { type, payload, conversationId };
  }
  if (type === "mark_read") {
    const payload = await open(read, markReadPayloadSchema);
    return payload && { type, payload };
  }
  const payload = await open(read, deletePayloadSchema);
  return payload && { type, payload };
}

export async function readCommand(
  bundle: AccountBundle,
  command: Command,
): Promise<PhoneCommand | null> {
  const { id, type, expiresAt, payload } = command;
  const action = await readAction(bundle, id, type, expiresAt, payload);
  return (
    action && {
      id,
      state: command.state,
      errorCode: command.errorCode,
      messageId: command.messageId,
      createdAt: command.createdAt,
      action,
    }
  );
}

export async function readOutbox(
  bundle: AccountBundle,
  { id, body, createdAt, cancelled, error }: OutboxRecord,
): Promise<PhoneCommand | null> {
  const { type, expiresAt, payload } = body;
  const action = await readAction(bundle, id, type, expiresAt, payload);
  let state: PhoneCommandState = "waiting";
  if (error === "expired") state = "expired";
  else if (error) state = "failed";
  else if (cancelled) state = "cancelling";
  return (
    action && {
      id,
      state,
      errorCode: error,
      messageId: null,
      createdAt,
      action,
    }
  );
}
