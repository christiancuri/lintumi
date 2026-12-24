import type { KeyboardEvent, ReactNode } from "react";
import { Link } from "react-router";

import { Icon } from "../components/icon.tsx";
import { OfflineBanner } from "./banner.tsx";
import { useT } from "./i18n/language.ts";
import { cn } from "./lib/cn.ts";
import { buttonVariants } from "./ui/button.tsx";

export const SEARCH_ID = "search";
const isMac = /Mac|iPhone|iPad/.test(navigator.userAgent);

/** Arrow keys walk through the rows; up from the first one is the search. */
function walkRows(event: KeyboardEvent<HTMLElement>): void {
  if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
  const rows = [
    ...event.currentTarget.querySelectorAll<HTMLElement>("[data-row]"),
  ];
  const active = document.activeElement;
  const index = rows.findIndex((row) => row === active);
  if (index < 0 && active?.id !== SEARCH_ID) return;
  event.preventDefault();
  const next = index + (event.key === "ArrowDown" ? 1 : -1);
  if (next < 0) document.getElementById(SEARCH_ID)?.focus();
  else rows[next]?.focus();
}

interface ListPaneProps {
  title: string;
  query: string;
  onQuery: (query: string) => void;
  /** Enter in the search field. */
  onEnter: () => void;
  /** Between the search and the rows. */
  tools?: ReactNode;
  /** Hidden on narrow screens while something is open. */
  covered: boolean;
  children: ReactNode;
}

export function ListPane({
  title,
  query,
  onQuery,
  onEnter,
  tools,
  covered,
  children,
}: ListPaneProps) {
  const t = useT();
  return (
    <section
      aria-label={title}
      onKeyDown={walkRows}
      className={cn(
        "min-h-0 w-full flex-1 flex-col bg-card wide:flex wide:h-full wide:w-[340px] wide:flex-none wide:border-r full:w-[384px]",
        covered ? "hidden" : "flex",
      )}
    >
      <div className="flex flex-none items-center gap-2 px-5 pt-[22px]">
        <h1 className="-mb-1.5 flex-1 truncate pb-1.5 font-serif text-4xl leading-none wide:text-[32px] full:text-4xl tracking-[-0.02em]">
          {title}
        </h1>
        <Link to="/new" className={buttonVariants()}>
          <Icon name="pencil" size={17} />
          {t.list.newText}
        </Link>
      </div>
      <label className="mx-5 mt-4 mb-2 flex h-11 flex-none items-center gap-2.5 rounded-[14px] bg-secondary px-3.5 text-muted-foreground">
        <Icon name="search" size={18} />
        <input
          id={SEARCH_ID}
          type="text"
          autoComplete="off"
          aria-label={t.list.search}
          placeholder={t.list.search}
          value={query}
          onChange={(event) => onQuery(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === "Escape") onQuery("");
            if (event.key === "Enter") onEnter();
          }}
          className="min-w-0 flex-1 bg-transparent text-foreground outline-offset-6 placeholder:text-muted-foreground"
        />
        {query ? (
          <button
            type="button"
            aria-label={t.list.clearSearch}
            onClick={() => onQuery("")}
          >
            <Icon name="close" size={16} />
          </button>
        ) : (
          <kbd className="hidden font-mono text-xs wide:block">
            {isMac ? "⌘K" : "Ctrl K"}
          </kbd>
        )}
      </label>
      {tools}
      <OfflineBanner />
      <div className="flex min-h-0 flex-1 flex-col gap-0.5 overflow-y-auto px-2.5 pt-1 pb-3">
        {children}
      </div>
    </section>
  );
}

export function EmptyList({ title, text }: { title: string; text?: string }) {
  return (
    <div className="px-3 py-6">
      <p className="font-medium">{title}</p>
      {text && <p className="mt-1 text-muted-foreground">{text}</p>}
    </div>
  );
}
