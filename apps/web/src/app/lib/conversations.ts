import type { AttachmentInfo } from "@lintumi/common";

import type { PhoneCommand, PhoneCommandState, TextMessage } from "./model.ts";
import {
  canReplyTo,
  formatAddress,
  isShortCode,
  learnCountry,
  normalizeAddress,
} from "./numbers.ts";
import { lineOf, linesInPhone, nameLines } from "./sims.ts";
import type { Line, SimRef } from "./sims.ts";
import type { ClientState } from "./store.ts";

/** Builds conversations from texts, contacts and what is on its way. */

const DAY_MS = 24 * 60 * 60 * 1000;
/** Long enough for the phone to report what a command did. */
const SETTLED_MS = 60 * 60 * 1000;
/** The server removes a command after this long, and does not say so. */
const COMMAND_KEPT_MS = 7 * DAY_MS;

/** How an outgoing text stands. "sent" always comes from the phone. */
export type TextStatus =
  | Exclude<PhoneCommandState, "accepted">
  | "sending"
  /** Asked for, but still on the phone. */
  | "deleting";

/** A text on the screen: a message, or a command that has none yet. */
export interface TextItem extends SimRef {
  id: string;
  messageId: string | null;
  commandId: string | null;
  outgoing: boolean;
  at: number;
  read: boolean;
  readable: boolean;
  from: string | null;
  body: string;
  /** Null when nothing says it, as in texts from phones up to 0.3.0. */
  line: Line | null;
  attachments: AttachmentInfo[];
  code: string | null;
  status: TextStatus | null;
  /** Who failed: null also when the server refused it. */
  failure: "phone" | "sim_missing" | null;
}

/** `sim` and `simId` are those of the newest text that says one. */
export interface Conversation extends SimRef {
  id: string;
  addresses: string[];
  title: string;
  /** Has a name in the phone's contacts. */
  known: boolean;
  /** Somebody, and not a company or an unknown number. */
  person: boolean;
  shortCode: boolean;
  canReply: boolean;
  items: TextItem[];
  last: TextItem;
  /** The code of the newest text, if that is what it brought. */
  code: string | null;
  unread: number;
  /** Time of the newest incoming text, to mark everything as read. */
  newestIncomingAt: number;
  /** The line of the newest text; null while there is only one. */
  line: Line | null;
  deleting: boolean;
}

export interface Person {
  name: string;
  address: string;
}

export interface Inbox {
  conversations: Conversation[];
  byId: ReadonlyMap<string, Conversation>;
  /** By normalized addresses, joined. */
  byAddresses: ReadonlyMap<string, Conversation>;
  /** Ids made here for conversations the phone gave another id. */
  aliases: ReadonlyMap<string, string>;
  people: Person[];
  /** The SIM of the newest text; null when the phone never said. */
  sim: 1 | 2 | null;
  /** By id, with those that were taken out of the phone. */
  lines: ReadonlyMap<string, Line>;
  /** Those that can send now. */
  inPhone: Line[];
}

export type InboxSource = Pick<
  ClientState,
  "texts" | "contacts" | "sims" | "commands" | "outbox" | "deleted" | "hidden"
>;

export function addressesKey(addresses: readonly string[]): string {
  return addresses.map(normalizeAddress).toSorted().join(",");
}

const isOver = (command: PhoneCommand) =>
  command.state === "failed" ||
  command.state === "expired" ||
  command.state === "uncertain";

/** Nobody will say how a command ended once the server has removed it. */
function settled(command: PhoneCommand, now: number): PhoneCommand {
  if (now - command.createdAt <= COMMAND_KEPT_MS) return command;
  switch (command.state) {
    case "waiting":
    case "queued":
      return { ...command, state: "expired" };
    case "accepted":
      return { ...command, state: "uncertain" };
    default:
      return command;
  }
}

