import { deviceKeySchema, openRotatedBundle } from "@lintumi/common";
import type { AccountBundle } from "@lintumi/common";

import { ApiError } from "./http.ts";
import { authorized } from "./session.ts";
import { deviceKey, loadSession, saveBundle } from "./vault.ts";

/**
 * A rotation arrives through the server without anything that proves it came
 * from the phone. What proves it: it holds the secrets this device already
 * has, which the server never saw. Without this check the server could hand
 * out a key of its own and read what this browser sends.
 */
export function continues(old: AccountBundle, next: AccountBundle): boolean {
  return (
    next.epoch > old.epoch &&
    next.convKey === old.convKey &&
    Object.entries(old.keys).every(([epoch, key]) => next.keys[epoch] === key)
  );
}

/**
 * The bundle after the phone's last rotation; the same one if none is new.
 * Null for one that has to be refused.
 */
export async function fetchBundle(
  old: AccountBundle,
): Promise<AccountBundle | null> {
  const session = await loadSession();
  if (!session) return old;
  let response: Response;
  try {
    response = await authorized("/keys/me");
  } catch (error) {
    if (error instanceof ApiError && error.code === "no_key") return old;
    throw error;
  }
  const key = deviceKeySchema.parse(await response.json());
  if (key.epoch <= old.epoch) return old;
  const next = await openRotatedBundle(
    await deviceKey(),
    session.device.id,
    key,
  ).catch(() => null);
  if (!next || !continues(old, next)) return null;
  await saveBundle(next);
  return next;
}
