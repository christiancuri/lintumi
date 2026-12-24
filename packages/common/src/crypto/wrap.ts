import type { DeviceKey } from "../contract/devices.ts";
import { wrappedSchema } from "../contract/primitives.ts";
import { fromBase64url, toBase64url } from "./base64url.ts";
import { accountBundleSchema } from "./bundle.ts";
import type { AccountBundle } from "./bundle.ts";
import {
  DecryptionError,
  NONCE_BYTES,
  aesGcmOpen,
  aesGcmSeal,
  concatBytes,
  fromUtf8,
  hkdfSha256,
  randomBytes,
  utf8,
} from "./primitives.ts";
import type { Bytes } from "./primitives.ts";

const P256 = { name: "ECDH", namedCurve: "P-256" } as const;

export interface DeviceKeyPair {
  /** Not extractable; browsers can keep it in IndexedDB as it is. */
  privateKey: CryptoKey;
  /** The 65-byte uncompressed point, base64url. */
  publicKey: string;
}

export interface WrappedBundle {
  /** The phone's one-time public key. */
  publicKey: string;
  wrapped: string;
}

/** What ties a wrap to its purpose. */
export interface WrapContext {
  /** The QR code's secret, or empty for a rotation. */
  secret: Bytes;
  info: string;
}

export function pairContext(pairingId: string, secret: Bytes): WrapContext {
  return { secret, info: `lintumi/v1/pair|${pairingId}` };
}

export function rotateContext(deviceId: string, epoch: number): WrapContext {
  return {
    secret: new Uint8Array(0),
    info: `lintumi/v1/rotate|${deviceId}|${epoch}`,
  };
}

export async function createDeviceKeyPair(): Promise<DeviceKeyPair> {
  const pair = await crypto.subtle.generateKey(P256, false, ["deriveBits"]);
  const raw = await crypto.subtle.exportKey("raw", pair.publicKey);
  return {
    privateKey: pair.privateKey,
    publicKey: toBase64url(new Uint8Array(raw)),
  };
}

async function wrapKey(
  own: DeviceKeyPair,
  otherPublicKey: string,
  /** The new device's key first, then the phone's: the same on both sides. */
  salt: Bytes,
  context: WrapContext,
): Promise<Bytes> {
  // Fails for a point that is not on the curve.
  const other = await crypto.subtle.importKey(
    "raw",
    fromBase64url(otherPublicKey),
    P256,
    false,
    [],
  );
  const sharedX = await crypto.subtle.deriveBits(
    { name: "ECDH", public: other },
    own.privateKey,
    256,
  );
  return hkdfSha256(
    concatBytes(new Uint8Array(sharedX), context.secret),
    salt,
    context.info,
  );
}

async function wrapSalt(
  devicePublicKey: string,
  phonePublicKey: string,
): Promise<Bytes> {
  const digest = await crypto.subtle.digest(
    "SHA-256",
    concatBytes(fromBase64url(devicePublicKey), fromBase64url(phonePublicKey)),
  );
  return new Uint8Array(digest);
}

/** The phone's side: seals the bundle for one device. */
export async function wrapBundle(
  bundle: AccountBundle,
  devicePublicKey: string,
  context: WrapContext,
  /** For test vectors only: both must be new for every wrap. */
  fixed?: { ephemeral: DeviceKeyPair; nonce: Bytes },
): Promise<WrappedBundle> {
  const ephemeral = fixed?.ephemeral ?? (await createDeviceKeyPair());
  const nonce = fixed?.nonce ?? randomBytes(NONCE_BYTES);
  const salt = await wrapSalt(devicePublicKey, ephemeral.publicKey);
  const key = await wrapKey(ephemeral, devicePublicKey, salt, context);
  const sealed = await aesGcmSeal(
    key,
    nonce,
    utf8(JSON.stringify(bundle)),
    context.info,
  );
  return {
    publicKey: ephemeral.publicKey,
    wrapped: `${toBase64url(nonce)}.${toBase64url(sealed)}`,
  };
}

/** The device's side. Throws `DecryptionError` when anything does not match. */
export async function openWrappedBundle(
  device: DeviceKeyPair,
  { publicKey, wrapped }: WrappedBundle,
  context: WrapContext,
): Promise<AccountBundle> {
  if (!wrappedSchema.safeParse(wrapped).success) throw new DecryptionError();
  const [nonce = "", sealed = ""] = wrapped.split(".");
  let key: Bytes;
  try {
    const salt = await wrapSalt(device.publicKey, publicKey);
    key = await wrapKey(device, publicKey, salt, context);
  } catch {
    throw new DecryptionError();
  }
  const json = await aesGcmOpen(
    key,
    fromBase64url(nonce),
    fromBase64url(sealed),
    context.info,
  );
  return accountBundleSchema.parse(JSON.parse(fromUtf8(json)));
}

/** Opens the answer of `GET /keys/me`. */
export async function openRotatedBundle(
  device: DeviceKeyPair,
  deviceId: string,
  key: DeviceKey,
): Promise<AccountBundle> {
  const bundle = await openWrappedBundle(
    device,
    key,
    rotateContext(deviceId, key.epoch),
  );
  if (bundle.epoch !== key.epoch) throw new DecryptionError();
  return bundle;
}
