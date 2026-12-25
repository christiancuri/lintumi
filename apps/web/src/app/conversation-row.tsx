import { Link } from "react-router";

import type { Dictionary } from "./i18n/en.ts";
import { useT, useTimes } from "./i18n/language.ts";
import { cn } from "./lib/cn.ts";
import { displayCode } from "./lib/code-detector.ts";
import type { TextItem } from "./lib/conversations.ts";
import type { SearchHit } from "./lib/search.ts";
import { Avatar } from "./ui/avatar.tsx";
import { LineMark } from "./ui/line.tsx";

export function fileLabel(mime: string, t: Dictionary["file"]): string {
  if (mime.startsWith("image/")) return t.photo;
  if (mime.startsWith("video/")) return t.video;
  if (mime.startsWith("audio/")) return t.audio;
  return t.file;
}

function previewOf(item: TextItem, t: Dictionary): string {
  const [file] = item.attachments;
  let text = item.body.replaceAll("\n", " ");
  if (!item.readable) text = t.thread.unreadable;
  else if (!text && file) text = fileLabel(file.mime, t.file);
  const line = item.outgoing ? t.list.you(text) : text;
  switch (item.status) {
    case "failed":
    case "expired":
      return `${t.status.failed}: ${text}`;
    case "waiting":
    case "queued":
    case "sending":
      return `${t.status.sending}: ${text}`;
    default:
      return line;
  }
}

interface ConversationRowProps {
  hit: SearchHit;
  to: string;
  selected: boolean;
  now: number;
}

export function ConversationRow({
  hit,
  to,
  selected,
  now,
}: ConversationRowProps) {
  const t = useT();
  const times = useTimes();
  const { conversation, item } = hit;
  const { title, person, code, unread, last, line, deleting } = conversation;
  return (
    <Link
      to={to}
      data-row
      aria-current={selected ? "true" : undefined}
      className={cn(
        "flex w-full flex-none items-center gap-3 rounded-[14px] p-2.5",
        selected ? "bg-accent" : "hover:bg-secondary/60",
        deleting && "opacity-50",
      )}
    >
      <Avatar
        title={title}
        person={person}
        code={code ? (unread > 0 ? "new" : "old") : null}
      />
      <span className="flex min-w-0 flex-1 flex-col gap-px">
        <span className="flex items-baseline gap-2">
          <span
            className={cn(
              "min-w-0 flex-1 truncate text-[15px]",
              unread > 0 ? "font-semibold" : "font-medium",
            )}
          >
            {title || t.list.unknown}
          </span>
          {unread > 0 && (
            <span className="sr-only">{t.list.unreadCount(unread)}</span>
          )}
          <span
            className={cn(
              "text-xs",
              unread > 0 ? "text-primary" : "text-muted-foreground",
            )}
          >
            {times.short((item ?? last).at, now)}
          </span>
        </span>
        <span className="flex items-center gap-2">
          <span className="min-w-0 flex-1 truncate text-[13px] text-muted-foreground">
            {deleting ? t.status.deleting : previewOf(item ?? last, t)}
          </span>
          {code && (
            <span className="rounded-lg bg-code-soft px-2 py-0.5 font-mono text-xs font-semibold text-code-ink">
              {displayCode(code)}
            </span>
          )}
          {line && <LineMark line={line} />}
        </span>
      </span>
    </Link>
  );
}
