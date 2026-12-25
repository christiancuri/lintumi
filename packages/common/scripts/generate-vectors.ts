import {
  createCipheriv,
  createECDH,
  createHash,
  createHmac,
  hkdfSync,
} from "node:crypto";
import { writeFileSync } from "node:fs";

/**
 * Writes vectors/crypto.json, which TypeScript, Kotlin and Swift must all
 * pass. Uses node:crypto and none of the code in src, so the tests compare
 * two implementations. Every input is fixed: the output never changes.
 *
 * The keys below are public test data. Never use them for anything else.
 */

const b64u = (bytes: Uint8Array) => Buffer.from(bytes).toString("base64url");
const filled = (start: number, length: number) =>
  Buffer.from(Array.from({ length }, (_, i) => (start + i) % 256));

function hkdf(ikm: Buffer, salt: Buffer, info: string): Buffer {
  return Buffer.from(hkdfSync("sha256", ikm, salt, info, 32));
}

function seal(key: Buffer, nonce: Buffer, plaintext: Buffer, aad: string) {
  const cipher = createCipheriv("aes-256-gcm", key, nonce);
  cipher.setAAD(Buffer.from(aad, "utf8"));
  return Buffer.concat([
    cipher.update(plaintext),
    cipher.final(),
    cipher.getAuthTag(),
  ]);
}

function keyPair(privateKey: Buffer) {
  const ecdh = createECDH("prime256v1");
  ecdh.setPrivateKey(privateKey);
  return { ecdh, privateKey, publicKey: ecdh.getPublicKey() };
}

const epochKeys: Record<string, Buffer> = {
  "1": filled(0, 32),
  "2": filled(32, 32),
};
const convKey = filled(64, 32);
const zeroSalt = Buffer.alloc(32);
const encInfo = "lintumi/v1/enc";

const bundleOf = (epoch: number) => ({
  v: 1,
  epoch,
  keys: Object.fromEntries(
    Object.entries(epochKeys)
      .filter(([key]) => Number(key) <= epoch)
      .map(([key, value]) => [key, b64u(value)]),
  ),
  convKey: b64u(convKey),
});

function envelopeVector(
  name: string,
  epoch: number,
  nonce: Buffer,
  kind: string,
  id: string,
  plaintext: string,
) {
  const key = hkdf(epochKeys[String(epoch)]!, zeroSalt, encInfo);
  const aad = `lintumi/v1|${kind}|${id}`;
  const sealed = seal(key, nonce, Buffer.from(plaintext, "utf8"), aad);
  return {
    name,
    epoch,
    kind,
    id,
    aad,
    nonce: b64u(nonce),
    plaintext,
    ciphertextAndTag: b64u(sealed),
    envelope: `v1.${epoch}.${b64u(nonce)}.${b64u(sealed)}`,
  };
}

function idVector(kind: string, input: object, text: string) {
  const mac = createHmac("sha256", convKey).update(text, "utf8").digest();
  return {
    kind,
    ...input,
    text,
    hmac: b64u(mac),
    id: b64u(mac.subarray(0, 16)),
  };
}

function wrapVector(input: {
  device: ReturnType<typeof keyPair>;
  phone: ReturnType<typeof keyPair>;
  secret: Buffer;
  info: string;
  nonce: Buffer;
  bundle: object;
}) {
  const { device, phone, secret, info, nonce } = input;
  const sharedX = phone.ecdh.computeSecret(device.publicKey);
  const salt = createHash("sha256")
    .update(device.publicKey)
    .update(phone.publicKey)
    .digest();
  const ikm = Buffer.concat([sharedX, secret]);
  const key = hkdf(ikm, salt, info);
  const bundleJson = JSON.stringify(input.bundle);
  const sealed = seal(key, nonce, Buffer.from(bundleJson, "utf8"), info);
  return {
    devicePrivateKey: b64u(device.privateKey),
    devicePublicKey: b64u(device.publicKey),
    phonePrivateKey: b64u(phone.privateKey),
    phonePublicKey: b64u(phone.publicKey),
    secret: b64u(secret),
    sharedX: b64u(sharedX),
    ikm: b64u(ikm),
    salt: b64u(salt),
    info,
    key: b64u(key),
    nonce: b64u(nonce),
    bundleJson,
    wrapped: `${b64u(nonce)}.${b64u(sealed)}`,
  };
}

