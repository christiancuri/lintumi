import { parsePhoneNumberFromString } from "libphonenumber-js/min";
import type { CountryCode, PhoneNumber } from "libphonenumber-js/min";

/** Phone numbers and sender names, with the rules of the phone's Addresses.kt. */

let country: CountryCode | undefined;
let parsed = new Map<string, PhoneNumber | undefined>();

const hasLetter = (text: string) => /\p{L}/u.test(text);

function parse(address: string): PhoneNumber | undefined {
  if (hasLetter(address)) return undefined;
  if (!parsed.has(address)) {
    const number = parsePhoneNumberFromString(address, country);
    parsed.set(address, number?.isValid() ? number : undefined);
  }
  return parsed.get(address);
}

/**
 * Numbers without a country code belong to the SIM's country, which only the
 * phone knows. The most common country in the inbox is the best guess here.
 */
export function learnCountry(addresses: Iterable<string>): void {
  const counts = new Map<CountryCode, number>();
  for (const address of addresses) {
    const found = address.startsWith("+") ? parse(address)?.country : undefined;
    if (found) counts.set(found, (counts.get(found) ?? 0) + 1);
  }
  const [top] = [...counts].toSorted((a, b) => b[1] - a[1]);
  const next = top?.[0];
  if (!next || next === country) return;
  country = next;
  parsed = new Map();
}

/** The form that ids are made from; docs/api.md, section 1. */
export function normalizeAddress(address: string): string {
  const trimmed = address.trim();
  if (hasLetter(trimmed)) return trimmed.toLowerCase();
  return parse(trimmed)?.number ?? trimmed;
}

/** "+55 11 5550-0118". */
export function formatAddress(address: string): string {
  const number = parse(address);
  if (!number) return address;
  // The national form keeps the hyphens, but in some countries it adds a 0.
  const national = number.formatNational().replace(/[()]/g, "");
  return national.replace(/\D/g, "") === number.nationalNumber
    ? `+${number.countryCallingCode} ${national}`
    : number.formatInternational();
}

/** Names such as "AURORA" cannot be answered. */
export function canReplyTo(address: string): boolean {
  return !hasLetter(address) && /\d/.test(address);
}

export function isShortCode(address: string): boolean {
  return /^\d{3,6}$/.test(address);
}

/** Something a person could type as a number, with the usual separators. */
export function isPhoneNumber(text: string): boolean {
  return /^[\d +\-().*#]+$/.test(text) && text.replace(/\D/g, "").length >= 3;
}

/** Companies text from a name or a short code. */
export function isPerson(address: string): boolean {
  return canReplyTo(address) && !isShortCode(address);
}
