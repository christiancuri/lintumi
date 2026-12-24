import type { Conversation, TextItem } from "./conversations.ts";

/** "Tomás" and "tomas" are the same to someone who searches. */
export function plain(text: string): string {
  return text
    .normalize("NFD")
    .replace(/\p{Mn}+/gu, "")
    .toLowerCase();
}

export interface SearchHit {
  conversation: Conversation;
  /** The newest text that matches; null when it is the name or number. */
  item: TextItem | null;
}

export function matchesPerson(
  query: string,
  name: string,
  addresses: readonly string[],
): boolean {
  if (plain(name).includes(plain(query))) return true;
  const digits = query.replace(/\D/g, "");
  if (digits.length < 3 || /\p{L}/u.test(query)) return false;
  return addresses.some((address) =>
    address.replace(/\D/g, "").includes(digits),
  );
}

export function search(
  conversations: readonly Conversation[],
  query: string,
): SearchHit[] {
  const wanted = plain(query.trim());
  if (!wanted) {
    return conversations.map((conversation) => ({ conversation, item: null }));
  }
  return conversations.flatMap((conversation): SearchHit[] => {
    const { title, addresses, items } = conversation;
    if (matchesPerson(query.trim(), title, addresses)) {
      return [{ conversation, item: null }];
    }
    const item = items.findLast(({ body }) => plain(body).includes(wanted));
    return item ? [{ conversation, item }] : [];
  });
}