const device = keyPair(filled(1, 32));
const pairingId = b64u(filled(160, 16));
const pairingSecret = filled(192, 32);
const deviceId = "7d9f2c4e-52a1-4b8e-9c63-0f1a2b3c4d5e";
const installId = "2b1f6c1e-8a43-4d5e-b0f7-9c8d7e6f5a4b";
const commandId = "c56a4180-65aa-42ec-a945-5fd21dec0538";
const messageText = `msg|${installId}|sms|42`;
const messageId = b64u(
  createHmac("sha256", convKey).update(messageText).digest().subarray(0, 16),
);
const attachmentPlaintext = filled(250, 20);
const attachmentId = b64u(filled(208, 16));
const attachmentNonce = filled(112, 12);
const attachmentAad = `lintumi/v1|attachment|${attachmentId}`;

const vectors = {
  about:
    "lintumi crypto test vectors, made by scripts/generate-vectors.ts. Public test keys: never use them. Binary values are base64url without padding.",
  bundle: bundleOf(2),
  hkdf: Object.entries(epochKeys).map(([epoch, ikm]) => ({
    name: `encryption key of epoch ${epoch}`,
    ikm: b64u(ikm),
    salt: b64u(zeroSalt),
    info: encInfo,
    okm: b64u(hkdf(ikm, zeroSalt, encInfo)),
  })),
  envelopes: [
    envelopeVector(
      "message",
      1,
      filled(96, 12),
      "message",
      messageId,
      JSON.stringify({
        addresses: ["+15550100001"],
        from: "+15550100001",
        body: "Olá! Your code is 123456 🐦",
        sim: 1,
      }),
    ),
    envelopeVector(
      "contact, second epoch",
      2,
      filled(97, 12),
      "contact",
      b64u(
        createHmac("sha256", convKey)
          .update("contact|+15550100001")
          .digest()
          .subarray(0, 16),
      ),
      JSON.stringify({ address: "+15550100001", name: "Ana" }),
    ),
    envelopeVector(
      "send command",
      2,
      filled(98, 12),
      "command:send:1767225600000",
      commandId,
      JSON.stringify({
        addresses: ["+15550100001"],
        body: "On my way",
        sim: null,
      }),
    ),
    envelopeVector(
      "sim",
      2,
      filled(100, 12),
      "sim",
      b64u(
        createHmac("sha256", convKey)
          .update(`sim|${installId}|5`)
          .digest()
          .subarray(0, 16),
      ),
      JSON.stringify({
        slot: 2,
        label: "Work",
        carrier: "Example Mobile",
        number: "+15550100009",
        color: "violet",
      }),
    ),
    envelopeVector("empty text", 1, filled(99, 12), "message", "empty", ""),
  ],
  attachments: [
    {
      epoch: 2,
      id: attachmentId,
      aad: attachmentAad,
      nonce: b64u(attachmentNonce),
      plaintext: b64u(attachmentPlaintext),
      body: b64u(
        Buffer.concat([
          attachmentNonce,
          seal(
            hkdf(epochKeys["2"]!, zeroSalt, encInfo),
            attachmentNonce,
            attachmentPlaintext,
            attachmentAad,
          ),
        ]),
      ),
    },
  ],
  ids: {
    convKey: b64u(convKey),
    cases: [
      idVector(
        "conversation",
        { addresses: ["+15550100001"] },
        "conv|+15550100001",
      ),
      idVector(
        "conversation",
        { addresses: ["bank", "+15550100002", "+15550100001", "40404"] },
        "conv|+15550100001,+15550100002,40404,bank",
      ),
      // UTF-16 order (JavaScript, Kotlin) would swap these two.
      idVector(
        "conversation",
        { addresses: ["\u{1F426}", "\uFF21"] },
        "conv|\uFF21,\u{1F426}",
      ),
      idVector(
        "message",
        { installId, provider: "sms", rowId: "42" },
        messageText,
      ),
      idVector(
        "message",
        { installId, provider: "mms", rowId: "42" },
        `msg|${installId}|mms|42`,
      ),
      idVector("contact", { address: "40404" }, "contact|40404"),
      idVector("sim", { installId, subscriptionId: "5" }, `sim|${installId}|5`),
    ],
  },
  pairing: {
    pairingId,
    link: `lintumi://link?id=${pairingId}&k=${b64u(device.publicKey)}&s=${b64u(pairingSecret)}`,
    ...wrapVector({
      device,
      phone: keyPair(filled(33, 32)),
      secret: pairingSecret,
      info: `lintumi/v1/pair|${pairingId}`,
      nonce: filled(120, 12),
      bundle: bundleOf(1),
    }),
  },
  rotation: {
    deviceId,
    epoch: 2,
    ...wrapVector({
      device,
      phone: keyPair(filled(65, 32)),
      secret: Buffer.alloc(0),
      info: `lintumi/v1/rotate|${deviceId}|2`,
      nonce: filled(121, 12),
      bundle: bundleOf(2),
    }),
  },
};

writeFileSync(
  new URL("../vectors/crypto.json", import.meta.url),
  `${JSON.stringify(vectors, null, 2)}\n`,
);
