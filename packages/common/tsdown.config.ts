import { defineConfig } from "tsdown";

export default defineConfig({
  entry: ["src/index.ts"],
  format: "esm",
  platform: "browser",
  target: "es2024",
  // Declarations come from tsrs, the same compiler that type-checks.
  dts: { generator: "tsrs" },
  clean: true,
  fixedExtension: false,
  sourcemap: "hidden",
});
