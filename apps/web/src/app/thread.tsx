import { Fragment, useEffect, useLayoutEffect, useRef, useState } from "react";
import {
  Link,
  Navigate,
  useNavigate,
  useParams,
  useSearchParams,
} from "react-router";

import { Bird } from "../components/bird.tsx";
import { Icon } from "../components/icon.tsx";
import { OfflineBanner } from "./banner.tsx";
import { Bubble, CodeCard } from "./bubble.tsx";
import { Composer } from "./composer.tsx";
import type { Dictionary } from "./i18n/en.ts";
import { useT, useTimes } from "./i18n/language.ts";
import { lineChanges } from "./lib/conversations.ts";
import type { Conversation } from "./lib/conversations.ts";
import { useAttention, useCopy, useInbox, useNow } from "./lib/hooks.ts";
import { formatAddress } from "./lib/numbers.ts";
import { deleteOnPhone, markRead, sendAgain } from "./lib/outbox.ts";
import { useClient } from "./lib/store.ts";
import { sameDay } from "./lib/times.ts";
import { SECTIONS, conversationPath, useSection } from "./section.ts";
import { Avatar } from "./ui/avatar.tsx";
import { Button } from "./ui/button.tsx";
import { Confirm } from "./ui/confirm.tsx";
import { LineName } from "./ui/line.tsx";
import { Menu, MenuItem } from "./ui/menu.tsx";

const PAGE = 120;

/** The right side while nothing is open. */
export function NothingOpen({ text }: { text?: string }) {
  const t = useT();
  return (
    <div className="hidden h-full flex-col items-center justify-center gap-4 p-8 text-center wide:flex">
      <span className="flex size-20 items-center justify-center rounded-[22px] bg-brand">
        <Bird size={56} />
      </span>
      <div>
        <p className="font-serif text-3xl">{text ?? t.thread.pick}</p>
        <p className="mt-1 text-muted-foreground">{t.thread.pickText}</p>
      </div>
    </div>
  );
}

function subtitleOf(conversation: Conversation, t: Dictionary): string {
  const { addresses, known, shortCode } = conversation;
  const [first = ""] = addresses;
  if (addresses.length > 1) return t.thread.peopleCount(addresses.length);
  if (shortCode) return t.thread.shortCode(first);
  return known ? formatAddress(first) : t.thread.notInContacts;
}

export function Thread() {
  const { id = "" } = useParams();
  const { section } = useSection();
  const { byId, aliases } = useInbox();
  const ready = useClient((state) => state.ready);
  const t = useT();
  const conversation = byId.get(id);
  if (conversation) return <OpenThread key={id} conversation={conversation} />;
  // The phone gave the conversation another id than this browser expected.
  const real = aliases.get(id);
  if (real) return <Navigate replace to={conversationPath(section, real)} />;
  return ready ? <NothingOpen text={t.thread.gone} /> : null;
}

/** Tells the phone that these texts were read, once for each new one. */
function useMarkRead({ id, unread, newestIncomingAt }: Conversation): void {
  const attention = useAttention();
  const asked = useRef(0);
  useEffect(() => {
    if (!attention || unread === 0 || asked.current >= newestIncomingAt) return;
    asked.current = newestIncomingAt;
    void markRead({ conversationId: id, upTo: newestIncomingAt });
  }, [attention, id, unread, newestIncomingAt]);
}

function OpenThread({ conversation }: { conversation: Conversation }) {
  const t = useT();
  const { items, addresses, title, canReply } = conversation;
  const group = addresses.length > 1;
  useMarkRead(conversation);
  return (
    <div className="flex h-full min-h-0 flex-col">
      <ThreadHeader conversation={conversation} />
      <Texts key={conversation.id} conversation={conversation} />
      <OfflineBanner />
      <div className="h-3 flex-none" />
      {canReply ? (
        <Composer
          draftId={conversation.id}
          addresses={addresses}
          usual={conversation}
          placeholder={
            group ? t.thread.placeholderGroup : t.thread.placeholder(title)
          }
          // On a phone the keyboard would cover the texts.
          autoFocus={matchMedia("(min-width: 860px)").matches}
        />
      ) : (
        items.length > 0 && (
          <p className="mx-4 mb-4 flex-none rounded-[18px] border px-[18px] py-[15px] text-muted-foreground wide:mx-6 wide:mb-6">
            {t.thread.noReplies}
          </p>
        )
      )}
    </div>
  );
}

