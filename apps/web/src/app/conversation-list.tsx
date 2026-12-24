import { useState } from "react";
import { useNavigate, useParams } from "react-router";

import { ConversationRow } from "./conversation-row.tsx";
import { useT } from "./i18n/language.ts";
import { cn } from "./lib/cn.ts";
import type { Conversation } from "./lib/conversations.ts";
import { useInbox, useNow } from "./lib/hooks.ts";
import { search } from "./lib/search.ts";
import { useClient } from "./lib/store.ts";
import { EmptyList, ListPane } from "./list-pane.tsx";
import { conversationPath } from "./section.ts";
import { Spinner } from "./ui/spinner.tsx";

type Filter = "all" | "unread" | "people" | "codes";

const FILTERS: Record<Filter, (item: Conversation) => boolean> = {
  all: () => true,
  unread: (item) => item.unread > 0,
  people: (item) => item.canReply && !item.code,
  codes: (item) => item.code !== null,
};

const NAMES: Filter[] = ["all", "unread", "people", "codes"];

interface ConversationListProps {
  section: "messages" | "codes";
  covered: boolean;
}

export function ConversationList({ section, covered }: ConversationListProps) {
  const t = useT();
  const now = useNow();
  const navigate = useNavigate();
  const { id: selected } = useParams();
  const { conversations } = useInbox();
  const ready = useClient((state) => state.ready);
  const [query, setQuery] = useState("");
  const [chosen, setChosen] = useState<Filter>("all");
  const filter = section === "codes" ? "codes" : chosen;

  // What is open stays in the list, even once it is read.
  const hits = search(
    conversations.filter(
      (item) =>
        FILTERS[filter](item) || (filter === "unread" && item.id === selected),
    ),
    query,
  );
  const pathOf = ({ conversation, item }: (typeof hits)[number]) =>
    conversationPath(section, conversation.id) +
    (item ? `?text=${item.id}` : "");
  const [first] = hits;

  const empty = {
    all: { title: t.list.empty, text: t.list.emptyText },
    unread: { title: t.list.nothingUnread },
    people: { title: t.list.empty },
    codes: { title: t.list.noCodes },
  }[filter];

  return (
    <ListPane
      title={t.nav[section]}
      query={query}
      onQuery={setQuery}
      onEnter={() => first && query && void navigate(pathOf(first))}
      covered={covered}
      tools={
        section === "messages" && (
          <div
            role="group"
            aria-label={t.list.filters}
            className="flex flex-none gap-0.5 px-4 pb-1"
          >
            {NAMES.map((name) => (
              <button
                key={name}
                type="button"
                aria-pressed={filter === name}
                onClick={() => setChosen(name)}
                className={cn(
                  "h-[34px] rounded-full px-[13px] text-[13px] font-medium",
                  filter === name
                    ? "bg-foreground text-background"
                    : "text-muted-foreground hover:bg-secondary",
                )}
              >
                {t.list[name]}
              </button>
            ))}
          </div>
        )
      }
    >
      {hits.map((hit) => (
        <ConversationRow
          key={hit.conversation.id}
          hit={hit}
          to={pathOf(hit)}
          selected={hit.conversation.id === selected}
          now={now}
        />
      ))}
      {hits.length === 0 &&
        (query ? (
          <EmptyList title={t.list.noMatch} />
        ) : ready ? (
          <EmptyList {...empty} />
        ) : (
          <p className="flex items-center gap-3 px-3 py-6 text-muted-foreground">
            <Spinner />
            {t.list.loading}
          </p>
        ))}
    </ListPane>
  );
}
