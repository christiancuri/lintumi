import { fromBase64url, toBase64url } from "./base64url.ts";
import { utf8 } from "./primitives.ts";

/**
 * Record ids: an HMAC, so the server cannot tell whose conversation it holds.
 * Addresses must already be normalized (see docs/api.md, section 1).
 */

function compareUtf8(a: string, b: string): number {
  const left = utf8(a);
  const right = utf8(b);
  const shared = Math.min(left.length, right.length);
  for (let i = 0; i < shared; i++) {
    const difference = (left[i] ?? 0) - (right[i] ?? 0);
    if (difference !== 0) return difference;
  }
  return left.length - right.length;
}

export function conversationIdText(addresses: readonly string[]): string {
  return `conv|${addresses.toSorted(compareUtf8).join(",")}`;
}

export function messageIdText(
  installId: string,
  provider: "sms" | "mms",
  rowId: number | string,
): string {
  return `msg|${installId}|${provider}|${rowId}`;
}

export function contactIdText(address: string): string {
  return `contact|${address}`;
}

/** `subscriptionId` is Android's number for the line, never reused on a phone. */
export function simIdText(
  installId: string,
  subscriptionId: number | string,
): string {
  return `sim|${installId}|${subscriptionId}`;
}

export async function recordId(convKey: string, text: string): Promise<string> {
  const key = await crypto.subtle.importKey(
    "raw",
    fromBase64url(convKey),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"],
  );
  const mac = await crypto.subtle.sign("HMAC", key, utf8(text));
  return toBase64url(new Uint8Array(mac, 0, 16));
}
