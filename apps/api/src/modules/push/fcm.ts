import { readFile } from "node:fs/promises";

import { SignJWT, importPKCS8 } from "jose";
import { z } from "zod";

import type { PushResult, PushSender, Urgency } from "./push-sender.ts";

const TOKEN_URL = "https://oauth2.googleapis.com/token";
const SCOPE = "https://www.googleapis.com/auth/firebase.messaging";
const TIMEOUT_MS = 10_000;

const serviceAccountSchema = z.object({
  project_id: z.string().regex(/^[a-z0-9-]+$/),
  client_email: z.email(),
  private_key: z.string().min(1),
});
export type ServiceAccount = z.infer<typeof serviceAccountSchema>;

const accessTokenSchema = z.object({
  access_token: z.string(),
  expires_in: z.number(),
});

const sendErrorSchema = z.object({
  error: z.object({
    details: z.array(z.object({ errorCode: z.string().optional() })).optional(),
  }),
});

export async function readServiceAccount(
  path: string,
): Promise<ServiceAccount> {
  const parsed = serviceAccountSchema.safeParse(
    JSON.parse(await readFile(path, "utf8")),
  );
  if (!parsed.success) throw new Error("Not a Firebase service account file");
  return parsed.data;
}

/** FCM HTTP v1. The message says "wake up" and nothing else. */
export class FcmSender implements PushSender {
  readonly #account: ServiceAccount;
  readonly #fetch: typeof fetch;
  #accessToken: { value: string; expiresAt: number } | undefined;

  constructor(account: ServiceAccount, fetchImpl: typeof fetch = fetch) {
    this.#account = account;
    this.#fetch = fetchImpl;
  }

  async wake(token: string, urgency: Urgency): Promise<PushResult> {
    const response = await this.#fetch(
      `https://fcm.googleapis.com/v1/projects/${this.#account.project_id}/messages:send`,
      {
        method: "POST",
        headers: {
          authorization: `Bearer ${await this.#getAccessToken()}`,
          "content-type": "application/json",
        },
        body: JSON.stringify({
          message: {
            token,
            data: { type: "wake" },
            // One key each: a message that can wait must not replace an urgent one.
            android: {
              priority: urgency === "now" ? "HIGH" : "NORMAL",
              collapse_key: `wake-${urgency}`,
              ttl: "86400s",
            },
          },
        }),
        signal: AbortSignal.timeout(TIMEOUT_MS),
      },
    );
    if (response.ok) return "sent";
    if (response.status === 401) this.#accessToken = undefined;
    const body = sendErrorSchema.safeParse(
      await response.json().catch(() => null),
    );
    const unregistered =
      body.success &&
      body.data.error.details?.some(
        (detail) => detail.errorCode === "UNREGISTERED",
      );
    return unregistered ? "unregistered" : "failed";
  }

  async #getAccessToken(): Promise<string> {
    const now = Date.now();
    if (this.#accessToken && this.#accessToken.expiresAt > now) {
      return this.#accessToken.value;
    }
    const key = await importPKCS8(this.#account.private_key, "RS256");
    const assertion = await new SignJWT({ scope: SCOPE })
      .setProtectedHeader({ alg: "RS256", typ: "JWT" })
      .setIssuer(this.#account.client_email)
      .setAudience(TOKEN_URL)
      .setIssuedAt()
      .setExpirationTime("1h")
      .sign(key);
    const response = await this.#fetch(TOKEN_URL, {
      method: "POST",
      body: new URLSearchParams({
        grant_type: "urn:ietf:params:oauth:grant-type:jwt-bearer",
        assertion,
      }),
      signal: AbortSignal.timeout(TIMEOUT_MS),
    });
    if (!response.ok) throw new Error("Google refused the service account");
    const token = accessTokenSchema.parse(await response.json());
    this.#accessToken = {
      value: token.access_token,
      // A minute early, so it never runs out on the way.
      expiresAt: now + (token.expires_in - 60) * 1000,
    };
    return token.access_token;
  }
}
