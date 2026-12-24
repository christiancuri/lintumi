/**
 * The Content Security Policy of every page: only files of this origin, no
 * inline code or styles, no third parties. Pages carry it in a <meta>;
 * `HEADERS` is for the server, which can also forbid framing.
 */
const DIRECTIVES = [
  "default-src 'none'",
  "script-src 'self'",
  "style-src 'self'",
  "font-src 'self'",
  // Attachments are decrypted here and shown from memory.
  "img-src 'self' blob:",
  "media-src blob:",
  "connect-src 'self'",
  "base-uri 'none'",
  "form-action 'none'",
];

export const CSP_META = DIRECTIVES.join("; ");

export const HEADERS: Record<string, string> = {
  "Content-Security-Policy": [...DIRECTIVES, "frame-ancestors 'none'"].join(
    "; ",
  ),
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "no-referrer",
  "Cross-Origin-Opener-Policy": "same-origin",
  "Permissions-Policy": "camera=(), microphone=(), geolocation=()",
};
