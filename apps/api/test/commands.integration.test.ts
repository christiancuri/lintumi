import { randomUUID } from "node:crypto";

import { afterAll, beforeAll, describe, expect, it } from "vitest";

import {
  changesResponseSchema,
  commandSchema,
  pendingCommandsResponseSchema,
} from "@lintumi/common";
import type { Command, CommandStateBody, Session } from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import { CommandsService } from "../src/modules/commands/commands.service.ts";
import { noPush } from "../src/modules/push/push-sender.ts";
import { PushService } from "../src/modules/push/push.service.ts";
import { TestApi, commandInput, errorOf } from "./harness.ts";

let api: TestApi;
beforeAll(async () => {
  api = await TestApi.start();
});
afterAll(async () => {
  await api.stop();
});

async function account(): Promise<{ phone: Session; web: Session }> {
  const phone = await api.register();
  return { phone, web: await api.link(phone) };
}

const setState = (as: Session, id: string, body: CommandStateBody) =>
  api.call("POST", `/commands/${id}/state`, { as, body });

const pending = async (phone: Session) =>
  pendingCommandsResponseSchema
    .parse((await api.call("GET", "/commands/pending", { as: phone })).body)
    .commands.map((command) => command.id);

async function makeOverdue(command: Command) {
  await Db.data().commands.updateOne(
    { id: command.id },
    { $set: { expiresAt: Date.now() - 1 } },
  );
}

describe("creating commands", () => {
  it("stores a command once, however often it arrives", async () => {
    const { phone, web } = await account();
    const body = commandInput();
    const answers = await Promise.all(
      [1, 2, 3, 4, 5].map(() =>
        api.call("POST", "/commands", { as: web, body }),
      ),
    );
    expect(
      answers.map((answer) => answer.status).toSorted((a, b) => a - b),
    ).toEqual([200, 200, 200, 200, 201]);
    const commands = answers.map((answer) => commandSchema.parse(answer.body));
    expect(new Set(commands.map((command) => command.seq)).size).toBe(1);
    expect(commands[0]).toMatchObject({
      state: "queued",
      deviceId: web.device.id,
    });
    expect(await pending(phone)).toEqual([body.id]);
  });

  it("refuses another body under the same id", async () => {
    const { web } = await account();
    const body = commandInput();
    await api.call("POST", "/commands", { as: web, body });
    for (const change of [
      { type: "delete" },
      { payload: commandInput().payload },
      { expiresAt: body.expiresAt + 1 },
    ]) {
      const answer = await api.call("POST", "/commands", {
        as: web,
        body: { ...body, ...change },
      });
      expect(errorOf(answer)).toEqual([409, "command_conflict"]);
    }
  });

  it("refuses an upper-case id, which would not decrypt later", async () => {
    const { web } = await account();
    const answer = await api.call("POST", "/commands", {
      as: web,
      body: commandInput({ id: randomUUID().toUpperCase() }),
    });
    expect(errorOf(answer)).toEqual([400, "invalid_request"]);
  });

  it("wants an expiry within the next 24 hours", async () => {
    const { web } = await account();
    for (const expiresAt of [Date.now() - 1, Date.now() + 25 * 3_600_000]) {
      const answer = await api.call("POST", "/commands", {
        as: web,
        body: commandInput({ expiresAt }),
      });
      expect(errorOf(answer)).toEqual([400, "invalid_expiry"]);
    }
  });

  it("lists pending commands oldest first", async () => {
    const { phone, web } = await account();
    const ids: string[] = [];
    for (let i = 0; i < 5; i++) ids.push((await api.sendCommand(web)).id);
    // Accepting gives a new seq, which must not change the order.
    await setState(phone, ids[0] ?? "", { state: "accepted" });
    await setState(phone, ids[2] ?? "", { state: "sent" });
    expect(await pending(phone)).toEqual(ids.filter((_, i) => i !== 2));
  });

  it("wakes the phone, and forgets a dead push token", async () => {
    const { phone, web } = await account();
    const tokens: string[] = [];
    PushService.use({
      wake: async (token) => {
        tokens.push(token);
        return "unregistered";
      },
    });
    try {
      const put = await api.call("PUT", "/devices/me/push", {
        as: phone,
        body: { token: "push-token" },
      });
      expect(put.status).toBe(204);
      await api.sendCommand(web);
      await expect
        .poll(() =>
          Db.data().devices.countDocuments({
            _id: phone.device.id,
            pushToken: { $exists: true },
          }),
        )
        .toBe(0);
      expect(tokens).toEqual(["push-token"]);
    } finally {
      PushService.use(noPush);
    }
  });
});

