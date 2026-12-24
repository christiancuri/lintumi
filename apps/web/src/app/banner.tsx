import { Link } from "react-router";

import { Icon } from "../components/icon.tsx";
import { useT } from "./i18n/language.ts";
import { useNow } from "./lib/hooks.ts";
import { useClient } from "./lib/store.ts";

/** Phones drop their connection for a moment now and then. */
const GRACE_MS = 60_000;

const BOX =
  "mx-5 mt-3 flex flex-none items-start gap-3 rounded-[14px] bg-secondary px-3.5 py-3 text-[13px]";

/** Says why texts are not moving. Nothing while everything works. */
export function OfflineBanner() {
  const t = useT();
  const now = useNow();
  const { phone, connection, keyRefused } = useClient();
  if (keyRefused) {
    return (
      <div role="alert" className={`${BOX} text-destructive`}>
        <Icon name="lock" size={18} />
        <span>
          {t.phone.keyRefused}{" "}
          <Link to="/settings" className="font-semibold underline">
            {t.phone.keyRefusedAction}
          </Link>
        </span>
      </div>
    );
  }
  const phoneGone =
    phone && !phone.online && now - (phone.lastSeenAt ?? 0) > GRACE_MS;
  if (connection !== "lost" && !phoneGone) return null;
  const lost = connection === "lost";
  return (
    <div role="status" className={`${BOX} text-muted-foreground`}>
      <Icon name={lost ? "globe" : "phone"} size={18} />
      <span>{lost ? t.phone.noConnectionBanner : t.phone.offlineBanner}</span>
    </div>
  );
}
