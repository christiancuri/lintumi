import { describe, expect, it } from "vitest";

import { buildInbox, lineChanges } from "./conversations.ts";
import type { Action, PhoneCommand, TextMessage } from "./model.ts";
import type { Sim } from "./sims.ts";

const NOW = 1_800_000_000_000;
const MARINA = "+551155500118";

function text(id: string, more: Partial<TextMessage> = {}): TextMessage {
  return {
    id,
    conversationId: "marina",
    direction: "in",
    at: NOW - 1000,
    seq: 1,
    read: false,
    status: "received",
    readable: true,
    addresses: [MARINA],
    from: MARINA,
    body: id,
    sim: 1,
    simId: null,
    commandId: null,
    attachments: [],
    code: null,
    ...more,
  };
}

function command(
  id: string,
  state: PhoneCommand["state"],
  action: Partial<Action> = {},
  more: Partial<PhoneCommand> = {},
): PhoneCommand {
  return {
    id,
    state,
    errorCode: null,
    messageId: null,
    createdAt: NOW,
    action: {
      type: "send",
      payload: { addresses: [MARINA], body: id, sim: 1 },
      conversationId: "made-here",
      ...action,
    } as Action,
    ...more,
  };
}

const byId = <T extends { id: string }>(items: T[]) =>
  new Map(items.map((item) => [item.id, item]));

function inbox(
  texts: TextMessage[],
  commands: PhoneCommand[] = [],
  more: {
    outbox?: PhoneCommand[];
    hidden?: string[];
    deleted?: string[];
    sims?: Sim[];
  } = {},
) {
  return buildInbox(
    {
      texts: byId(texts),
      contacts: new Map([["c", { address: MARINA, name: "Marina Sales" }]]),
      sims: byId(more.sims ?? []),
      commands: byId(commands),
      outbox: byId(more.outbox ?? []),
      deleted: new Set(more.deleted),
      hidden: new Set(more.hidden),
    },
    NOW,
  );
}

const statuses = (built: ReturnType<typeof inbox>) =>
  built.conversations.flatMap(({ items }) =>
    items.map(({ id, status }) => [id, status]),
  );

describe("buildInbox", () => {
  it("groups texts, names them and counts unread ones", () => {
    const built = inbox([
      text("a", { at: 1 }),
      text("b", { at: 3, code: "7305" }),
      text("c", { at: 2, conversationId: "x", addresses: ["5550"] }),
    ]);
    expect(
      built.conversations.map(({ title, unread, code, person }) => ({
        title,
        unread,
        code,
        person,
      })),
    ).toEqual([
      { title: "Marina Sales", unread: 2, code: "7305", person: true },
      { title: "5550", unread: 1, code: null, person: false },
    ]);
  });

  it("shows a text that is on its way, never as sent", () => {
    const built = inbox(
      [text("a")],
      [command("q", "queued"), command("s", "accepted")],
      { outbox: [command("w", "waiting"), command("q", "waiting")] },
    );
    expect(built.conversations).toHaveLength(1);
    expect(statuses(built)).toEqual([
      ["a", null],
      ["w", "waiting"],
      ["q", "queued"],
      ["s", "sending"],
    ]);
    expect(built.aliases.get("made-here")).toBe("marina");
  });

  it("shows the message in place of its command", () => {
    const sent = text("m", {
      direction: "out",
      status: "sent",
      commandId: "q",
    });
    const built = inbox([sent], [command("q", "sent")]);
    expect(statuses(built)).toEqual([["m", "sent"]]);
  });

  it("does not trust a pending message whose command ended", () => {
    const pending = text("m", {
      direction: "out",
      status: "pending",
      commandId: "q",
    });
    expect(statuses(inbox([pending], [command("q", "uncertain")]))).toEqual([
      ["m", "uncertain"],
    ]);
    expect(statuses(inbox([pending], [command("q", "accepted")]))).toEqual([
      ["m", "sending"],
    ]);
  });

  it("does not wait for a command the server has removed", () => {
    const week = 7 * 24 * 60 * 60 * 1000;
    const status = (state: PhoneCommand["state"], age: number) =>
      statuses(
        inbox([], [command("q", state, {}, { createdAt: NOW - age })]),
      )[0]?.[1];
    expect(status("queued", week)).toBe("queued");
    expect(status("accepted", week)).toBe("sending");
    expect(status("waiting", week + 1)).toBe("expired");
    expect(status("queued", week + 1)).toBe("expired");
    expect(status("accepted", week + 1)).toBe("uncertain");
    expect(status("failed", week + 1)).toBe("failed");

    const pending = text("m", {
      direction: "out",
      status: "pending",
      commandId: "q",
    });
    const old = { createdAt: NOW - week - 1 };
    for (const state of ["queued", "accepted"] as const) {
      const built = inbox([pending], [command("q", state, {}, old)]);
      expect(statuses(built)).toEqual([["m", "uncertain"]]);
    }

    const remove = command(
      "d",
      "queued",
      { type: "delete", payload: { conversationId: "marina" } },
      old,
    );
    const before = text("a", { at: old.createdAt - 1 });
    expect(statuses(inbox([before], [remove]))).toEqual([["a", null]]);
  });

  it("shows a text that failed without a reason, before and after its message", () => {
    const failed = command("q", "failed");
    expect(statuses(inbox([], [failed]))).toEqual([["q", "failed"]]);
    for (const status of ["pending", "failed"] as const) {
      const message = text("m", { direction: "out", status, commandId: "q" });
      expect(statuses(inbox([message], [failed]))).toEqual([["m", "failed"]]);
    }
  });

  it("takes texts without a sender or a SIM", () => {
    const built = inbox([
      text("a", { from: null, sim: null, addresses: ["AURORA"] }),
    ]);
    expect(built.sim).toBeNull();
    expect(built.conversations[0]).toMatchObject({
      title: "AURORA",
      sim: null,
      canReply: false,
    });
  });

  it("leaves out cancelled, dismissed and deleted ones", () => {
    const built = inbox(
      [text("a")],
      [
        command("cancelled", "failed", {}, { errorCode: "cancelled" }),
        command("dismissed", "failed"),
        command("gone", "sent", {}, { messageId: "gone-message" }),
        command("old", "sent", {}, { createdAt: 0 }),
        command("kept", "expired"),
      ],
      { hidden: ["dismissed"], deleted: ["gone-message"] },
    );
    expect(statuses(built)).toEqual([
      ["a", null],
      ["kept", "expired"],
    ]);
  });

  it("follows read and delete requests until they fail", () => {
    const read = (state: PhoneCommand["state"]) =>
      command("r", state, {
        type: "mark_read",
        payload: { conversationId: "marina", upTo: NOW },
      });
    expect(inbox([text("a")], [read("queued")]).conversations[0]?.unread).toBe(
      0,
    );
    expect(inbox([text("a")], [read("failed")]).conversations[0]?.unread).toBe(
      1,
    );

    const remove = (state: PhoneCommand["state"]) =>
      command("d", state, {
        type: "delete",
        payload: { conversationId: "marina" },
      });
    const later = text("later", { at: NOW + 1 });
    expect(statuses(inbox([text("a"), later], [remove("queued")]))).toEqual([
      ["a", "deleting"],
      ["later", null],
    ]);
    expect(statuses(inbox([text("a")], [remove("expired")]))).toEqual([
      ["a", null],
    ]);
  });
});

