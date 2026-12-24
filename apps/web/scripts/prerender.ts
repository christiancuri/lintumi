/** Second step of the build: writes the site's pages next to the app. */

import { mkdir, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";

import { createServer } from "vite";
import { z } from "zod";

const root = join(import.meta.dirname, "..");
const dist = join(root, "dist");
const manifestPath = join(dist, ".vite/manifest.json");

const manifest = z
  .record(z.string(), z.object({ file: z.string() }))
  .parse(JSON.parse(await readFile(manifestPath, "utf8")));
const css = manifest["src/site/site.css"]?.file;
if (!css) throw new Error("The build has no stylesheet for the site");

const server = await createServer({
  root,
  appType: "custom",
  server: { middlewareMode: true, ws: false },
  logLevel: "error",
});
try {
  const site = await server.ssrLoadModule("/src/site/render.tsx");
  const paths = z.array(z.string()).parse(site["SITE_PATHS"]);
  for (const path of paths) {
    const folder = join(dist, path);
    await mkdir(folder, { recursive: true });
    const html = z.string().parse(site["renderSitePage"](path, `/${css}`));
    await writeFile(join(folder, "index.html"), html);
  }
  console.log(`Prerendered ${paths.length} pages`);
} finally {
  await server.close();
}
