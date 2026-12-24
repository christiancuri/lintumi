import { spawn } from "node:child_process";
import type { ChildProcess } from "node:child_process";
import { randomBytes } from "node:crypto";
import { join } from "node:path";

import { chromium } from "playwright-core";
import type { Browser, BrowserContextOptions, Page } from "playwright-core";
import { preview } from "vite";

import type { FakePhone } from "../phone/fake-phone.ts";

const API_PORT = 3180;
const WEB_PORT = 5190;
const WEB_ROOT = join(import.meta.dirname, "../..");
const API_ROOT = join(WEB_ROOT, "../api");

export const API_URL = `http://localhost:${API_PORT}`;
export const WEB_URL = `http://localhost:${WEB_PORT}`;

/** An API of its own, with a database of its own and secrets nobody keeps. */
async function startApi(): Promise<ChildProcess> {
  const secret = () => randomBytes(32).toString("hex");
  const api = spawn("node", ["src/main.ts"], {
    cwd: API_ROOT,
    stdio: ["ignore", "ignore", "inherit"],
    env: {
      PATH: process.env["PATH"],
      PORT: String(API_PORT),
      LOG_LEVEL: "error",
      MONGODB_URI: "mongodb://127.0.0.1:27117/?directConnection=true",
      MONGODB_DB: "lintumi_web_e2e",
      JWT_SECRET: secret(),
      ARGON2_PEPPER: secret(),
    },
  });
  // Also when the check crashes.
  process.once("exit", () => api.kill("SIGKILL"));
  for (let attempt = 0; attempt < 100; attempt++) {
    if (api.exitCode !== null) break;
    const up = await fetch(`${API_URL}/health`).then(
      ({ ok }) => ok,
      () => false,
    );
    if (up) return api;
    await new Promise((resolve) => setTimeout(resolve, 100));
  }
  api.kill();
  throw new Error("The API did not start: is the Mongo container running?");
}

export interface Stack {
  browser: Browser;
  stop: () => Promise<void>;
}

/** The built app (run `pnpm build` first), an API and a headless Chrome. */
export async function startStack(): Promise<Stack> {
  const api = await startApi();
  try {
    const web = await preview({
      root: WEB_ROOT,
      logLevel: "error",
      preview: {
        port: WEB_PORT,
        strictPort: true,
        proxy: { "/api": { target: API_URL } },
      },
    });
    const browser = await chromium.launch({ channel: "chrome" });
    return {
      browser,
      stop: async () => {
        await browser.close();
        await web.close();
        // Its own shutdown waits for connections that the proxy keeps open.
        api.kill("SIGKILL");
      },
    };
  } catch (error) {
    api.kill();
    throw error;
  }
}

/** A page that writes down whatever the CSP or the console complains about. */
export async function openPage(
  browser: Browser,
  options: BrowserContextOptions,
): Promise<{ page: Page; problems: string[] }> {
  const context = await browser.newContext({ locale: "en-US", ...options });
  const page = await context.newPage();
  const problems: string[] = [];
  page.on("pageerror", (error) => problems.push(error.message));
  page.on("console", (message) => {
    if (message.type() !== "error") return;
    // How the API says that the key never changed.
    if (message.location().url.endsWith("/keys/me")) return;
    problems.push(`${message.text()} ${message.location().url}`);
  });
  page.on("request", (request) => {
    const url = request.url();
    if (!url.startsWith(WEB_URL) && !url.startsWith("blob:")) {
      problems.push(`Request to another origin: ${url}`);
    }
  });
  return { page, problems };
}

/** Reads the QR code from the pixels, like a phone's camera. */
export async function readQr(page: Page): Promise<string> {
  const code = page.getByRole("img", { name: /QR/ });
  await code.waitFor();
  const picture = await page.locator("main").screenshot();
  const text = await page.evaluate(async (base64) => {
    const bytes = Uint8Array.from(atob(base64), (char) => char.charCodeAt(0));
    const bitmap = await createImageBitmap(new Blob([bytes]));
    // Chrome has it on macOS, but TypeScript does not know it.
    const { BarcodeDetector } = globalThis as unknown as {
      BarcodeDetector: new (options: object) => {
        detect: (image: ImageBitmap) => Promise<{ rawValue: string }[]>;
      };
    };
    const detector = new BarcodeDetector({ formats: ["qr_code"] });
    const [found] = await detector.detect(bitmap);
    return found?.rawValue ?? null;
  }, picture.toString("base64"));
  if (!text) throw new Error("The QR code cannot be read");
  return text;
}

export async function link(page: Page, phone: FakePhone): Promise<string> {
  await page.goto(`${WEB_URL}/app`);
  const deviceId = await phone.approve(await readQr(page));
  await page.locator("[data-row]").first().waitFor();
  return deviceId;
}
