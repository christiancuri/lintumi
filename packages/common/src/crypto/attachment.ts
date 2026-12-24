import { encryptionKey } from "./bundle.ts";
import type { AccountBundle } from "./bundle.ts";
import { envelopeAad } from "./envelope.ts";
import {
  NONCE_BYTES,
  aesGcmOpen,
  aesGcmSeal,
  concatBytes,
  randomBytes,
} from "./primitives.ts";
import type { Bytes } from "./primitives.ts";

export interface SealedAttachment {
  /** Goes in the `x-lintumi-epoch` header. */
  epoch: number;
  /** `nonce || ciphertext || tag`, the request body. */
  bytes: Bytes;
}

export async function sealAttachment(
  bundle: AccountBundle,
  id: string,
  plaintext: Bytes,
  /** For test vectors only. A nonce must never repeat under one key. */
  nonce: Bytes = randomBytes(NONCE_BYTES),
): Promise<SealedAttachment> {
  const key = await encryptionKey(bundle, bundle.epoch);
  const sealed = await aesGcmSeal(
    key,
    nonce,
    plaintext,
    envelopeAad("attachment", id),
  );
  return { epoch: bundle.epoch, bytes: concatBytes(nonce, sealed) };
}

export async function openAttachment(
  bundle: AccountBundle,
  id: string,
  attachment: SealedAttachment,
): Promise<Bytes> {
  const key = await encryptionKey(bundle, attachment.epoch);
  return aesGcmOpen(
    key,
    attachment.bytes.slice(0, NONCE_BYTES),
    attachment.bytes.slice(NONCE_BYTES),
    envelopeAad("attachment", id),
  );
}
