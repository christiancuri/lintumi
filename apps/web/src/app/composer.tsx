import { useRef } from "react";
import type { ClipboardEvent, SubmitEvent } from "react";

import { MAX_ATTACHMENT_BYTES, NONCE_BYTES, TAG_BYTES } from "@lintumi/common";

import { Icon } from "../components/icon.tsx";
import { changeDraft, clearDraft, freeLine, useDraft } from "./drafts.ts";
import { useT } from "./i18n/language.ts";
import { useInbox } from "./lib/hooks.ts";
import { formatAddress } from "./lib/numbers.ts";
import { sendText } from "./lib/outbox.ts";
import { usualLine } from "./lib/sims.ts";
import type { Line, SimRef } from "./lib/sims.ts";
import { Button } from "./ui/button.tsx";
import { LineName } from "./ui/line.tsx";
import { Menu, MenuChoice, MenuChoices } from "./ui/menu.tsx";
import { toast } from "./ui/toast.tsx";

const MAX_FILE_BYTES = MAX_ATTACHMENT_BYTES - NONCE_BYTES - TAG_BYTES;

interface ComposerProps {
  /** Whose draft it is. */
  draftId: string;
  addresses: string[];
  placeholder: string;
  /** What this conversation used last. */
  usual: SimRef;
  autoFocus?: boolean;
  onSent?: () => void;
}

export function Composer({
  draftId,
  addresses,
  placeholder,
  usual,
  autoFocus = false,
  onSent,
}: ComposerProps) {
  const t = useT();
  const draft = useDraft(draftId);
  const inbox = useInbox();
  const picker = useRef<HTMLInputElement>(null);
  const field = useRef<HTMLTextAreaElement>(null);
  const { inPhone } = inbox;
  const line =
    inPhone.find(({ id }) => id === draft.simId) ?? usualLine(inPhone, usual);
  // Null when the phone never said which SIM: then it chooses.
  const sim = line ? line.slot : (draft.sim ?? usual.sim ?? inbox.sim);
  const { body, files } = draft;
  const canSend =
    addresses.length > 0 && (body.trim() !== "" || files.length > 0);

  const addFiles = (added: File[]) => {
    const fitting = added.filter((file) => file.size <= MAX_FILE_BYTES);
    if (fitting.length < added.length) toast(t.thread.filesTooLarge);
    if (fitting.length > 0) {
      changeDraft(draftId, { files: [...files, ...fitting] });
    }
  };

  const submit = async (event?: SubmitEvent) => {
    event?.preventDefault();
    if (!canSend) return;
    const simId = line?.id ?? null;
    clearDraft(draftId, simId);
    field.current?.focus();
    try {
      await sendText({
        addresses,
        body: body.trim(),
        sim,
        simId,
        files,
      });
      freeLine(draftId, simId);
      onSent?.();
    } catch {
      changeDraft(draftId, draft);
      toast(t.errors.unknown);
    }
  };

  const paste = (event: ClipboardEvent) => {
    const pasted = [...event.clipboardData.files];
    if (pasted.length === 0) return;
    event.preventDefault();
    addFiles(pasted);
  };

  return (
    <form
      onSubmit={submit}
      className="flex flex-none items-end gap-2.5 px-4 pb-4 wide:px-6 wide:pb-6"
    >
      <div className="min-w-0 flex-1 rounded-[18px] border bg-card">
        {files.length > 0 && (
          <ul className="flex flex-wrap gap-2 px-3 pt-3">
            {files.map((file, index) => (
              <li
                key={`${index} ${file.name}`}
                className="flex max-w-full items-center gap-2 rounded-[10px] bg-secondary py-1 pr-1 pl-3 text-[13px]"
              >
                <span className="truncate">{file.name}</span>
                <button
                  type="button"
                  aria-label={t.thread.removeFile(file.name)}
                  className="rounded-lg p-1.5 hover:bg-accent"
                  onClick={() =>
                    changeDraft(draftId, {
                      files: files.filter((other) => other !== file),
                    })
                  }
                >
                  <Icon name="close" size={14} />
                </button>
              </li>
            ))}
          </ul>
        )}
        <div className="flex min-h-[50px] items-end gap-1 py-1.5 pr-1.5 pl-[18px]">
          <textarea
            ref={field}
            rows={1}
            // Only where the user just asked to write.
            autoFocus={autoFocus}
            aria-label={t.thread.message}
            placeholder={placeholder}
            value={body}
            onChange={(event) =>
              changeDraft(draftId, { body: event.target.value })
            }
            onPaste={paste}
            onKeyDown={(event) => {
              if (event.key !== "Enter" || event.shiftKey) return;
              // Enter also ends the composition of an accent or a character.
              if (event.nativeEvent.isComposing) return;
              event.preventDefault();
              void submit();
            }}
            className="field-sizing-content max-h-40 min-w-0 flex-1 resize-none self-center bg-transparent py-1.5 text-[15px] outline-none placeholder:truncate placeholder:text-muted-foreground"
          />
          <input
            ref={picker}
            type="file"
            multiple
            hidden
            accept="image/*,video/*,audio/*"
            onChange={(event) => {
              addFiles([...(event.target.files ?? [])]);
              event.target.value = "";
            }}
          />
          <Button
            variant="ghost"
            aria-label={t.thread.attach}
            title={t.thread.attach}
            className="size-[38px] rounded-xl px-0 text-muted-foreground"
            onClick={() => picker.current?.click()}
          >
            <Icon name="attach" />
          </Button>
          {line && inPhone.length > 1 && (
            <LineChoice
              line={line}
              lines={inPhone}
              onChange={(simId) => changeDraft(draftId, { simId })}
            />
          )}
          {/* A phone that does not name its lines. */}
          {sim && inbox.lines.size === 0 && (
            <Button
              variant="secondary"
              size="small"
              aria-label={t.thread.simChange(sim)}
              title={t.thread.simChange(sim)}
              onClick={() => changeDraft(draftId, { sim: sim === 1 ? 2 : 1 })}
            >
              {t.thread.sim(sim)}
            </Button>
          )}
        </div>
      </div>
      <Button
        type="submit"
        size="send"
        aria-label={t.thread.send}
        disabled={!canSend}
        className="px-0"
      >
        <Icon name="send" size={22} strokeWidth={2.2} />
      </Button>
    </form>
  );
}

interface LineChoiceProps {
  line: Line;
  lines: Line[];
  onChange: (id: string) => void;
}

function LineChoice({ line, lines, onChange }: LineChoiceProps) {
  const t = useT();
  const label = t.thread.lineChange(line.name);
  return (
    <Menu
      trigger={
        <Button
          variant="secondary"
          size="small"
          aria-label={label}
          title={label}
          className="px-2.5"
        >
          <LineName line={line} className="max-w-28 wide:max-w-52" />
        </Button>
      }
    >
      <MenuChoices
        label={t.thread.lines}
        value={line.id ?? ""}
        onChange={onChange}
      >
        {lines.map((item) => (
          <MenuChoice key={item.id} value={item.id ?? ""}>
            <LineName line={item} className="font-medium" />
            {item.number && (
              <span className="block pl-[18px] text-[13px] text-muted-foreground">
                {formatAddress(item.number)}
              </span>
            )}
          </MenuChoice>
        ))}
      </MenuChoices>
    </Menu>
  );
}
