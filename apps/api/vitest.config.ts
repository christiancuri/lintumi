import { defineConfig } from "vitest/config";

/** Plain logic: no database and no network. */
export default defineConfig({
  test: {
    environment: "node",
    include: ["src/**/*.test.ts"],
    env: {
      NODE_ENV: "test",
      LOG_LEVEL: "silent",
      MONGODB_URI: "mongodb://unit-tests.invalid",
      JWT_SECRET: "unit-tests-only-this-is-not-a-secret",
      ARGON2_PEPPER: "unit-tests-only-this-is-not-a-secret",
    },
  },
});
