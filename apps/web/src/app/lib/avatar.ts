/** The same colors and letters as the phone's Avatar.kt. */

export type AvatarTone = "pink" | "blue" | "olive" | "teal" | "grey" | "code";

const PEOPLE: AvatarTone[] = ["pink", "blue", "olive", "teal"];

/** As `String.hashCode` in Kotlin, so a person has one color everywhere. */
function hash(text: string): number {
  let value = 0;
  for (let i = 0; i < text.length; i++) {
    value = (Math.imul(value, 31) + text.charCodeAt(i)) | 0;
  }
  return value;
}

/** Null when there is no name to take letters from, as in a plain number. */
export function initialsOf(title: string): string | null {
  const words = title
    .split(/[ \-.]/)
    .map((word) => word.replace(/\P{L}/gu, ""))
    .filter(Boolean);
  const [first] = words;
  const last = words.at(-1);
  if (!first || !last) return null;
  const letters =
    words.length === 1 ? first.slice(0, 2) : first.charAt(0) + last.charAt(0);
  return letters.toUpperCase();
}

/** Color is for people; companies and unknown numbers stay grey. */
export function toneOf(title: string, person: boolean): AvatarTone {
  if (!person || !initialsOf(title)) return "grey";
  const index = ((hash(title) % PEOPLE.length) + PEOPLE.length) % PEOPLE.length;
  return PEOPLE[index] ?? "grey";
}
