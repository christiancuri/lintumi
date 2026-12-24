import { z } from "zod";

import { epochSchema } from "../contract/primitives.ts";
import { fromBase64url, toBase64url } from "./base64url.ts";
import {
  DecryptionError,
  KEY_BYTES,
  hkdfSha256,
  randomBytes,
} from "./primitives.ts";
import type { Bytes } from "./primitives.ts";

const keySchema = z
  .string()
  .length(43)
  .regex(/^[A-Za-z0-9_-]+$/);

/** The account's secrets. Made by the phone, known to linked devices only. */
export const accountBundleSchema = z
  .object({
    v: z.literal(1),
    epoch: epochSchema,
    /** The key of every epoch, so old records stay readable. */
    keys: z.record(z.string().regex(/^[1-9]\d*$/), keySchema),
    /** Never rotates: record ids stay stable. */
    convKey: keySchema,
  })
  .refine((bundle) => bundle.keys[String(bundle.epoch)] !== undefined);
export type AccountBundle = z.infer<typeof accountBundleSchema>;

export function createBundle(): AccountBundle {
  return {
    v: 1,
    epoch: 1,
    keys: { "1": toBase64url(randomBytes(KEY_BYTES)) },
    convKey: toBase64url(randomBytes(KEY_BYTES)),
  };
}

/** The bundle of the next epoch: a new key, every old one kept. */
export function rotateBundle(bundle: AccountBundle): AccountBundle {
  const epoch = bundle.epoch + 1;
  return {
    ...bundle,
    epoch,
    keys: {
      ...bundle.keys,
      [String(epoch)]: toBase64url(randomBytes(KEY_BYTES)),
    },
  };
}

/**
 * The AES key of an epoch. Throws `DecryptionError` for an epoch that the
 * bundle does not have: fetch `GET /keys/me` and try again.
 */
export async function encryptionKey(
  bundle: AccountBundle,
  epoch: number,
): Promise<Bytes> {
  const key = bundle.keys[String(epoch)];
  if (key === undefined) throw new DecryptionError();
  return hkdfSha256(
    fromBase64url(key),
    new Uint8Array(KEY_BYTES),
    "lintumi/v1/enc",
  );
}
