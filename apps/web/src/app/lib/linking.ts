import {
  PAIRING_SECRET_BYTES,
  buildPairingLink,
  claimedPairingSchema,
  createPairingResponseSchema,
  openWrappedBundle,
  pairContext,
  randomBytes,
} from "@lintumi/common";
import type { Session } from "@lintumi/common";

import { ApiError, isTemporary, request } from "./http.ts";
import { tellTabs } from "./tabs.ts";
import { deviceKey, saveBundle, saveDeviceKey, saveSession } from "./vault.ts";

const ASK_EVERY_MS = 2000;

export type LinkingStep =
  /** The text of the QR code. It holds the secret: never log it. */
  | { step: "scan"; link: string }
  | { step: "opening" }
  | { step: "expired" }
  /** The phone approved, but the answer got lost: only a new code helps. */
  | { step: "lost" }
  /** The answer does not match the QR code: not from the user's phone. */
  | { step: "refused" };

function sleep(ms: number, signal: AbortSignal): Promise<void> {
  return new Promise((resolve) => {
    const timer = setTimeout(resolve, ms);
    signal.addEventListener("abort", () => {
      clearTimeout(timer);
      resolve();
    });
  });
}

/** Null while the phone has not approved. An answer is given only once. */
async function claim(id: string, pollToken: string) {
  try {
    const response = await request(`/pairings/${id}/claim`, {
      method: "POST",
      json: { pollToken },
    });
    if (response.status === 202) return null;
    const body: unknown = await response.json().catch(() => null);
    return body === null ? "lost" : claimedPairingSchema.parse(body);
  } catch (error) {
    if (isTemporary(error)) return null;
    if (error instanceof ApiError && error.code === "pairing_used") {
      return "lost";
    }
    throw error;
  }
}

/** The new session is of no use without the key: give it back. */
async function giveUp({ accessToken }: Session): Promise<void> {
  await request("/auth/logout", { method: "POST", token: accessToken }).catch(
    () => {},
  );
}

/**
 * Shows a QR code and waits for the phone; docs/api.md, section 1. True when
 * this browser is linked. Throws when a QR code cannot be made.
 */
export async function linkBrowser(
  name: string,
  signal: AbortSignal,
  show: (step: LinkingStep) => void,
): Promise<boolean> {
  const device = await deviceKey();
  const secret = randomBytes(PAIRING_SECRET_BYTES);
  const created = await request("/pairings", {
    method: "POST",
    json: { publicKey: device.publicKey, kind: "web", name },
    signal,
  });
  const { id, pollToken, expiresAt } = createPairingResponseSchema.parse(
    await created.json(),
  );
  const link = { pairingId: id, publicKey: device.publicKey, secret };
  show({ step: "scan", link: buildPairingLink(link) });

  while (!signal.aborted) {
    await sleep(ASK_EVERY_MS, signal);
    if (signal.aborted) return false;
    let claimed: Awaited<ReturnType<typeof claim>>;
    try {
      claimed = await claim(id, pollToken);
    } catch (error) {
      if (!(error instanceof ApiError)) throw error;
      show({ step: "expired" });
      return false;
    }
    if (!claimed) {
      if (Date.now() < expiresAt) continue;
      show({ step: "expired" });
      return false;
    }
    if (claimed === "lost") {
      show({ step: "lost" });
      return false;
    }
    show({ step: "opening" });
    const bundle = await openWrappedBundle(
      device,
      claimed,
      pairContext(id, secret),
    ).catch(() => null);
    if (!bundle) {
      await giveUp(claimed.session);
      show({ step: "refused" });
      return false;
    }
    await saveDeviceKey(device);
    await saveBundle(bundle);
    await saveSession(claimed.session);
    tellTabs({ type: "linked" });
    return true;
  }
  return false;
}
