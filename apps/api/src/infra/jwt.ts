import { SignJWT, errors, jwtVerify } from "jose";

import { Env } from "./env.ts";

export const ACCESS_TOKEN_TTL_SECONDS = 15 * 60;

const ALGORITHM = "HS256";
const ISSUER = "lintumi";
const secret = new TextEncoder().encode(Env.JWT_SECRET);

export interface AccessTokenClaims {
  userId: string;
  deviceId: string;
  /** Id of the refresh token that came with it. */
  sessionId: string;
}

export async function signAccessToken(
  claims: AccessTokenClaims,
): Promise<string> {
  return new SignJWT({ did: claims.deviceId })
    .setProtectedHeader({ alg: ALGORITHM, typ: "JWT" })
    .setSubject(claims.userId)
    .setJti(claims.sessionId)
    .setIssuer(ISSUER)
    .setIssuedAt()
    .setExpirationTime(`${ACCESS_TOKEN_TTL_SECONDS}s`)
    .sign(secret);
}

export type VerifiedToken =
  | { ok: true; claims: AccessTokenClaims }
  | { ok: false; expired: boolean };

export async function verifyAccessToken(token: string): Promise<VerifiedToken> {
  try {
    const { payload } = await jwtVerify(token, secret, {
      algorithms: [ALGORITHM],
      issuer: ISSUER,
    });
    const { sub, did, jti } = payload;
    if (!sub || typeof did !== "string" || !jti) {
      return { ok: false, expired: false };
    }
    return {
      ok: true,
      claims: { userId: sub, deviceId: did, sessionId: jti },
    };
  } catch (error) {
    return { ok: false, expired: error instanceof errors.JWTExpired };
  }
}
