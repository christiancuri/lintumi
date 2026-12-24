/**
 * Two tabs can refresh at the same moment with the same token. The later one
 * is not a thief: for this long after the rotation it only gets a 409.
 */
export const REFRESH_GRACE_MS = 30_000;

/**
 * While nobody has used the new session, a second try most likely means that
 * the answer got lost. It only has to wait until it cannot be a second tab,
 * whose answer would replace the one the first tab is about to store.
 */
export const LOST_ANSWER_AFTER_MS = 10_000;

export interface PresentedToken {
  /** When it was swapped for a new one; null if it never was. */
  rotatedAt: number | null;
  /** Its answer was given up as lost, and another session took its place. */
  replaced: boolean;
  /** The session it was swapped for made no request and was not refreshed. */
  successorUnused: boolean;
}

/**
 * "rotate": give a new session. "concurrent": a 409, try again. "reused": two
 * holders of one session, and no way to tell which is the real device.
 */
export function judgeRefresh(
  token: PresentedToken,
  now: number,
): "rotate" | "concurrent" | "reused" {
  if (token.replaced) return "reused";
  if (token.rotatedAt === null) return "rotate";
  const age = now - token.rotatedAt;
  if (token.successorUnused) {
    return age <= LOST_ANSWER_AFTER_MS ? "concurrent" : "rotate";
  }
  return age <= REFRESH_GRACE_MS ? "concurrent" : "reused";
}