function messageStatus(
  text: TextMessage,
  command: PhoneCommand | undefined,
): TextStatus | null {
  switch (text.status) {
    case "received":
      return null;
    case "pending":
      if (command?.state === "failed") return "failed";
      // The phone gave up on it without knowing how it ended. Expired: it did
      // start, as it has a message, but the command was removed before we knew.
      return command?.state === "uncertain" || command?.state === "expired"
        ? "uncertain"
        : "sending";
    default:
      return text.status;
  }
}

function failureOf(errorCode: string | null | undefined): TextItem["failure"] {
  return errorCode === "sim_missing" ? "sim_missing" : "phone";
}

/** The texts whose line is not that of the one before. */
export function lineChanges(items: readonly TextItem[]): ReadonlySet<TextItem> {
  const changes = new Set<TextItem>();
  let before: string | null = null;
  for (const item of items) {
    if (!item.line) continue;
    const now = item.line.id ?? item.line.name;
    if (before !== null && now !== before) changes.add(item);
    before = now;
  }
  return changes;
}

function commandItem(
  command: PhoneCommand,
  lines: ReadonlyMap<string, Line>,
  onServer: boolean,
): TextItem | null {
  if (command.action.type !== "send") return null;
  const { body, sim, simId = null, attachments } = command.action.payload;
  return {
    id: command.id,
    messageId: null,
    commandId: command.id,
    outgoing: true,
    at: command.createdAt,
    read: true,
    readable: true,
    from: null,
    body,
    sim,
    simId,
    line: lineOf({ sim, simId }, lines, true),
    attachments: attachments ?? [],
    code: null,
    status: command.state === "accepted" ? "sending" : command.state,
    failure:
      command.state === "failed" && onServer
        ? failureOf(command.errorCode)
        : null,
  };
}

/** What the commands under way change about the texts that are here. */
function readRequests(commands: readonly PhoneCommand[], now: number) {
  const readUpTo = new Map<string, number>();
  const texts = new Set<string>();
  const conversations = new Map<string, number>();
  for (const { state, createdAt, action } of commands) {
    if (state === "failed" || state === "expired" || state === "uncertain") {
      continue;
    }
    if (action.type === "mark_read") {
      const { conversationId, upTo } = action.payload;
      const known = readUpTo.get(conversationId) ?? 0;
      readUpTo.set(conversationId, Math.max(known, upTo));
    } else if (action.type === "delete") {
      // Done long ago and the text is still there: it was not deleted.
      if (state === "sent" && now - createdAt > SETTLED_MS) continue;
      if ("conversationId" in action.payload) {
        const { conversationId } = action.payload;
        const known = conversations.get(conversationId) ?? 0;
        conversations.set(conversationId, Math.max(known, createdAt));
      } else {
        for (const id of action.payload.messageIds) texts.add(id);
      }
    }
  }
  return { readUpTo, texts, conversations };
}

