import type { QueryClient } from "@tanstack/react-query";
import { useRef } from "react";
import { createQuery } from "react-query-kit";

import { EPOCH_HEADER, openAttachment } from "@lintumi/common";
import type { AttachmentInfo } from "@lintumi/common";

import { Icon } from "../components/icon.tsx";
import { fileLabel } from "./conversation-row.tsx";
import { useT } from "./i18n/language.ts";
import { currentBundle } from "./lib/bundle.ts";
import { useSeen } from "./lib/hooks.ts";
import { ApiError } from "./lib/http.ts";
import { authorized } from "./lib/session.ts";
import { Spinner } from "./ui/spinner.tsx";

/**
 * Types that are safe to show. Whoever sent the text chose the type, so
 * anything else (an SVG, a web page) is only ever offered as a download.
 */
const IMAGES = ["image/jpeg", "image/png", "image/gif", "image/webp"];
const isPlayable = (mime: string) => /^(audio|video)\/[\w.+-]+$/.test(mime);

const QUERY_KEY = "attachment";

/** Frees each decrypted file once nothing has shown it for a while. */
export function freeAttachments(client: QueryClient): void {
  client.getQueryCache().subscribe(({ type, query }) => {
    const url: unknown = query.state.data;
    if (type !== "removed" || query.queryKey[0] !== QUERY_KEY) return;
    if (typeof url === "string") URL.revokeObjectURL(url);
  });
}

/** The address of the decrypted file, in this browser's memory. */
const useAttachment = createQuery<string, { id: string; mime: string }>({
  queryKey: [QUERY_KEY],
  fetcher: async ({ id, mime }, { signal }) => {
    const response = await authorized(`/attachments/${id}`, { signal });
    const bytes = await openAttachment(currentBundle(), id, {
      epoch: Number(response.headers.get(EPOCH_HEADER)),
      bytes: new Uint8Array(await response.arrayBuffer()),
    });
    const safe = IMAGES.includes(mime) || isPlayable(mime);
    const type = safe ? mime : "application/octet-stream";
    return URL.createObjectURL(new Blob([bytes], { type }));
  },
  staleTime: Infinity,
  retry: (count, error) => !(error instanceof ApiError) && count < 2,
});

interface AttachmentProps {
  file: AttachmentInfo;
  /** False while the file is still on its way to the server. */
  uploaded: boolean;
}

export function Attachment({ file, uploaded }: AttachmentProps) {
  const t = useT();
  const ref = useRef<HTMLDivElement>(null);
  const seen = useSeen(ref);
  const { id, mime, name } = file;
  const query = useAttachment({
    variables: { id, mime },
    enabled: seen && uploaded,
  });
  const url = query.data;
  const label = name || fileLabel(mime, t.file);

  if (url && IMAGES.includes(mime)) {
    return (
      <a href={url} target="_blank" rel="noopener noreferrer">
        <img
          src={url}
          alt={fileLabel(mime, t.file)}
          className="max-h-80 max-w-full rounded-[14px]"
        />
      </a>
    );
  }
  if (url && mime.startsWith("video/") && isPlayable(mime)) {
    return (
      <video controls src={url} className="max-h-80 max-w-full rounded-[14px]">
        <track kind="captions" />
      </video>
    );
  }
  if (url && isPlayable(mime)) {
    return (
      <audio controls src={url} className="max-w-full">
        <track kind="captions" />
      </audio>
    );
  }
  return (
    <div
      ref={ref}
      className="flex items-center gap-3 rounded-[14px] border bg-card px-3.5 py-3 text-foreground"
    >
      {query.isFetching ? <Spinner /> : <Icon name="file" />}
      <span className="min-w-0 truncate">
        {query.isError ? t.file.failed : label}
      </span>
      {url && (
        <a
          href={url}
          download={label}
          className="font-semibold text-primary hover:underline"
        >
          {t.file.download}
        </a>
      )}
    </div>
  );
}
