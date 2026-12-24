import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";

import { useT } from "./i18n/language.ts";
import { cn } from "./lib/cn.ts";
import { addressesKey } from "./lib/conversations.ts";
import type { Person } from "./lib/conversations.ts";
import { useInbox } from "./lib/hooks.ts";
import { formatAddress, isPerson } from "./lib/numbers.ts";
import { matchesPerson } from "./lib/search.ts";
import { EmptyList, ListPane } from "./list-pane.tsx";
import { conversationPath } from "./section.ts";
import { Avatar } from "./ui/avatar.tsx";

export function ContactList({ covered }: { covered: boolean }) {
  const t = useT();
  const navigate = useNavigate();
  const { id: selected } = useParams();
  const { people, byAddresses } = useInbox();
  const [query, setQuery] = useState("");
  const shown = people.filter(({ name, address }) =>
    matchesPerson(query.trim(), name, [address]),
  );

  // A number must never be in an address bar, so a new text gets it as state.
  const targetOf = ({ address }: Person) => {
    const conversation = byAddresses.get(addressesKey([address]));
    return conversation
      ? {
          id: conversation.id,
          to: conversationPath("contacts", conversation.id),
        }
      : { id: null, to: "/new", state: { addresses: [address] } };
  };
  const [first] = shown;

  return (
    <ListPane
      title={t.nav.contacts}
      query={query}
      onQuery={setQuery}
      onEnter={() => {
        if (!first || !query) return;
        const { to, state } = targetOf(first);
        void navigate(to, { state });
      }}
      covered={covered}
    >
      {shown.map((person) => {
        const { id, to, state } = targetOf(person);
        return (
          <Link
            key={person.address}
            to={to}
            state={state}
            data-row
            className={cn(
              "flex flex-none items-center gap-3 rounded-[14px] p-2.5",
              id !== null && id === selected
                ? "bg-accent"
                : "hover:bg-secondary/60",
            )}
          >
            <Avatar title={person.name} person={isPerson(person.address)} />
            <span className="min-w-0 flex-1">
              <span className="block truncate text-[15px] font-medium">
                {person.name}
              </span>
              <span className="block truncate text-[13px] text-muted-foreground">
                {formatAddress(person.address)}
              </span>
            </span>
          </Link>
        );
      })}
      {shown.length === 0 &&
        (query ? (
          <EmptyList title={t.list.noMatch} />
        ) : (
          <EmptyList title={t.list.noContacts} text={t.list.noContactsText} />
        ))}
    </ListPane>
  );
}
