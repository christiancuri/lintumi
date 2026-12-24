import { z } from "zod";

import {
  epochSchema,
  publicKeySchema,
  timestampSchema,
  wrappedSchema,
} from "./primitives.ts";

export const deviceKindSchema = z.enum(["android", "web", "macos", "windows"]);
export type DeviceKind = z.infer<typeof deviceKindSchema>;

/** Kinds that join an account by linking, never with a password. */
export const linkedDeviceKindSchema = z.enum(["web", "macos", "windows"]);
export type LinkedDeviceKind = z.infer<typeof linkedDeviceKindSchema>;

/** A rotation must cover every linked device in one request. */
export const MAX_LINKED_DEVICES = 20;

export const deviceNameSchema = z.string().trim().min(1).max(80);

export const deviceSchema = z.object({
  id: z.uuid(),
  kind: deviceKindSchema,
  name: deviceNameSchema,
  createdAt: timestampSchema,
  lastSeenAt: timestampSchema,
  /** True for the device that made the request. */
  current: z.boolean(),
  pushEnabled: z.boolean(),
  /** Sent to the phone only; null for the phone itself. */
  publicKey: publicKeySchema.nullable().optional(),
});
export type Device = z.infer<typeof deviceSchema>;

export const devicesResponseSchema = z.object({
  devices: z.array(deviceSchema),
  /** The account key epoch the server knows; the next rotation is this + 1. */
  epoch: epochSchema,
});
export type DevicesResponse = z.infer<typeof devicesResponseSchema>;

export const pushTokenBodySchema = z.object({
  token: z.string().min(1).max(4096),
});
export type PushTokenBody = z.infer<typeof pushTokenBodySchema>;

const pairingIdSchema = z.string().regex(/^[A-Za-z0-9_-]{22}$/);

export const createPairingBodySchema = z.object({
  publicKey: publicKeySchema,
  kind: linkedDeviceKindSchema,
  name: deviceNameSchema,
});
export type CreatePairingBody = z.infer<typeof createPairingBodySchema>;

export const createPairingResponseSchema = z.object({
  id: pairingIdSchema,
  pollToken: z.string(),
  expiresAt: timestampSchema,
});
export type CreatePairingResponse = z.infer<typeof createPairingResponseSchema>;

export const pairingSchema = z.object({
  id: pairingIdSchema,
  kind: linkedDeviceKindSchema,
  name: deviceNameSchema,
  publicKey: publicKeySchema,
  expiresAt: timestampSchema,
});
export type Pairing = z.infer<typeof pairingSchema>;

export const approvePairingBodySchema = z.object({
  publicKey: publicKeySchema,
  wrapped: wrappedSchema,
});
export type ApprovePairingBody = z.infer<typeof approvePairingBodySchema>;

export const approvePairingResponseSchema = z.object({ device: deviceSchema });
export type ApprovePairingResponse = z.infer<
  typeof approvePairingResponseSchema
>;

export const claimPairingBodySchema = z.object({
  pollToken: z.string().min(1).max(128),
});
export type ClaimPairingBody = z.infer<typeof claimPairingBodySchema>;

/** The 202 answer. The 200 answer is `claimedPairingSchema` (sessions.ts). */
export const pendingPairingSchema = z.object({ state: z.literal("pending") });
export type PendingPairing = z.infer<typeof pendingPairingSchema>;

export const rotateKeysBodySchema = z.object({
  epoch: epochSchema,
  entries: z
    .array(
      z.object({
        deviceId: z.uuid(),
        publicKey: publicKeySchema,
        wrapped: wrappedSchema,
      }),
    )
    .max(MAX_LINKED_DEVICES)
    .refine(
      (entries) =>
        new Set(entries.map((entry) => entry.deviceId)).size === entries.length,
    ),
});
export type RotateKeysBody = z.infer<typeof rotateKeysBodySchema>;

export const deviceKeySchema = z.object({
  epoch: epochSchema,
  publicKey: publicKeySchema,
  wrapped: wrappedSchema,
});
export type DeviceKey = z.infer<typeof deviceKeySchema>;