describe("command states", () => {
  it("only move forward; a repeat changes nothing", async () => {
    const { phone, web } = await account();
    const { id } = await api.sendCommand(web);
    const move = async (body: CommandStateBody) => {
      const answer = await setState(phone, id, body);
      expect(answer.status).toBe(200);
      return commandSchema.parse(answer.body);
    };
    const accepted = await move({ state: "accepted" });
    expect(await move({ state: "accepted" })).toEqual(accepted);
    const sent = await move({ state: "sent", messageId: "m1" });
    expect(sent.seq).toBeGreaterThan(accepted.seq);
    expect(errorOf(await setState(phone, id, { state: "accepted" }))).toEqual([
      409,
      "invalid_transition",
    ]);
    expect(await move({ state: "delivered" })).toMatchObject({
      state: "delivered",
      messageId: "m1",
    });
    expect(errorOf(await setState(phone, id, { state: "failed" }))).toEqual([
      409,
      "invalid_transition",
    ]);
  });

  it("end in sent for mark_read", async () => {
    const { phone, web } = await account();
    const { id } = await api.sendCommand(web, { type: "mark_read" });
    expect((await setState(phone, id, { state: "sent" })).status).toBe(200);
    expect(errorOf(await setState(phone, id, { state: "delivered" }))).toEqual([
      409,
      "invalid_transition",
    ]);
  });

  it("belong to the phone", async () => {
    const { web } = await account();
    const { id } = await api.sendCommand(web);
    expect(errorOf(await setState(web, id, { state: "accepted" }))).toEqual([
      403,
      "forbidden",
    ]);
  });

  it("cancel only from queued", async () => {
    const { phone, web } = await account();
    const cancel = (id: string) =>
      api.call("POST", `/commands/${id}/cancel`, { as: web });
    const first = await api.sendCommand(web);
    for (let i = 0; i < 2; i++) {
      expect(await cancel(first.id)).toMatchObject({
        status: 200,
        body: { state: "failed", errorCode: "cancelled" },
      });
    }
    expect(
      errorOf(await setState(phone, first.id, { state: "accepted" })),
    ).toEqual([409, "invalid_transition"]);

    const second = await api.sendCommand(web);
    await setState(phone, second.id, { state: "accepted" });
    expect(errorOf(await cancel(second.id))).toEqual([
      409,
      "invalid_transition",
    ]);
  });

  it("cancel and accept never both win", async () => {
    const { phone, web } = await account();
    for (let i = 0; i < 10; i++) {
      const { id } = await api.sendCommand(web);
      const answers = await Promise.all([
        setState(phone, id, { state: "accepted" }),
        api.call("POST", `/commands/${id}/cancel`, { as: web }),
      ]);
      expect(
        answers.map((answer) => answer.status).toSorted((a, b) => a - b),
      ).toEqual([200, 409]);
    }
  });
});

describe("command expiry", () => {
  it("expires what the phone never took, and tells the clients", async () => {
    const { phone, web } = await account();
    const overdue = await api.sendCommand(web);
    const taken = await api.sendCommand(web);
    const fresh = await api.sendCommand(web);
    await setState(phone, taken.id, { state: "accepted" });
    await makeOverdue(overdue);
    await makeOverdue(taken);
    expect(await pending(phone)).toEqual([taken.id, fresh.id]);

    await CommandsService.expireDue();
    const { commands } = changesResponseSchema.parse(
      (await api.call("GET", "/sync/changes", { as: web })).body,
    );
    const states = new Map(commands.map(({ id, state }) => [id, state]));
    expect(states.get(overdue.id)).toBe("expired");
    expect(states.get(taken.id)).toBe("accepted");
    expect(states.get(fresh.id)).toBe("queued");
    expect(commands.at(-1)?.id).toBe(overdue.id);
  });

  it("does not let a late phone accept, even before the sweep", async () => {
    const { phone, web } = await account();
    const command = await api.sendCommand(web);
    await makeOverdue(command);
    expect(
      errorOf(await setState(phone, command.id, { state: "accepted" })),
    ).toEqual([409, "invalid_transition"]);
    expect(await Db.data().commands.findOne({ id: command.id })).toMatchObject({
      state: "expired",
    });
  });
});

describe("another account", () => {
  it("cannot see or touch a command", async () => {
    const { web } = await account();
    const other = await account();
    const command = await api.sendCommand(web);
    expect(
      errorOf(await setState(other.phone, command.id, { state: "accepted" })),
    ).toEqual([404, "command_not_found"]);
    expect(
      errorOf(
        await api.call("POST", `/commands/${command.id}/cancel`, {
          as: other.web,
        }),
      ),
    ).toEqual([404, "command_not_found"]);
    expect(await pending(other.phone)).toEqual([]);

    // The same id in another account is another command.
    const twin = await api.sendCommand(other.web, { id: command.id });
    expect(twin.deviceId).toBe(other.web.device.id);
    expect(
      errorOf(await setState(other.phone, randomUUID(), { state: "sent" })),
    ).toEqual([404, "command_not_found"]);
  });
});
