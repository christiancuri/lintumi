/**
 * Finds a one-time code in a text. The same rules as the phone's
 * CodeDetector.kt: change both together.
 */

const KEYWORD =
  /\b(otp|pin|token|2fa|mfa|senha|password|passcode|codigo|code|cod|verif\w*|autentic\w*|authent\w*|confirmacao|confirmation|login|log in|sign in|one[- ]time|clave)\b/g;
const CANDIDATE =
  /(?<![\p{L}\p{N}])(?:[A-Z]{1,3}-)?(\d{3}[ -]\d{3}|[A-Z0-9]{4,8})(?![\p{L}\p{N}])/gu;
const NOT_BEFORE =
  /(r\$|us\$|\$|€|£|final|ending|cartao|card|pedido|order|protocolo|protocol|conta|account|cep|cpf|cnpj|tel|telefone|phone|ligue|call|valor|cupom|coupon|promo|desconto|agencia|fatura|invoice)[\s:.#nº°*x-]*$/;
const NOT_AFTER =
  /^\s*(reais|brl|usd|eur|min\b|minutos|minutes|horas|hours|dias|days|pontos|points|mb|gb|km|%|h\b)/;
const NEAR = 60;
const WORD = /[\p{L}\p{N}]/u;

/** Lower case without accents, one character for each one of the original. */
function fold(text: string): string {
  let folded = "";
  for (let i = 0; i < text.length; i++) {
    const char = text.charAt(i);
    folded += (char.normalize("NFD")[0] ?? char).toLowerCase().charAt(0);
  }
  return folded;
}

/** Dates, times, amounts, links and handles have these glued to the number. */
function hasCleanEdges(text: string, start: number, end: number): boolean {
  const before = text.charAt(start - 1);
  const after = text.charAt(end);
  if (before && "$€£/\\_+@=&?*".includes(before)) return false;
  if (before && ":,.-".includes(before) && WORD.test(text.charAt(start - 2))) {
    return false;
  }
  if (after && "%/\\_@+=".includes(after)) return false;
  return !(after && ":,.-".includes(after) && WORD.test(text.charAt(end + 1)));
}

export function findCode(text: string): string | null {
  const folded = fold(text);
  if (folded.length !== text.length) return null;
  const keywords = [...folded.matchAll(KEYWORD)].map((match) => ({
    start: match.index,
    end: match.index + match[0].length,
  }));
  if (keywords.length === 0) return null;

  let best: { distance: number; code: string } | null = null;
  for (const match of text.matchAll(CANDIDATE)) {
    const value = match[1] ?? "";
    const start = match.index;
    const end = start + match[0].length;
    if (!/\d/.test(value) || !hasCleanEdges(text, start, end)) continue;
    if (NOT_BEFORE.test(folded.slice(Math.max(0, start - 24), start))) continue;
    if (NOT_AFTER.test(folded.slice(end))) continue;
    const distance = Math.min(
      ...keywords.map((word) => {
        if (word.end <= start) return start - word.end + 1;
        // A keyword after the number counts for a little less.
        if (word.start >= end) return word.start - end + 15;
        return 0;
      }),
    );
    if (distance > NEAR || (best && best.distance <= distance)) continue;
    best = { distance, code: value.replace(/[ -]/g, "") };
  }
  return best?.code ?? null;
}

/** "482913" reads better as "482 913". Codes with letters stay as they are. */
export function displayCode(code: string): string {
  if (!/^\d+$/.test(code)) return code;
  if (code.length === 6) return `${code.slice(0, 3)} ${code.slice(3)}`;
  if (code.length === 8) return `${code.slice(0, 4)} ${code.slice(4)}`;
  return code;
}
