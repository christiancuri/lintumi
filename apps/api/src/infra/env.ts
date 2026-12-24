import { z } from "zod";

const secret = z.string().trim().min(32, "Use at least 32 characters");

// Only the literal "true" enables a flag.
const flag = (fallback: "true" | "false") =>
  z
    .string()
    .default(fallback)
    .transform((value) => (value.trim() || fallback).toLowerCase() === "true");

const list = z
  .string()
  .default("")
  .transform((value) =>
    value
      .split(",")
      .map((item) => item.trim())
      .filter(Boolean),
  );

const envSchema = z.object({
  PORT: z.coerce.number().int().positive().default(3100),
  NODE_ENV: z
    .enum(["development", "production", "test"])
    .default("development"),
  LOG_LEVEL: z
    .enum(["trace", "debug", "info", "warn", "error", "fatal", "silent"])
    .default("info"),
  CORS_ORIGIN: list.transform((origins) =>
    origins.map((origin) => origin.replace(/\/+$/, "")),
  ),
  REGISTRATION_OPEN: flag("true"),
  /** See infra/client-ip.ts. */
  TRUST_PROXY: flag("false"),
  MONGODB_URI: z.string().trim().min(1),
  MONGODB_DB: z.string().trim().min(1).default("lintumi"),
  JWT_SECRET: secret,
  ARGON2_PEPPER: secret,
  /** OAuth client ids whose ID tokens are accepted. None: no Google sign-in. */
  GOOGLE_CLIENT_IDS: list,
  FCM_SERVICE_ACCOUNT_PATH: z.string().trim().default(""),
});

export type EnvConfig = z.infer<typeof envSchema>;

/** Throws with the names of the wrong variables, never their values. */
export function parseEnv(source: NodeJS.ProcessEnv): EnvConfig {
  const parsed = envSchema.safeParse(source);
  if (parsed.success) return parsed.data;
  const issues = parsed.error.issues.map(
    (issue) => `${issue.path.join(".")}: ${issue.message}`,
  );
  throw new Error(`Invalid environment variables: ${issues.join("; ")}`);
}

export const Env = parseEnv(process.env);
