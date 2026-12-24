import { sessionSchema } from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { ApiError, NetworkError, request } from "./http.ts";
import type { RequestOptions } from "./http.ts";
import { loadSession, saveSession } from "./vault.ts";

/** This browser is not linked any more; what it kept has to go. */
export class UnlinkedError extends Error {
  override name = "UnlinkedError";
}

/** The server answers a repeated refresh token only after this long. */
const CONFLICT_WAIT_MS = 10_000;
const CONFLICT_TRIES = 4;

let current: Session | null = null;
let onUnlinked: () => void = () => {};

export function whenUnlinked(run: () => void): void {
  onUnlinked = run;
}

export function setSession(session: Session | null): void {
  current = session;
}

/**
 * Gets a new access token in place of `used`. One tab at a time: a refresh
 * token works once, so the others wait and take what the first one saved.
 */
async function refresh(used: string): Promise<Session> {
  return navigator.locks.request("lintumi:refresh", async () => {
    for (let tries = 0; tries < CONFLICT_TRIES; tries++) {
      const stored = await loadSession();
      if (!stored) throw new UnlinkedError();
      if (stored.accessToken !== used) return stored;
      const next = await swap(stored.refreshToken);
      if (next) {
        // Before anything uses it: from then on the old token is worthless.
        await saveSession(next);
        return next;
      }
      // An earlier answer got lost: the same token works again in a while.
      if ((await loadSession())?.accessToken === used) {
        await new Promise((resolve) => setTimeout(resolve, CONFLICT_WAIT_MS));
      }
    }
    // Not over: whoever asked tries again later.
    throw new NetworkError();
  });
}

/** Null when the server says that this token was swapped a moment ago. */
async function swap(refreshToken: string): Promise<Session | null> {
  try {
    const response = await request("/auth/refresh", {
      method: "POST",
      json: { refreshToken },
    });
    const body: unknown = await response.json().catch(() => {
      throw new NetworkError();
    });
    return sessionSchema.parse(body);
  } catch (error) {
    if (!(error instanceof ApiError)) throw error;
    if (error.status === 409) return null;
    if (error.status === 401) throw new UnlinkedError();
    throw error;
  }
}

/** A request as this device. */
export async function authorized(
  path: string,
  options: Omit<RequestOptions, "token"> = {},
): Promise<Response> {
  if (!current) throw new UnlinkedError();
  const token = current.accessToken;
  try {
    return await request(path, { ...options, token });
  } catch (error) {
    if (!(error instanceof ApiError) || error.status !== 401) throw error;
  }
  try {
    current = await refresh(token);
    return await request(path, { ...options, token: current.accessToken });
  } catch (error) {
    const unlinked =
      error instanceof UnlinkedError ||
      (error instanceof ApiError && error.status === 401);
    if (!unlinked) throw error;
    onUnlinked();
    throw new UnlinkedError();
  }
}
