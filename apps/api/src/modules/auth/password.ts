import { hash, verify } from "@node-rs/argon2";
import type { Options } from "@node-rs/argon2";

/**
 * argon2id with a random salt per hash and a server pepper (argon2's
 * `secret`), so a leaked database alone is not enough to guess passwords.
 * Stored as `v1$<phc>`: the prefix names the pepper, so a new one can come
 * with a new prefix and rehash at the next sign-in.
 */
const VERSION = "v1$";

function options(pepper: string): Options {
  // OWASP's minimum for argon2id, which is the library's default algorithm.
  return {
    memoryCost: 19_456,
    timeCost: 2,
    parallelism: 1,
    secret: Buffer.from(pepper, "utf8"),
  };
}

export async function hashPassword(
  password: string,
  pepper: string,
): Promise<string> {
  return VERSION + (await hash(password, options(pepper)));
}

/** False for a wrong password, an unknown version or a malformed hash. */
export async function verifyPassword(
  stored: string,
  password: string,
  pepper: string,
): Promise<boolean> {
  if (!stored.startsWith(VERSION)) return false;
  try {
    return await verify(
      stored.slice(VERSION.length),
      password,
      options(pepper),
    );
  } catch {
    return false;
  }
}

let dummyHash: Promise<string> | undefined;

/** The work of a real check, so an unknown email takes as long to answer. */
export async function verifyDummy(
  password: string,
  pepper: string,
): Promise<void> {
  dummyHash ??= hashPassword("not-a-password", pepper);
  await verifyPassword(await dummyHash, password, pepper);
}
