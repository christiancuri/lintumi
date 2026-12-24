import { z } from "zod";

/** Every code the API answers with. Clients turn them into text. */
export const ERROR_CODES = [
  "invalid_request",
  "invalid_expiry",
  "invalid_credentials",
  "invalid_password",
  "google_disabled",
  "invalid_google_token",
  "use_password",
  "unauthorized",
  "token_expired",
  "session_revoked",
  "invalid_refresh_token",
  "refresh_conflict",
  "registration_closed",
  "email_taken",
  "forbidden",
  "not_found",
  "device_not_found",
  "device_limit",
  "pairing_not_found",
  "pairing_used",
  "no_key",
  "epoch_conflict",
  "entries_mismatch",
  "attachment_not_found",
  "command_not_found",
  "command_conflict",
  "invalid_transition",
  "payload_too_large",
  "unsupported_media_type",
  "rate_limited",
  "internal_error",
] as const;

export const errorCodeSchema = z.enum(ERROR_CODES);
export type ErrorCode = z.infer<typeof errorCodeSchema>;

export const errorBodySchema = z.object({
  error: z.object({ code: errorCodeSchema }),
});
export type ErrorBody = z.infer<typeof errorBodySchema>;
