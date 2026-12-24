import { describe, expect, it } from "vitest";

import { parseEnv } from "./env.ts";

const required = {
  MONGODB_URI: "mongodb://127.0.0.1",
  JWT_SECRET: "j".repeat(32),
  ARGON2_PEPPER: "p".repeat(32),
};

describe("parseEnv", () => {
  it("has defaults for everything but the database and the secrets", () => {
    expect(parseEnv(required)).toMatchObject({
      PORT: 3100,
      CORS_ORIGIN: [],
      REGISTRATION_OPEN: true,
      TRUST_PROXY: false,
      GOOGLE_CLIENT_IDS: [],
      FCM_SERVICE_ACCOUNT_PATH: "",
    });
  });

  it("reads lists and flags", () => {
    const env = parseEnv({
      ...required,
      CORS_ORIGIN: "https://a.example/, https://b.example",
      GOOGLE_CLIENT_IDS: "one, two,",
      REGISTRATION_OPEN: "false",
      TRUST_PROXY: "TRUE",
    });
    expect(env.CORS_ORIGIN).toEqual(["https://a.example", "https://b.example"]);
    expect(env.GOOGLE_CLIENT_IDS).toEqual(["one", "two"]);
    expect(env.REGISTRATION_OPEN).toBe(false);
    expect(env.TRUST_PROXY).toBe(true);
  });

  it("names a wrong variable without its value", () => {
    const parse = () => parseEnv({ ...required, JWT_SECRET: "too-short" });
    expect(parse).toThrow("JWT_SECRET");
    expect(parse).not.toThrow("too-short");
  });
});
