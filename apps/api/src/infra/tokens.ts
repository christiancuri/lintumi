import { createHash, randomBytes } from "node:crypto";

/** An opaque secret for a client. Only its hash is ever stored. */
export function createOpaqueToken(): string {
  return randomBytes(32).toString("base64url");
}

export function hashOpaqueToken(token: string): string {
  return createHash("sha256").update(token).digest("hex");
}
