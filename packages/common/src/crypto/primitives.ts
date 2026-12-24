/** Bytes that WebCrypto accepts (never backed by a SharedArrayBuffer). */
export type Bytes = Uint8Array<ArrayBuffer>;

export const NONCE_BYTES = 12;
export const TAG_BYTES = 16;
export const KEY_BYTES = 32;

/** The ciphertext, its key or its context is wrong. Says no more on purpose. */
export class DecryptionError extends Error {
  override name = "DecryptionError";

  constructor() {
    super("Could not decrypt");
  }
}

export function utf8(text: string): Bytes {
  return new TextEncoder().encode(text);
}

export function fromUtf8(bytes: Uint8Array): string {
  return new TextDecoder("utf-8", { fatal: true }).decode(bytes);
}

export function concatBytes(...parts: Uint8Array[]): Bytes {
  const out = new Uint8Array(parts.reduce((sum, part) => sum + part.length, 0));
  let offset = 0;
  for (const part of parts) {
    out.set(part, offset);
    offset += part.length;
  }
  return out;
}

export function randomBytes(length: number): Bytes {
  return crypto.getRandomValues(new Uint8Array(length));
}

export async function hkdfSha256(
  ikm: Bytes,
  salt: Bytes,
  info: string,
): Promise<Bytes> {
  const key = await crypto.subtle.importKey("raw", ikm, "HKDF", false, [
    "deriveBits",
  ]);
  const bits = await crypto.subtle.deriveBits(
    { name: "HKDF", hash: "SHA-256", salt, info: utf8(info) },
    key,
    KEY_BYTES * 8,
  );
  return new Uint8Array(bits);
}

/** AES-256-GCM. The result is the ciphertext followed by the 16-byte tag. */
export async function aesGcmSeal(
  key: Bytes,
  nonce: Bytes,
  plaintext: Bytes,
  aad: string,
): Promise<Bytes> {
  const aesKey = await crypto.subtle.importKey("raw", key, "AES-GCM", false, [
    "encrypt",
  ]);
  const sealed = await crypto.subtle.encrypt(
    { name: "AES-GCM", iv: nonce, additionalData: utf8(aad) },
    aesKey,
    plaintext,
  );
  return new Uint8Array(sealed);
}

export async function aesGcmOpen(
  key: Bytes,
  nonce: Bytes,
  sealed: Bytes,
  aad: string,
): Promise<Bytes> {
  if (nonce.length !== NONCE_BYTES || sealed.length < TAG_BYTES) {
    throw new DecryptionError();
  }
  const aesKey = await crypto.subtle.importKey("raw", key, "AES-GCM", false, [
    "decrypt",
  ]);
  try {
    const plaintext = await crypto.subtle.decrypt(
      { name: "AES-GCM", iv: nonce, additionalData: utf8(aad) },
      aesKey,
      sealed,
    );
    return new Uint8Array(plaintext);
  } catch {
    throw new DecryptionError();
  }
}
