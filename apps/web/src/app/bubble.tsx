import { useState } from "react";
import type { ReactNode } from "react";

import { Icon } from "../components/icon.tsx";
import { Attachment } from "./attachments.tsx";
import { useT } from "./i18n/language.ts";
import { cn } from "./lib/cn.ts";
import { displayCode } from "./lib/code-detector.ts";
import type { TextItem, TextStatus } from "./lib/conversations.ts";
import { useCopy } from "./lib/hooks.ts";
import { cancelText, deleteOnPhone, dismissText } from "./lib/outbox.ts";
import { Button } from "./ui/button.tsx";
import { Confirm } from "./ui/confirm.tsx";
import { Menu, MenuItem } from "./ui/menu.tsx";
import { toast } from "./ui/toast.tsx";

/** Web addresses become links; everything else stays text. */
function linked(body: string): ReactNode[] {
  return body
    .split(/(https?:\/\/[^\s<>"]+[^\s<>".,;:!?)\]'])/g)
    .map((part, i) =>
      i % 2 === 1 ? (
        <a
          key={i}
          href={part}
          target="_blank"
          rel="noopener noreferrer"
          className="underline underline-offset-2"
        >
          {part}
        </a>
      ) : (
        part
      ),
    );
}

const PROBLEMS: TextStatus[] = ["failed", "expired", "uncertain"];

interface BubbleProps {
  item: TextItem;
  /** Who wrote it, in a group. */
  sender: string | null;
  /** Show the status of a text that went out as it should. */
  showStatus: boolean;
  highlighted: boolean;
  onSendAgain: () => Promise<void>;
}

export function Bubble({
  item,
  sender,
  showStatus,
  highlighted,
  onSendAgain,
}: BubbleProps) {
  const t = useT();
  const { outgoing, body, attachments, status } = item;
  const settled = status === "sent" || status === "delivered";
  return (
    <li
      data-text={item.id}
      className={cn(
        "group flex max-w-[min(85%,560px)] flex-col gap-1",
        outgoing ? "items-end self-end" : "items-start self-start",
      )}
    >
      {sender && (
        <span className="px-1 pt-1 text-xs text-muted-foreground">
          {sender}
        </span>
      )}
      {attachments.map((file) => (
        <Attachment
          key={file.id}
          file={file}
          uploaded={status !== "waiting" && status !== "cancelling"}
        />
      ))}
      <div
        className={cn(
          "flex max-w-full items-center gap-1",
          outgoing && "flex-row-reverse",
        )}
      >
        {(body || attachments.length === 0) && (
          <div
            className={cn(
              "min-w-0 px-[15px] py-[9px] text-[15px] wrap-anywhere whitespace-pre-wrap",
              outgoing
                ? "rounded-[18px_18px_5px_18px] bg-bubble text-white"
                : "rounded-[18px_18px_18px_5px] bg-secondary",
              status && !settled && "opacity-70",
              highlighted && "outline-2 outline-offset-2 outline-primary",
              !item.readable && "text-muted-foreground italic",
            )}
          >
            {item.readable ? linked(body) : t.thread.unreadable}
          </div>
        )}
        <TextMenu item={item} />
      </div>
      {status && (!settled || showStatus) && (
        <StatusLine item={item} status={status} onSendAgain={onSendAgain} />
      )}
    </li>
  );
}

function TextMenu({ item }: { item: TextItem }) {
  const t = useT();
  const { copy } = useCopy();
  const [asking, setAsking] = useState(false);
  const { messageId, body, status } = item;
  const canDelete = messageId !== null && status !== "deleting";
  if (!body && !canDelete) return null;
  return (
    <>
      <Menu
        trigger={
          <Button
            variant="ghost"
            aria-label={t.thread.options}
            className="size-8 rounded-full px-0 text-muted-foreground opacity-0 group-hover:opacity-100 focus-visible:opacity-100 data-popup-open:opacity-100 pointer-coarse:opacity-60"
          >
            <Icon name="more" size={16} />
          </Button>
        }
      >
        {body && (
          <MenuItem
            icon="copy"
            onClick={() =>
              void copy(body).then((ok) => !ok && toast(t.thread.copyFailed))
            }
          >
            {t.thread.copyText}
          </MenuItem>
        )}
        {canDelete && (
          <MenuItem icon="trash" destructive onClick={() => setAsking(true)}>
            {t.remove.text}
          </MenuItem>
        )}
      </Menu>
      <Confirm
        open={asking}
        onOpenChange={setAsking}
        title={t.remove.textTitle}
        action={t.common.delete}
        onConfirm={() => {
          setAsking(false);
          if (messageId) void deleteOnPhone({ messageIds: [messageId] });
        }}
      >
        {t.remove.textBody}
      </Confirm>
    </>
  );
}

interface StatusLineProps {
  item: TextItem;
  status: TextStatus;
  onSendAgain: () => Promise<void>;
}

function StatusLine({ item, status, onSendAgain }: StatusLineProps) {
  const t = useT();
  const [busy, setBusy] = useState(false);
  const { commandId, messageId } = item;
  const problem = PROBLEMS.includes(status);
  const cancellable = status === "waiting" || status === "queued";

  const run = (work: () => Promise<void>, failure: string) => {
    setBusy(true);
    void work()
      .catch(() => toast(failure))
      .finally(() => setBusy(false));
  };

  return (
    <div
      className={cn(
        "flex flex-wrap items-center justify-end gap-x-1 px-1 text-xs text-muted-foreground",
        problem && "text-destructive",
      )}
    >
      <span>{t.status[status]}</span>
      {cancellable && commandId && (
        <Button
          variant="link"
          size="inline"
          disabled={busy}
          onClick={() =>
            run(() => cancelText(commandId), t.status.cancelFailed)
          }
        >
          {t.common.cancel}
        </Button>
      )}
      {problem && (
        <span className="flex gap-x-1">
          <Button
            variant="link"
            size="inline"
            disabled={busy}
            onClick={() => run(onSendAgain, t.errors.unknown)}
          >
            {t.status.sendAgain}
          </Button>
          {commandId && !messageId && (
            <Button
              variant="link"
              size="inline"
              disabled={busy}
              onClick={() =>
                run(() => dismissText(commandId), t.errors.unknown)
              }
            >
              {t.status.dismiss}
            </Button>
          )}
        </span>
      )}
    </div>
  );
}

/** The code of the text above it, large and ready to copy. */
export function CodeCard({ code }: { code: string }) {
  const t = useT();
  const { copied, copy } = useCopy();
  return (
    <li className="mt-1 flex max-w-full items-center gap-5 self-start rounded-2xl bg-code-soft py-2.5 pr-2.5 pl-[18px]">
      <span className="font-mono text-2xl font-semibold">
        {displayCode(code)}
      </span>
      <Button
        variant="code"
        className="rounded-xl px-[18px]"
        onClick={() =>
          void copy(code).then((ok) => !ok && toast(t.thread.copyFailed))
        }
      >
        <Icon name={copied ? "check" : "copy"} size={17} />
        <span aria-live="polite">
          {copied ? t.common.copied : t.thread.copyCode}
        </span>
      </Button>
    </li>
  );
}
