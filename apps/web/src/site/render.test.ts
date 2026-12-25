import { describe, expect, it } from "vitest";

import {
  ANDROID,
  AUTHOR_URL,
  MAC_URL,
  SOURCE_URL,
  WINDOWS_URL,
} from "../config.ts";
import { SITE_PATHS, renderSitePage } from "./render.tsx";

describe("site pages", () => {
  it("has every page in both languages", () => {
    expect(SITE_PATHS).toEqual([
      "/",
      "/privacy",
      "/terms",
      "/delete-account",
      "/pt-br",
      "/pt-br/privacy",
      "/pt-br/terms",
      "/pt-br/delete-account",
    ]);
  });

  it.each(SITE_PATHS)(
    "%s follows the CSP and names its translation",
    (path) => {
      const html = renderSitePage(path, "/site.css");
      expect(html).not.toMatch(/<script|<style|\sstyle=|\son[a-z]+=/);
      // Only this site: nothing is loaded from anywhere else.
      expect(html).not.toMatch(/src="http/);
      expect(html).toMatch(/hrefLang="pt-BR"/i);
      expect(html).toMatch(/hrefLang="x-default"/i);
      expect(html).toContain(
        path.startsWith("/pt-br") ? '<html lang="pt-BR"' : '<html lang="en"',
      );
    },
  );

  it.each(["/", "/pt-br"])(
    "%s links to the downloads, the source and the author",
    (path) => {
      const html = renderSitePage(path, "");
      for (const url of [
        ANDROID.url,
        MAC_URL,
        WINDOWS_URL,
        SOURCE_URL,
        AUTHOR_URL,
      ]) {
        expect(html).toContain(`href="${url}"`);
      }
    },
  );

  it.each(SITE_PATHS)(
    "%s is open to search and only links to pages",
    (path) => {
      const html = renderSitePage(path, "");
      expect(html).not.toContain("noindex");
      const links = [...html.matchAll(/href="(\/[^"#.]*)"/g)].map(
        ([, href]) => href,
      );
      const base = path.startsWith("/pt-br") ? "/pt-br" : "";
      expect(links).toContain(`${base}/delete-account`);
      for (const href of links) expect(["/app", ...SITE_PATHS]).toContain(href);
    },
  );

  it.each(SITE_PATHS.filter((path) => !["/", "/pt-br"].includes(path)))(
    "%s names who is responsible and how to write to them",
    (path) => {
      const html = renderSitePage(path, "");
      expect(html).toContain("Firebolt Solutions");
      expect(html).toContain('href="mailto:contato@firebolt.solutions"');
      // No link is left as it was written.
      expect(html).not.toContain("](");
    },
  );
});
