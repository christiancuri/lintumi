import type { CommandType } from "../contract/commands.ts";
import { envelopeSchema } from "../contract/primitives.ts";
import { fromBase64url, toBase64url } from "./base64url.ts";
import { encryptionKey } from "./bundle.ts";
import type { AccountBundle } from "./bundle.ts";
import {
  DecryptionError,
  NONCE_BYTES,
  aesGcmOpen,
  aesGcmSeal,
  fromUtf8,
  randomBytes,
  utf8,
} from "./primitives.ts";
import type { Bytes } from "./primitives.ts";

/** What a ciphertext is, bound to it so the server cannot move it around. */
export type EnvelopeKind =
  | "message"
  | "contact"
  | "sim"
  | "attachment"
  | `command:${CommandType}:${number}`;

/** The type and expiry are authenticated too: neither can be changed. */
export function commandKind(
  type: CommandType,
  expiresAt: number,
): EnvelopeKind {
  return `command:${type}:${expiresAt}`;
}

export function envelopeAad(kind: EnvelopeKind, id: string): string {
  return `lintumi/v1|${kind}|${id}`;
}

export async function sealEnvelope(
  bundle: AccountBundle,
  kind: EnvelopeKind,
  id: string,
  plaintext: string,
  /** For test vectors only. A nonce must never repeat under one key. */
  nonce: Bytes = randomBytes(NONCE_BYTES),
): Promise<string> {
  const key = await encryptionKey(bundle, bundle.epoch);
  const sealed = await aesGcmSeal(
    key,
    nonce,
    utf8(plaintext),
    envelopeAad(kind, id),
  );
  return `v1.${bundle.epoch}.${toBase64url(nonce)}.${toBase64url(sealed)}`;
}

export async function openEnvelope(
  bundle: AccountBundle,
  kind: EnvelopeKind,
  id: string,
  envelope: string,
): Promise<string> {
  if (!envelopeSchema.safeParse(envelope).success) throw new DecryptionError();
  const [, epoch = "", nonce = "", sealed = ""] = envelope.split(".");
  const key = await encryptionKey(bundle, Number(epoch));
  const plaintext = await aesGcmOpen(
    key,
    fromBase64url(nonce),
    fromBase64url(sealed),
    envelopeAad(kind, id),
  );
  return fromUtf8(plaintext);
}

/** The epoch an envelope was made with, to know when a key is missing. */
export function envelopeEpoch(envelope: string): number {
  return Number(envelope.split(".")[1]);
}
