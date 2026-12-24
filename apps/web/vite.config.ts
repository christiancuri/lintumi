import type { ServerResponse } from "node:http";
import { resolve } from "node:path";

import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";
import type { Connect, Plugin, ViteDevServer } from "vite";

import pkg from "./package.json" with { type: "json" };
import { CSP_META, HEADERS } from "./src/csp.ts";

const PORT = 5180;
/** Another one for the end-to-end check, which runs an API of its own. */
const API_URL = process.env["LINTUMI_API_URL"] ?? "http://localhost:3100";

const at = (path: string) => resolve(import.meta.dirname, path);
const isAppPath = (path: string) => path === "/app" || path.startsWith("/app/");
const hasExtension = (path: string) => /\.\w+$/.test(path);

/** Every address under /app is the app: its router does the rest. */
const appFallback: Connect.NextHandleFunction = (request, _response, next) => {
  const [path = ""] = (request.url ?? "").split("?");
  if (isAppPath(path) && !hasExtension(path)) request.url = "/app/index.html";
  next();
};

/** Pages without an extension, as the production server answers them. */
const pageFiles: Connect.NextHandleFunction = (request, _response, next) => {
  const [path = ""] = (request.url ?? "").split("?");
  if (!isAppPath(path) && !path.startsWith("/api") && !hasExtension(path)) {
    request.url = path === "/" ? "/index.html" : `${path}/index.html`;
  }
  next();
};

/** In development the site's pages are made on every request. */
async function answerSitePage(
  server: ViteDevServer,
  request: Connect.IncomingMessage,
  response: ServerResponse,
  next: Connect.NextFunction,
): Promise<void> {
  const [path = ""] = (request.url ?? "").split("?");
  try {
    const site = await server.ssrLoadModule("/src/site/render.tsx");
    if (!site["SITE_PATHS"].includes(path)) {
      next();
      return;
    }
    response.setHeader("content-type", "text/html; charset=utf-8");
    response.end(site["renderSitePage"](path, "/src/site/site.css"));
  } catch (error) {
    next(error);
  }
}

function lintumi(): Plugin {
  return {
    name: "lintumi",
    transformIndexHtml: {
      order: "post",
      handler(html, { server }) {
        // The dev server needs inline scripts and styles.
        if (server) return html;
        return html.replace(
          '<meta charset="utf-8" />',
          `$&\n    <meta http-equiv="Content-Security-Policy" content="${CSP_META}" />`,
        );
      },
    },
    configureServer(server) {
      server.middlewares.use(appFallback);
      server.middlewares.use((request, response, next) => {
        void answerSitePage(server, request, response, next);
      });
    },
    configurePreviewServer(server) {
      server.middlewares.use(appFallback);
      server.middlewares.use(pageFiles);
    },
  };
}

const proxy = { "/api": { target: API_URL } };

export default defineConfig({
  appType: "mpa",
  plugins: [tailwindcss(), react(), lintumi()],
  define: { __APP_VERSION__: JSON.stringify(pkg.version) },
  build: {
    target: "es2023",
    manifest: true,
    // zod and the phone number tables: a quarter of a megabyte compressed.
    chunkSizeWarningLimit: 900,
    rolldownOptions: {
      input: { app: at("app/index.html"), site: at("src/site/site.css") },
    },
    // The CSP has no data: for fonts and images.
    assetsInlineLimit: 0,
  },
  server: { host: "localhost", port: PORT, strictPort: true, proxy },
  preview: {
    host: "localhost",
    port: PORT,
    strictPort: true,
    proxy,
    headers: HEADERS,
  },
});
