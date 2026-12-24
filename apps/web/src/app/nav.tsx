import { Link } from "react-router";

import { Bird } from "../components/bird.tsx";
import { Icon } from "../components/icon.tsx";
import { useT, useTimes } from "./i18n/language.ts";
import { cn } from "./lib/cn.ts";
import { useInbox, useNow } from "./lib/hooks.ts";
import { useClient } from "./lib/store.ts";
import { SECTIONS, useSection } from "./section.ts";
import type { Section } from "./section.ts";

function useCounts(): Partial<Record<Section, number>> {
  const { conversations } = useInbox();
  return {
    messages: conversations.reduce((sum, item) => sum + item.unread, 0),
    codes: conversations.filter((item) => item.code).length,
  };
}

/** The left column, on wide screens. */
export function SideNav() {
  const t = useT();
  const { section } = useSection();
  const counts = useCounts();
  return (
    <nav
      aria-label={t.nav.label}
      className="hidden h-full w-[72px] flex-none flex-col gap-1 border-r px-3.5 py-5 wide:flex full:w-[232px]"
    >
      <div className="flex items-center gap-3 px-1 pb-5 full:px-1.5">
        <span className="flex size-9 flex-none items-center justify-center rounded-[10px] bg-brand">
          <Bird size={25} />
        </span>
        <span className="hidden text-[19px] font-semibold tracking-[-0.01em] full:block">
          lintumi
        </span>
      </div>
      {SECTIONS.map(({ name, path, icon }) => (
        <Link
          key={name}
          to={path}
          aria-label={t.nav[name]}
          title={t.nav[name]}
          aria-current={section === name ? "page" : undefined}
          className={cn(
            "flex h-11 items-center gap-3 rounded-xl px-3 font-medium",
            section === name
              ? "bg-secondary text-foreground"
              : "text-muted-foreground hover:bg-secondary/60",
          )}
        >
          <Icon name={icon} size={19} />
          <span className="hidden flex-1 full:block">{t.nav[name]}</span>
          <span className="hidden text-[13px] full:block">
            {counts[name] || ""}
          </span>
        </Link>
      ))}
      <div className="flex-1" />
      <PhoneCard />
    </nav>
  );
}

function PhoneCard() {
  const t = useT();
  const times = useTimes();
  const now = useNow();
  const { phone, connection, syncedAt } = useClient();
  let title = t.phone.checking;
  let detail = syncedAt ? t.phone.synced(times.ago(syncedAt, now)) : "";
  if (connection === "lost") {
    title = t.phone.noConnection;
    detail = t.phone.noConnectionText;
  } else if (phone?.online) {
    title = t.phone.connected;
  } else if (phone) {
    title = t.phone.offline;
    detail = phone.lastSeenAt
      ? t.phone.lastSeen(times.ago(phone.lastSeenAt, now))
      : "";
  }
  const online = connection !== "lost" && phone?.online;
  return (
    <div
      title={`${title}. ${detail}`}
      className={cn(
        "flex items-center gap-3 rounded-2xl p-[11px] full:p-3.5",
        online ? "bg-accent" : "bg-secondary",
      )}
    >
      <Icon
        name="phone"
        size={22}
        className={online ? "text-primary" : "text-muted-foreground"}
      />
      <div className="hidden min-w-0 full:block">
        <div className="font-semibold">{title}</div>
        <div className="text-[13px] text-muted-foreground">{detail}</div>
      </div>
    </div>
  );
}

/** The bottom bar, on narrow screens. */
export function BottomNav() {
  const t = useT();
  const { section } = useSection();
  const counts = useCounts();
  return (
    <nav
      aria-label={t.nav.label}
      className="flex flex-none border-t bg-background px-2 pt-1.5 pb-[max(6px,env(safe-area-inset-bottom))] wide:hidden"
    >
      {SECTIONS.map(({ name, path, icon }) => (
        <Link
          key={name}
          to={path}
          aria-current={section === name ? "page" : undefined}
          className={cn(
            "relative flex min-w-0 flex-1 flex-col items-center gap-0.5 rounded-xl py-1.5 text-[11px] font-medium",
            section === name ? "text-primary" : "text-muted-foreground",
          )}
        >
          <Icon name={icon} size={22} />
          <span className="max-w-full truncate">{t.nav[name]}</span>
          {name === "messages" && Boolean(counts.messages) && (
            <span className="absolute top-0 left-1/2 ml-1.5 min-w-[18px] rounded-full bg-primary px-1 text-center text-[11px] leading-[18px] font-semibold text-primary-foreground">
              {counts.messages}
            </span>
          )}
        </Link>
      ))}
    </nav>
  );
}
