import { useState } from "react";
import { Link, useLocation, useNavigate } from "react-router";
import { z } from "zod";

import { Icon } from "../components/icon.tsx";
import { OfflineBanner } from "./banner.tsx";
import { Composer } from "./composer.tsx";
import { useT } from "./i18n/language.ts";
import { currentBundle } from "./lib/bundle.ts";
import { addressesKey } from "./lib/conversations.ts";
import { useInbox } from "./lib/hooks.ts";
import { conversationIdOf } from "./lib/model.ts";
import {
  canReplyTo,
  formatAddress,
  isPerson,
  isPhoneNumber,
  normalizeAddress,
} from "./lib/numbers.ts";
import { matchesPerson } from "./lib/search.ts";
import { conversationPath } from "./section.ts";
import { Avatar } from "./ui/avatar.tsx";

const DRAFT_ID = "new";
const stateSchema = z.object({ addresses: z.array(z.string()) });

export function NewText() {
  const t = useT();
  const navigate = useNavigate();
  const { people, byAddresses } = useInbox();
  const start = stateSchema.safeParse(useLocation().state);
  const [addresses, setAddresses] = useState<string[]>(
    start.success ? start.data.addresses : [],
  );
  const [query, setQuery] = useState("");
  const typed = query.trim();

  const chosen = new Set(addresses.map(normalizeAddress));
  const suggestions = people
    .filter(
      ({ name, address }) =>
        canReplyTo(address) &&
        !chosen.has(normalizeAddress(address)) &&
        matchesPerson(typed, name, [address]),
    )
    .slice(0, typed ? 8 : 5);
  const number = isPhoneNumber(typed) ? typed : null;

  const add = (address: string) => {
    setAddresses([...addresses, address]);
    setQuery("");
  };
  const nameOf = (address: string) =>
    people.find(
      (person) =>
        normalizeAddress(person.address) === normalizeAddress(address),
    )?.name ?? formatAddress(address);

  // A number that was typed but not added still counts.
  const all =
    number && !chosen.has(normalizeAddress(number))
      ? [...addresses, number]
      : addresses;
  const existing = byAddresses.get(addressesKey(all));

  return (
    <div className="flex h-full min-h-0 flex-col">
      <header className="flex flex-none items-center gap-3 border-b px-3 py-3 wide:px-6 wide:pt-[22px] wide:pb-[18px]">
        <Link
          to="/"
          aria-label={t.common.back}
          className="flex size-10 flex-none items-center justify-center rounded-full hover:bg-secondary wide:hidden"
        >
          <Icon name="back" size={22} />
        </Link>
        <h2 className="text-[17px] font-semibold">{t.compose.title}</h2>
      </header>
      <div className="flex flex-none flex-wrap items-center gap-2 border-b px-4 py-3 wide:px-6">
        <label htmlFor="to" className="text-muted-foreground">
          {t.compose.to}
        </label>
        {addresses.map((address) => (
          <span
            key={address}
            className="flex items-center gap-1 rounded-full bg-accent py-1 pr-1.5 pl-3 font-medium"
          >
            {nameOf(address)}
            <button
              type="button"
              aria-label={t.compose.remove(nameOf(address))}
              className="rounded-full p-1 hover:bg-secondary"
              onClick={() =>
                setAddresses(addresses.filter((other) => other !== address))
              }
            >
              <Icon name="close" size={14} />
            </button>
          </span>
        ))}
        <input
          id="to"
          type="text"
          autoComplete="off"
          // The user just asked to write to somebody.
          autoFocus={addresses.length === 0}
          placeholder={t.compose.hint}
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          onKeyDown={(event) => {
            const address = number ?? suggestions[0]?.address;
            if (event.key === "Enter" && typed && address) {
              event.preventDefault();
              add(address);
            }
            if (event.key === "Backspace" && !query) {
              setAddresses(addresses.slice(0, -1));
            }
          }}
          className="h-9 min-w-40 flex-1 bg-transparent text-[15px] outline-none placeholder:text-muted-foreground"
        />
      </div>
      <div
        role="group"
        aria-label={t.compose.suggestions}
        className="min-h-0 flex-1 overflow-y-auto p-2 wide:px-3.5"
      >
        {number && (
          <Suggestion
            title={t.compose.textNumber(formatAddress(number))}
            onClick={() => add(number)}
          />
        )}
        {(typed || addresses.length === 0) &&
          suggestions.map(({ name, address }) => (
            <Suggestion
              key={address}
              title={name}
              detail={formatAddress(address)}
              person={isPerson(address)}
              onClick={() => add(address)}
            />
          ))}
      </div>
      <OfflineBanner />
      <div className="h-3 flex-none" />
      <Composer
        draftId={DRAFT_ID}
        addresses={all}
        usual={existing ?? { sim: null, simId: null }}
        placeholder={
          all.length === 1
            ? t.thread.placeholder(nameOf(all[0] ?? ""))
            : t.thread.message
        }
        autoFocus={addresses.length > 0}
        onSent={async () => {
          const id =
            existing?.id ?? (await conversationIdOf(currentBundle(), all));
          await navigate(conversationPath("messages", id));
        }}
      />
    </div>
  );
}

interface SuggestionProps {
  title: string;
  detail?: string;
  person?: boolean;
  onClick: () => void;
}

function Suggestion({
  title,
  detail,
  person = false,
  onClick,
}: SuggestionProps) {
  return (
    <button
      type="button"
      onClick={onClick}
      className="flex w-full items-center gap-3 rounded-[14px] p-2.5 text-left hover:bg-secondary/60"
    >
      <Avatar title={detail ? title : ""} person={person} />
      <span className="min-w-0">
        <span className="block truncate text-[15px] font-medium">{title}</span>
        {detail && (
          <span className="block truncate text-[13px] text-muted-foreground">
            {detail}
          </span>
        )}
      </span>
    </button>
  );
}
