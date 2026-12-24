import { z } from "zod";

import { deviceNameSchema, deviceSchema } from "./devices.ts";
import { publicKeySchema, wrappedSchema } from "./primitives.ts";

/** Trimmed and lower-cased, so one address is one account. */
export const emailSchema = z
  .string()
  .trim()
  .toLowerCase()
  .max(254)
  .pipe(z.email());

export const newPasswordSchema = z.string().min(8).max(256);

export const installIdSchema = z.string().regex(/^[A-Za-z0-9_-]{8,64}$/);

/** An ID token from Google, for one of the server's client ids. */
const googleIdTokenSchema = z.string().min(1).max(8192);

/** Only the phone signs in; the other devices are linked. */
export const signInDeviceSchema = z.object({
  kind: z.literal("android"),
  name: deviceNameSchema,
  installId: installIdSchema,
});
export type SignInDevice = z.infer<typeof signInDeviceSchema>;

export const registerBodySchema = z.object({
  email: emailSchema,
  password: newPasswordSchema,
  device: signInDeviceSchema,
});
export type RegisterBody = z.infer<typeof registerBodySchema>;

export const loginBodySchema = z.object({
  email: emailSchema,
  password: z.string().min(1).max(256),
  device: signInDeviceSchema,
});
export type LoginBody = z.infer<typeof loginBodySchema>;

/** Signs in, or creates the account at the first time. */
export const googleBodySchema = z.object({
  idToken: googleIdTokenSchema,
  device: signInDeviceSchema,
});
export type GoogleBody = z.infer<typeof googleBodySchema>;

export const refreshBodySchema = z.object({
  refreshToken: z.string().min(1).max(256),
});
export type RefreshBody = z.infer<typeof refreshBodySchema>;

/** Proof that it is the owner, in the way the account signs in. */
export const deleteAccountBodySchema = z.union([
  z.object({ password: z.string().min(1).max(256) }),
  z.object({ googleIdToken: googleIdTokenSchema }),
]);
export type DeleteAccountBody = z.infer<typeof deleteAccountBodySchema>;

export const userSchema = z.object({ id: z.uuid(), email: z.email() });
export type User = z.infer<typeof userSchema>;

export const sessionSchema = z.object({
  accessToken: z.string(),
  refreshToken: z.string(),
  user: userSchema,
  device: deviceSchema,
});
export type Session = z.infer<typeof sessionSchema>;

export const meResponseSchema = z.object({
  user: userSchema,
  device: deviceSchema,
});
export type MeResponse = z.infer<typeof meResponseSchema>;

/** What a new device gets, once, after the phone approves it. */
export const claimedPairingSchema = z.object({
  session: sessionSchema,
  publicKey: publicKeySchema,
  wrapped: wrappedSchema,
});
export type ClaimedPairing = z.infer<typeof claimedPairingSchema>;
