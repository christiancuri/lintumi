import { defineConfig } from "vitest/config";

/** The whole API against a real, local MongoDB (`pnpm db:up`). */
export default defineConfig({
  test: {
    environment: "node",
    include: ["test/**/*.integration.test.ts"],
    testTimeout: 30_000,
    hookTimeout: 30_000,
    env: {
      NODE_ENV: "test",
      LOG_LEVEL: "silent",
      MONGODB_URI:
        process.env.TEST_MONGODB_URI ??
        "mongodb://127.0.0.1:27117/?directConnection=true",
      JWT_SECRET: "integration-tests-only-not-a-secret",
      ARGON2_PEPPER: "integration-tests-only-not-a-secret",
      GOOGLE_CLIENT_IDS: "web.test,other.test",
    },
  },
});
