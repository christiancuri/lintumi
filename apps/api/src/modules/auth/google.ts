import { createRemoteJWKSet, errors, jwtVerify } from "jose";
import type { JWTPayload, JWTVerifyGetKey } from "jose";
import { z } from "zod";

import { emailSchema } from "@lintumi/common";

const ISSUERS = ["https://accounts.google.com", "accounts.google.com"];

const claimsSchema = z.object({
  sub: z.string().min(1).max(255),
  email: emailSchema,
  email_verified: z.literal(true),
  iat: z.number(),
});

export interface GoogleIdentity {
  /** Who it is. The email only says how to write to them. */
  sub: string;
  email: string;
  /** When Google made the token, in milliseconds. */
  issuedAt: number;
}

/** Google's public keys, fetched at the first use and then cached. */
export const googleKeys: JWTVerifyGetKey = createRemoteJWKSet(
  new URL("https://www.googleapis.com/oauth2/v3/certs"),
);

/** These say that Google's keys could not be read, not that a token is bad. */
function isKeyFailure(error: unknown): boolean {
  return (
    !(error instanceof errors.JOSEError) ||
    error instanceof errors.JWKSTimeout ||
    error instanceof errors.JWKSInvalid ||
    error.code === errors.JOSEError.code
  );
}

/** Null for a token that is not from Google, for us and still valid. */
export async function verifyGoogleIdToken(
  idToken: string,
  audience: string[],
  keys: JWTVerifyGetKey,
): Promise<GoogleIdentity | null> {
  let payload: JWTPayload;
  try {
    ({ payload } = await jwtVerify(idToken, keys, {
      algorithms: ["RS256"],
      issuer: ISSUERS,
      audience,
      requiredClaims: ["exp"],
      clockTolerance: 30,
    }));
  } catch (error) {
    if (isKeyFailure(error)) throw error;
    return null;
  }
  const claims = claimsSchema.safeParse(payload);
  if (!claims.success) return null;
  const { sub, email, iat } = claims.data;
  return { sub, email, issuedAt: iat * 1000 };
}
