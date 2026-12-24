import { randomBytes } from "node:crypto";
import { existsSync, readFileSync, writeFileSync } from "node:fs";

/**
 * Makes apps/api/.env from its example, with new secrets for local
 * development. Never touches a file that exists, never prints a value.
 */
const target = new URL("../apps/api/.env", import.meta.url);
const example = new URL("../apps/api/.env.example", import.meta.url);

if (existsSync(target)) {
  console.log("apps/api/.env already exists: left as it is");
} else {
  const text = readFileSync(example, "utf8").replace(
    /^(JWT_SECRET|ARGON2_PEPPER)=$/gm,
    (_line, name: string) => `${name}=${randomBytes(48).toString("base64")}`,
  );
  writeFileSync(target, text, { mode: 0o600, flag: "wx" });
  console.log("apps/api/.env created");
}
