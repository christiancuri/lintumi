import { publicKeySchema } from "../contract/primitives.ts";
import { fromBase64url, toBase64url } from "./base64url.ts";
import type { Bytes } from "./primitives.ts";

export const PAIRING_SECRET_BYTES = 32;

export interface PairingLink {
  pairingId: string;
  /** The new device's public key. */
  publicKey: string;
  /** Shown in the QR code only; the server must never see it. */
  secret: Bytes;
}

/** The text of the QR code. */
export function buildPairingLink(link: PairingLink): string {
  return `lintumi://link?id=${link.pairingId}&k=${link.publicKey}&s=${toBase64url(link.secret)}`;
}

/** Null when the text is not a complete lintumi link. */
export function parsePairingLink(text: string): PairingLink | null {
  const prefix = "lintumi://link?";
  if (!text.startsWith(prefix)) return null;
  const params = new URLSearchParams(text.slice(prefix.length));
  const pairingId = params.get("id") ?? "";
  const publicKey = params.get("k") ?? "";
  const secret = params.get("s") ?? "";
  if (
    !/^[A-Za-z0-9_-]{22}$/.test(pairingId) ||
    !publicKeySchema.safeParse(publicKey).success ||
    !/^[A-Za-z0-9_-]{43}$/.test(secret)
  ) {
    return null;
  }
  return { pairingId, publicKey, secret: fromBase64url(secret) };
}
