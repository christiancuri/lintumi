import { z } from "zod";

/** Every route of the API lives under this path, except `/health`. */
export const API_PREFIX = "/api/v1";

export const base64urlSchema = z.string().regex(/^[A-Za-z0-9_-]+$/);

/** Milliseconds since the epoch. */
export const timestampSchema = z.int().nonnegative();

/** Id of a message, contact, conversation or attachment, made by a client. */
export const recordIdSchema = z.string().regex(/^[A-Za-z0-9_-]{1,64}$/);

export const epochSchema = z.int().positive();

/** Account-wide change counter. */
export const seqSchema = z.int().nonnegative();

/** `v1.<epoch>.<nonce>.<ciphertext and tag>`. */
export const envelopeSchema = z
  .string()
  .regex(/^v1\.[1-9]\d{0,8}\.[A-Za-z0-9_-]{16}\.[A-Za-z0-9_-]{22,}$/);

/** An uncompressed P-256 point: 65 bytes starting with 0x04. */
export const publicKeySchema = z.string().regex(/^B[A-Za-z0-9_-]{86}$/);

/** `<nonce>.<ciphertext and tag>` of a wrapped account bundle. */
export const wrappedSchema = z
  .string()
  .max(64 * 1024)
  .regex(/^[A-Za-z0-9_-]{16}\.[A-Za-z0-9_-]{22,}$/);
