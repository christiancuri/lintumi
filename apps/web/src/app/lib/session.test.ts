import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Session } from "@lintumi/common";

import { NetworkError } from "./http.ts";
import {
  UnlinkedError,
  authorized,
  setSession,
  whenUnlinked,
} from "./session.ts";

const vault = vi.hoisted(() => ({ session: null as Session | null }));
vi.mock("./vault.ts", () => ({
  loadSession: async () => vault.session,
  saveSession: async (session: Session) => {
    vault.session = session;
  },
}));

const UUID = "00000000-0000-4000-8000-000000000000";
const session = (name: string): Session => ({
  accessToken: `access-${name}`,
  refreshToken: `refresh-${name}`,
  user: { id: UUID, email: "someone@example.com" },
  device: {
    id: UUID,
    kind: "web",
    name: "Test",
    createdAt: 1,
    lastSeenAt: 1,
    current: true,
    pushEnabled: false,
  },
});
const failure = (status: number, code: string) =>
  Response.json({ error: { code, message: "" } }, { status });

/** Access tokens the server takes, and what it answers to each refresh. */
let valid: string;
let refreshes: (() => Response | Promise<Response>)[];
let sent: string[];
/** Whether the vault had the new session when it was first used. */
let storedFirst: boolean;
const unlinked = vi.fn<() => void>();

beforeEach(() => {
  vi.useFakeTimers();
  sent = [];
  unlinked.mockReset();
  whenUnlinked(unlinked);
  vault.session = session("old");
  setSession(vault.session);
  valid = "access-new";
  vi.stubGlobal("navigator", {
    locks: { request: (_name: string, run: () => unknown) => run() },
  });
  vi.stubGlobal("fetch", async (url: string, init: RequestInit) => {
    if (url.endsWith("/auth/refresh")) {
      if (typeof init.body === "string") sent.push(init.body);
      return refreshes.shift()?.() ?? failure(500, "internal");
    }
    const token = new Headers(init.headers).get("authorization");
    if (token === "Bearer access-new") {
      storedFirst = vault.session?.accessToken === "access-new";
    }
    return token === `Bearer ${valid}`
      ? Response.json({ ok: true })
      : failure(401, "token_expired");
  });
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe("refresh", () => {
  it("stores the new session before using it", async () => {
    refreshes = [() => Response.json(session("new"))];
    expect((await authorized("/me")).ok).toBe(true);
    expect(storedFirst).toBe(true);
  });

  it("sends the same token again 10 seconds after a 409", async () => {
    refreshes = [
      () => failure(409, "refresh_conflict"),
      () => Response.json(session("new")),
    ];
    const answer = authorized("/me");
    await vi.advanceTimersByTimeAsync(9_900);
    expect(sent).toHaveLength(1);
    await vi.advanceTimersByTimeAsync(200);
    expect((await answer).ok).toBe(true);
    expect(sent).toHaveLength(2);
    expect(sent[1]).toBe(sent[0]);
  });

  it("takes the session another tab stored, without waiting", async () => {
    refreshes = [
      () => {
        vault.session = session("new");
        return failure(409, "refresh_conflict");
      },
    ];
    expect((await authorized("/me")).ok).toBe(true);
    expect(sent).toHaveLength(1);
  });

  it.each([
    [
      "no answer",
      "NetworkError",
      () => Promise.reject(new TypeError("failed")),
    ],
    ["half an answer", "NetworkError", () => new Response('{"access')],
    ["a 5xx", "ApiError", () => failure(503, "internal")],
  ])("keeps the session after %s", async (_name, error, answer) => {
    refreshes = [answer];
    await expect(authorized("/me")).rejects.toMatchObject({ name: error });
    expect(vault.session).toEqual(session("old"));
    expect(unlinked).not.toHaveBeenCalled();
  });

  it("keeps the session when the 409 does not go away", async () => {
    const conflict = () => failure(409, "refresh_conflict");
    refreshes = Array.from({ length: 10 }, () => conflict);
    const answer = authorized("/me").catch((error: unknown) => error);
    await vi.advanceTimersByTimeAsync(60_000);
    expect(await answer).toBeInstanceOf(NetworkError);
    expect(unlinked).not.toHaveBeenCalled();
  });

  it("ends the session on a 401", async () => {
    refreshes = [() => failure(401, "invalid_refresh_token")];
    await expect(authorized("/me")).rejects.toThrow(UnlinkedError);
    expect(unlinked).toHaveBeenCalledOnce();
  });
});
