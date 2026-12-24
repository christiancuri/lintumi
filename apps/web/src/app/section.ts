import { useLocation } from "react-router";

import type { IconName } from "../components/icon.tsx";

export type Section = "messages" | "codes" | "contacts" | "settings";

export const SECTIONS: { name: Section; path: string; icon: IconName }[] = [
  { name: "messages", path: "/", icon: "inbox" },
  { name: "codes", path: "/codes", icon: "code" },
  { name: "contacts", path: "/contacts", icon: "person" },
  { name: "settings", path: "/settings", icon: "settings" },
];

/** Where the address is: its section, and whether something is open in it. */
export function useSection(): { section: Section; open: boolean } {
  const [first = "", second] = useLocation().pathname.split("/").slice(1);
  if (first === "settings") return { section: first, open: true };
  if (first === "codes" || first === "contacts") {
    return { section: first, open: Boolean(second) };
  }
  return { section: "messages", open: first !== "" };
}

/** The address of a conversation, keeping the list that is next to it. */
export function conversationPath(section: Section, id: string): string {
  const prefix = section === "codes" || section === "contacts" ? section : "c";
  return `/${prefix}/${id}`;
}
