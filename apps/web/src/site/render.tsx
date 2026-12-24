import { renderToStaticMarkup } from "react-dom/server";

import { SITE_URL } from "../config.ts";
import { CSP_META } from "../csp.ts";
import { en } from "./content/en.ts";
import { legalEn } from "./content/legal-en.ts";
import { legalPt } from "./content/legal-pt.ts";
import { pt } from "./content/pt.ts";
import { Home } from "./home.tsx";
import { Legal } from "./legal.tsx";

/** The site is plain HTML: made at build time, with no script at all. */

const LANGUAGES = [
  { t: en, legal: legalEn },
  { t: pt, legal: legalPt },
];
const PAGES = ["", "/privacy", "/terms"] as const;

/** Every address of the site. */
export const SITE_PATHS = LANGUAGES.flatMap(({ t }) =>
  PAGES.map((page) => t.base + page || "/"),
);

function Document({ path, css }: { path: string; css: string }) {
  const { t, legal } = LANGUAGES.find(
    ({ t: { base } }) => base && path.startsWith(base),
  ) ?? { t: en, legal: legalEn };
  const page = path === "/" ? "" : path.slice(t.base.length);
  const text = page === "/terms" ? legal.terms : legal.privacy;
  const otherPath = t.otherLanguage.base + page || "/";
  const title = page ? `${text.title} | lintumi` : t.meta.title;
  const description = page ? text.description : t.meta.description;
  const addressOf = (base: string) => SITE_URL + (base + page || "/");
  return (
    <html lang={t.lang}>
      <head>
        <meta charSet="utf-8" />
        <meta httpEquiv="Content-Security-Policy" content={CSP_META} />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <title>{title}</title>
        <meta name="description" content={description} />
        <meta name="theme-color" content="#0b7a75" />
        {/* Drafts are not for search engines. */}
        {page && <meta name="robots" content="noindex" />}
        <link rel="canonical" href={addressOf(t.base)} />
        {LANGUAGES.map(({ t: { lang, base } }) => (
          <link
            key={lang}
            rel="alternate"
            hrefLang={lang}
            href={addressOf(base)}
          />
        ))}
        <link rel="alternate" hrefLang="x-default" href={addressOf("")} />
        <meta property="og:type" content="website" />
        <meta property="og:title" content={title} />
        <meta property="og:description" content={description} />
        <meta property="og:url" content={addressOf(t.base)} />
        <link rel="icon" href="/favicon.svg" type="image/svg+xml" />
        <link rel="apple-touch-icon" href="/apple-touch-icon.png" />
        <link rel="stylesheet" href={css} />
      </head>
      <body>
        {page ? (
          <Legal t={t} page={text} otherPath={otherPath} />
        ) : (
          <Home t={t} />
        )}
      </body>
    </html>
  );
}

export function renderSitePage(path: string, css: string): string {
  return `<!doctype html>\n${renderToStaticMarkup(<Document path={path} css={css} />)}\n`;
}