function ThreadHeader({ conversation }: { conversation: Conversation }) {
  const t = useT();
  const { section } = useSection();
  const navigate = useNavigate();
  const { copy } = useCopy();
  const [asking, setAsking] = useState(false);
  const { id, title, person, code, unread, addresses, line } = conversation;
  const list = SECTIONS.find(({ name }) => name === section)?.path ?? "/";
  return (
    <header className="flex flex-none items-center gap-3 border-b px-3 pt-3 pb-3 wide:px-6 wide:pt-[18px] wide:pb-3.5">
      <Link
        to={list}
        aria-label={t.common.back}
        className="flex size-10 flex-none items-center justify-center rounded-full hover:bg-secondary wide:hidden"
      >
        <Icon name="back" size={22} />
      </Link>
      <Avatar
        title={title}
        person={person}
        code={code ? (unread > 0 ? "new" : "old") : null}
      />
      <div className="min-w-0 flex-1">
        <h2 className="truncate text-[17px] leading-[1.3] font-semibold">
          {title || t.list.unknown}
        </h2>
        <div className="flex gap-1.5 text-[13px] text-muted-foreground">
          <span className="truncate">{subtitleOf(conversation, t)}</span>
          {line && (
            <>
              <span aria-hidden="true">·</span>
              <LineName line={line} className="max-w-[60%] flex-none" />
            </>
          )}
        </div>
      </div>
      <Menu
        trigger={
          <Button
            variant="ghost"
            size="icon"
            aria-label={t.common.more}
            className="px-0"
          >
            <Icon name="more" size={22} />
          </Button>
        }
      >
        {addresses.length === 1 && (
          <MenuItem icon="copy" onClick={() => void copy(addresses.join())}>
            {t.thread.copyNumber}
          </MenuItem>
        )}
        <MenuItem icon="trash" destructive onClick={() => setAsking(true)}>
          {t.remove.conversation}
        </MenuItem>
      </Menu>
      <Confirm
        open={asking}
        onOpenChange={setAsking}
        title={t.remove.conversationTitle}
        action={t.common.delete}
        onConfirm={() => {
          setAsking(false);
          void deleteOnPhone({ conversationId: id });
          void navigate(list);
        }}
      >
        {t.remove.conversationBody}
      </Confirm>
    </header>
  );
}

function Texts({ conversation }: { conversation: Conversation }) {
  const t = useT();
  const times = useTimes();
  const now = useNow();
  const { people, inPhone } = useInbox();
  const [params] = useSearchParams();
  const wanted = params.get("text");
  const { items, addresses } = conversation;
  const group = addresses.length > 1;
  const wantedIndex = items.findIndex((item) => item.id === wanted);
  const [limit, setLimit] = useState(PAGE);
  const shown = items.slice(
    -Math.max(limit, wantedIndex < 0 ? 0 : items.length - wantedIndex + 5),
  );
  const lastOutgoing = items.findLast((item) => item.outgoing);
  const lastCode = items.findLast((item) => item.code);
  const changes = lineChanges(items);

  const scroller = useRef<HTMLDivElement>(null);
  const atEnd = useRef(true);
  const newest = items.at(-1)?.id;
  const newestIsMine = items.at(-1)?.outgoing;
  // Stay at the end, unless the user is reading something further up.
  useLayoutEffect(() => {
    const element = scroller.current;
    if (element && (atEnd.current || newestIsMine)) {
      element.scrollTop = element.scrollHeight;
    }
  }, [newest, newestIsMine]);
  // Pictures arrive later and push the end down.
  useEffect(() => {
    const element = scroller.current;
    const content = element?.firstElementChild;
    if (!element || !content) return;
    const observer = new ResizeObserver(() => {
      if (atEnd.current) element.scrollTop = element.scrollHeight;
    });
    observer.observe(content);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);
  useLayoutEffect(() => {
    if (!wanted) return;
    atEnd.current = false;
    scroller.current
      ?.querySelector(`[data-text="${CSS.escape(wanted)}"]`)
      ?.scrollIntoView({ block: "center" });
  }, [wanted]);

  const nameOf = (address: string) =>
    people.find((person) => person.address === address)?.name ??
    formatAddress(address);

  return (
    <div
      ref={scroller}
      onScroll={({ currentTarget: element }) => {
        atEnd.current =
          element.scrollHeight - element.scrollTop - element.clientHeight < 60;
      }}
      className="min-h-0 flex-1 overflow-y-auto"
    >
      <ol
        aria-label={t.thread.texts}
        className="flex min-h-full flex-col justify-end gap-1.5 px-4 py-5 wide:px-6"
      >
        {shown.length < items.length && (
          <li className="self-center pb-2">
            <Button
              variant="secondary"
              size="small"
              onClick={() => setLimit((current) => current + PAGE)}
            >
              {t.thread.earlier}
            </Button>
          </li>
        )}
        {shown.map((item, index) => {
          const previous = shown[index - 1];
          const newDay = !previous || !sameDay(previous.at, item.at);
          const newSender = newDay || previous.from !== item.from;
          return (
            <Fragment key={item.commandId ?? item.id}>
              {newDay && (
                <li className="self-center py-2 text-[13px] text-muted-foreground">
                  {times.day(item.at, now)}
                </li>
              )}
              <Bubble
                item={item}
                sender={
                  group && newSender && item.from ? nameOf(item.from) : null
                }
                line={changes.has(item) ? item.line : null}
                inPhone={inPhone}
                showStatus={item === lastOutgoing}
                highlighted={item.id === wanted}
                onSendAgain={(line) => sendAgain(addresses, item, line)}
              />
              {item === lastCode && item.code && (
                <CodeCard
                  code={item.code}
                  line={conversation.line && item.line}
                />
              )}
            </Fragment>
          );
        })}
      </ol>
    </div>
  );
}
