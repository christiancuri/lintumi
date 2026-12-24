import { z } from "zod";

import {
  NONCE_BYTES,
  accountBundleSchema,
  createDeviceKeyPair,
  fromUtf8,
  randomBytes,
  sessionSchema,
  utf8,
} from "@lintumi/common";
import type { AccountBundle, DeviceKeyPair, Session } from "@lintumi/common";

import { database } from "./db.ts";

/**
 * The session and the account bundle at rest, sealed with an AES key that
 * scripts can use but never read. The device's private key is kept the same
 * way: as a CryptoKey that cannot be exported.
 */

const sealedSchema = z.object({
  nonce: z.instanceof(Uint8Array<ArrayBuffer>),
  data: z.instanceof(Uint8Array<ArrayBuffer>),
});

const SECRETS = { session: sessionSchema, bundle: accountBundleSchema };
type SecretName = keyof typeof SECRETS;

async function vaultKey(): Promise<CryptoKey> {
  const db = await database();
  const known = await db.get("vault", "key");
  if (known instanceof CryptoKey) return known;
  const key = await crypto.subtle.generateKey(
    { name: "AES-GCM", length: 256 },
    false,
    ["encrypt", "decrypt"],
  );
  // Another tab may have been faster: the first key wins.
  const tx = db.transaction("vault", "readwrite");
  const other = await tx.store.get("key");
  if (!(other instanceof CryptoKey)) void tx.store.put(key, "key");
  await tx.done;
  return other instanceof CryptoKey ? other : key;
}

async function save(name: SecretName, value: object): Promise<void> {
  const key = await vaultKey();
  const nonce = randomBytes(NONCE_BYTES);
  const data = await crypto.subtle.encrypt(
    { name: "AES-GCM", iv: nonce, additionalData: utf8(name) },
    key,
    utf8(JSON.stringify(value)),
  );
  const db = await database();
  await db.put("vault", { nonce, data: new Uint8Array(data) }, name);
}

async function load(name: SecretName): Promise<unknown> {
  const db = await database();
  const sealed = sealedSchema.safeParse(await db.get("vault", name));
  if (!sealed.success) return null;
  const plain = await crypto.subtle.decrypt(
    {
      name: "AES-GCM",
      iv: sealed.data.nonce,
      additionalData: utf8(name),
    },
    await vaultKey(),
    sealed.data.data,
  );
  return JSON.parse(fromUtf8(new Uint8Array(plain)));
}

export async function saveSession(session: Session): Promise<void> {
  await save("session", session);
}

export async function loadSession(): Promise<Session | null> {
  return SECRETS.session.nullable().parse(await load("session"));
}

export async function saveBundle(bundle: AccountBundle): Promise<void> {
  await save("bundle", bundle);
}

export async function loadBundle(): Promise<AccountBundle | null> {
  return SECRETS.bundle.nullable().parse(await load("bundle"));
}

const deviceKeySchema = z.object({
  publicKey: z.string(),
  privateKey: z.instanceof(CryptoKey),
});

/** This browser's key pair, made once and gone when it is unlinked. */
export async function deviceKey(): Promise<DeviceKeyPair> {
  const db = await database();
  const known = deviceKeySchema.safeParse(await db.get("vault", "device"));
  if (known.success) return known.data;
  const pair = await createDeviceKeyPair();
  await saveDeviceKey(pair);
  return pair;
}

export async function saveDeviceKey(pair: DeviceKeyPair): Promise<void> {
  const db = await database();
  await db.put("vault", pair, "device");
}
