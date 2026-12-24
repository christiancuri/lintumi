import type { JWTVerifyGetKey } from "jose";

import { Env } from "../../infra/env.ts";
import { ApiError } from "../../infra/http.ts";
import { googleKeys, verifyGoogleIdToken } from "./google.ts";
import type { GoogleIdentity } from "./google.ts";

let keys = googleKeys;

/** Only for tests, which sign their own tokens. */
export function use(next: JWTVerifyGetKey): void {
  keys = next;
}

/** Null when the token is no good. */
export async function identify(
  idToken: string,
): Promise<GoogleIdentity | null> {
  if (Env.GOOGLE_CLIENT_IDS.length === 0) {
    throw new ApiError(403, "google_disabled");
  }
  return verifyGoogleIdToken(idToken, Env.GOOGLE_CLIENT_IDS, keys);
}

export * as GoogleService from "./google.service.ts";
