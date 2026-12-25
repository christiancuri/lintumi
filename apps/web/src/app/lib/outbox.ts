import {
  EPOCH_HEADER,
  commandKind,
  commandSchema,
  randomBytes,
  sealAttachment,
  sealEnvelope,
  toBase64url,
} from "@lintumi/common";
import type {
  AttachmentInfo,
  CommandType,
  DeletePayload,
  MarkReadPayload,
  SendPayload,
} from "@lintumi/common";

import { currentBundle } from "./bundle.ts";
import type { TextItem } from "./conversations.ts";
import { database, saveCommand } from "./db.ts";
import type { OutboxRecord } from "./db.ts";
import { ApiError, isTemporary } from "./http.ts";
import { showOutbox, showRecords } from "./records.ts";
import { authorized } from "./session.ts";
import type { Line, SimRef } from "./sims.ts";
import { tellTabs } from "./tabs.ts";

/** How long the phone may take to carry out a command: the longest allowed. */
const TTL_MS = 24 * 60 * 60 * 1000;

const FIRST_RETRY_MS = 2000;
const MAX_RETRY_MS = 60_000;
let retry: ReturnType<typeof setTimeout> | undefined;
let retryWait = FIRST_RETRY_MS;

/** The outbox changed: every tab shows it again. */
async function announce(): Promise<void> {
  tellTabs({ type: "outbox" });
  await showOutbox(currentBundle());
}

async function enqueue(
  type: CommandType,
  payload: SendPayload | MarkReadPayload | DeletePayload,
  uploads: OutboxRecord["uploads"] = [],
): Promise<void> {
  const id = crypto.randomUUID();
  const createdAt = Date.now();
  const expiresAt = createdAt + TTL_MS;
  const envelope = await sealEnvelope(
    currentBundle(),
    commandKind(type, expiresAt),
    id,
    JSON.stringify(payload),
  );
  const db = await database();
  await db.put("outbox", {
    id,
    body: { id, type, payload: envelope, expiresAt },
    createdAt,
    uploads,
    cancelled: false,
    error: null,
  });
  await announce();
  void flushOutbox();
}

export interface NewText extends SimRef {
  addresses: string[];
  body: string;
  files: File[];
  /** Files of an earlier text, already on the server. */
  attachments?: AttachmentInfo[];
}

export async function sendText(
  text: NewText,
  uploads: OutboxRecord["uploads"] = [],
): Promise<void> {
  const attachments: AttachmentInfo[] = [...(text.attachments ?? [])];
  for (const file of text.files) {
    const id = toBase64url(randomBytes(16));
    const bytes = new Uint8Array(await file.arrayBuffer());
    const sealed = await sealAttachment(currentBundle(), id, bytes);
    uploads.push({ id, ...sealed });
    attachments.push({
      id,
      mime: file.type || "application/octet-stream",
      name: file.name,
      size: file.size,
    });
  }
  await enqueue(
    "send",
    {
      addresses: text.addresses,
      body: text.body,
      sim: text.sim,
      ...(text.simId && { simId: text.simId }),
      ...(attachments.length > 0 && { attachments }),
    },
    uploads,
  );
}

/**
 * The same text as a new command, in place of the one that did not go out,
 * with another line if one is given.
 */
export async function sendAgain(
  addresses: string[],
  item: Pick<
    TextItem,
    "body" | "sim" | "simId" | "attachments" | "commandId" | "messageId"
  >,
  line?: Line,
): Promise<void> {
  const db = await database();
  const { body, attachments, commandId, messageId } = item;
  const { sim, simId } = line ? { sim: line.slot, simId: line.id } : item;
  // Its files may never have reached the server.
  const record = commandId ? await db.get("outbox", commandId) : undefined;
  await sendText(
    { addresses, body, sim, simId, files: [], attachments },
    record?.uploads,
  );
  if (commandId && !messageId) await dismissText(commandId);
}

export async function markRead(payload: MarkReadPayload): Promise<void> {
  await enqueue("mark_read", payload);
}

export async function deleteOnPhone(payload: DeletePayload): Promise<void> {
  await enqueue("delete", payload);
}

/** Only works while the phone has not taken the text. */
export async function cancelText(id: string): Promise<void> {
  const db = await database();
  const record = await db.get("outbox", id);
  if (!record) {
    const response = await authorized(`/commands/${id}/cancel`, {
      method: "POST",
      json: {},
    });
    await store(await response.json());
    return;
  }
  // It may have reached the server without us knowing, so ask there too.
  await db.put("outbox", { ...record, cancelled: true });
  await announce();
  void flushOutbox();
}

/** Takes a text that was not sent off the screen, on this browser only. */
export async function dismissText(id: string): Promise<void> {
  const db = await database();
  await db.put("hidden", id, id);
  await db.delete("outbox", id);
  await announce();
}

async function store(answer: unknown): Promise<void> {
  const command = commandSchema.parse(answer);
  await saveCommand(command);
  const ids = { messages: [], contacts: [], sims: [], commands: [command.id] };
  tellTabs({ type: "records", ids });
  await showRecords(currentBundle(), ids);
}

async function deliver(record: OutboxRecord): Promise<void> {
  const db = await database();
  if (record.cancelled) {
    try {
      const response = await authorized(`/commands/${record.id}/cancel`, {
        method: "POST",
        json: {},
      });
      await store(await response.json());
    } catch (error) {
      if (isTemporary(error) || !(error instanceof ApiError)) throw error;
      // Never got there, or the phone was faster: the sync will show it.
      await db.delete("outbox", record.id);
      await announce();
    }
    return;
  }
  for (const { id, epoch, bytes } of record.uploads) {
    await authorized(`/attachments/${id}`, {
      method: "POST",
      bytes,
      headers: { [EPOCH_HEADER]: String(epoch) },
    });
  }
  const response = await authorized("/commands", {
    method: "POST",
    json: record.body,
  });
  await store(await response.json());
}

/** The event stream may live through a failure, so this has its own clock. */
function retryLater(): void {
  clearTimeout(retry);
  retry = setTimeout(() => void flushOutbox(), retryWait);
  retryWait = Math.min(retryWait * 2, MAX_RETRY_MS);
}

async function deliverAll(): Promise<void> {
  const db = await database();
  const records = await db.getAll("outbox");
  for (const { id } of records.toSorted((a, b) => a.createdAt - b.createdAt)) {
    // Read again: it may have been cancelled in the meantime.
    const record = await db.get("outbox", id);
    if (!record || record.error) continue;
    try {
      if (!record.cancelled && record.body.expiresAt <= Date.now()) {
        throw new ApiError(400, "invalid_expiry");
      }
      await deliver(record);
      retryWait = FIRST_RETRY_MS;
    } catch (error) {
      // Without a connection the others would fail too: keep the order.
      if (isTemporary(error)) {
        retryLater();
        return;
      }
      if (!(error instanceof ApiError)) return;
      await db.put("outbox", {
        ...record,
        error: error.code === "invalid_expiry" ? "expired" : error.code,
      });
      await announce();
    }
  }
}

/** Hands what is waiting to the server. Safe to repeat: ids do not change. */
export async function flushOutbox(): Promise<void> {
  await navigator.locks.request("lintumi:outbox", deliverAll);
}