describe("the lines of the phone", () => {
  const line = (id: string, slot: 1 | 2 | null): Sim => ({
    id,
    slot,
    label: id,
    carrier: null,
    number: null,
    color: "blue",
  });
  const sims = [line("home", 1), line("work", 2)];
  const via = (simId: string, sim: 1 | 2) => ({
    payload: { addresses: [MARINA], body: "", sim, simId },
  });

  it("says where a conversation arrived, and where that changed", () => {
    const texts = [
      text("a", { at: 1, simId: null }),
      text("b", { at: 2, simId: "home" }),
      text("c", { at: 3, simId: "home" }),
      text("d", { at: 4, simId: "work", sim: 2 }),
    ];
    const [conversation] = inbox(texts, [], { sims }).conversations;
    expect(conversation).toMatchObject({ simId: "work", line: { id: "work" } });
    const changes = [...lineChanges(conversation?.items ?? [])];
    expect(changes.map(({ id }) => id)).toEqual(["d"]);
  });

  it("does not name the only one, nor those of old phones", () => {
    const one = inbox([text("a", { simId: "home" })], [], {
      sims: sims.slice(0, 1),
    });
    expect(one.conversations[0]?.line).toBeNull();
    for (const known of [[], sims]) {
      const old = inbox([text("a")], [], { sims: known }).conversations[0];
      expect(old).toMatchObject({ sim: 1, simId: null, line: null });
      expect(old?.last.line).toBeNull();
    }
  });

  it("says which one failed, and not when the server refused the text", () => {
    const failed = command("q", "failed", via("work", 2));
    const last = (built: ReturnType<typeof inbox>) =>
      built.conversations[0]?.last;
    expect(last(inbox([], [failed], { sims }))).toMatchObject({
      failure: "phone",
      line: { id: "work" },
    });
    const missing = { ...failed, errorCode: "sim_missing" };
    const gone = [line("home", 1), line("work", null)];
    expect(last(inbox([], [missing], { sims: gone }))).toMatchObject({
      failure: "sim_missing",
      line: { id: "work" },
    });
    expect(last(inbox([], [], { sims, outbox: [failed] }))).toMatchObject({
      status: "failed",
      failure: null,
    });
  });
});