export function buildInbox(source: InboxSource, now = Date.now()): Inbox {
  const { texts, contacts, deleted, hidden } = source;
  // The server's word on a command wins over the outbox.
  const commands = [
    ...new Map([...source.outbox, ...source.commands]).values(),
  ].map((command) => settled(command, now));
  const requests = readRequests(commands, now);
  learnCountry(new Set([...texts.values()].flatMap((text) => text.addresses)));

  const lines = nameLines(source.sims.values());
  const people = [...contacts.values()].toSorted((a, b) =>
    a.name.localeCompare(b.name),
  );
  const names = new Map(
    people.map(({ address, name }) => [normalizeAddress(address), name]),
  );

  const groups = new Map<string, { addresses: string[]; items: TextItem[] }>();
  const idByAddresses = new Map<string, string>();
  const idByCommand = new Map<string, string>();
  const commandById = new Map(commands.map((item) => [item.id, item]));
  const commandByMessage = new Map(
    commands.flatMap((item) =>
      item.messageId ? [[item.messageId, item] as const] : [],
    ),
  );
  let sim: Inbox["sim"] = null;
  let simAt = 0;

  for (const text of texts.values()) {
    let group = groups.get(text.conversationId);
    if (!group) {
      group = { addresses: [], items: [] };
      groups.set(text.conversationId, group);
    }
    if (group.addresses.length === 0 && text.addresses.length > 0) {
      group.addresses = text.addresses;
      idByAddresses.set(addressesKey(text.addresses), text.conversationId);
    }
    const command = text.commandId
      ? commandById.get(text.commandId)
      : commandByMessage.get(text.id);
    const commandId = text.commandId ?? command?.id ?? null;
    if (commandId) idByCommand.set(commandId, text.conversationId);
    if (text.sim && text.at > simAt) {
      sim = text.sim;
      simAt = text.at;
    }
    const deletedFrom = requests.conversations.get(text.conversationId) ?? 0;
    const deleting = requests.texts.has(text.id) || text.at <= deletedFrom;
    const outgoing = text.direction === "out";
    const status = messageStatus(text, command);
    group.items.push({
      id: text.id,
      messageId: text.id,
      commandId,
      outgoing,
      at: text.at,
      read:
        outgoing ||
        text.read ||
        text.at <= (requests.readUpTo.get(text.conversationId) ?? 0),
      readable: text.readable,
      from: text.from,
      body: text.body,
      sim: text.sim,
      simId: text.simId,
      line: lineOf(text, lines, text.status === "pending"),
      attachments: text.attachments,
      code: text.code,
      status: deleting ? "deleting" : status,
      failure: status === "failed" ? failureOf(command?.errorCode) : null,
    });
  }

  const aliases = new Map<string, string>();
  for (const command of commands) {
    const { action } = command;
    const item = commandItem(command, lines, source.commands.has(command.id));
    if (!item || action.type !== "send") continue;
    const madeHere = action.conversationId;
    const real = idByCommand.get(command.id);
    if (real) {
      if (real !== madeHere) aliases.set(madeHere, real);
      continue;
    }
    if (hidden.has(command.id) || command.errorCode === "cancelled") continue;
    // Its message was deleted, or is older than what the phone syncs.
    if (
      !isOver(command) &&
      ((command.messageId && deleted.has(command.messageId)) ||
        ((command.state === "sent" || command.state === "delivered") &&
          now - command.createdAt > DAY_MS))
    ) {
      continue;
    }
    const { addresses } = action.payload;
    const id = idByAddresses.get(addressesKey(addresses)) ?? madeHere;
    if (id !== madeHere) aliases.set(madeHere, id);
    const group = groups.get(id) ?? { addresses, items: [] };
    group.items.push(item);
    groups.set(id, group);
  }

  const nameOf = (address: string) => names.get(normalizeAddress(address));
  const conversations = [...groups].flatMap(([id, { addresses, items }]) => {
    items.sort((a, b) => a.at - b.at);
    const last = items.at(-1);
    if (!last) return [];
    const [first = ""] = addresses;
    const incoming = items.filter((item) => !item.outgoing);
    const shortCode = addresses.length === 1 && isShortCode(first);
    const lastSim = items.findLast((item) => item.sim ?? item.simId);
    const known = addresses.some((address) => nameOf(address) !== undefined);
    const conversation: Conversation = {
      id,
      addresses,
      title: addresses
        .map((address) => nameOf(address) ?? formatAddress(address))
        .join(", "),
      known,
      person: known && !shortCode && canReplyTo(first),
      shortCode,
      canReply: addresses.length > 0 && addresses.every(canReplyTo),
      items,
      last,
      code: last.code,
      unread: incoming.filter((item) => !item.read).length,
      newestIncomingAt: incoming.at(-1)?.at ?? 0,
      sim: lastSim?.sim ?? null,
      simId: lastSim?.simId ?? null,
      line:
        lines.size > 1
          ? (items.findLast((item) => item.line)?.line ?? null)
          : null,
      deleting: items.every((item) => item.status === "deleting"),
    };
    return [conversation];
  });
  conversations.sort((a, b) => b.last.at - a.last.at);

  return {
    conversations,
    byId: new Map(conversations.map((item) => [item.id, item])),
    byAddresses: new Map(
      conversations.map((item) => [addressesKey(item.addresses), item]),
    ),
    aliases,
    people,
    sim,
    lines,
    inPhone: linesInPhone(lines),
  };
}
