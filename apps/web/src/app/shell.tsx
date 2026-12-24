import { useEffect } from "react";
import { Outlet, useNavigate } from "react-router";

import { ContactList } from "./contact-list.tsx";
import { ConversationList } from "./conversation-list.tsx";
import { cn } from "./lib/cn.ts";
import { useInbox } from "./lib/hooks.ts";
import { SEARCH_ID } from "./list-pane.tsx";
import { BottomNav, SideNav } from "./nav.tsx";
import { SECTIONS, useSection } from "./section.ts";

const isMac = /Mac/.test(navigator.userAgent);

/** Command or Control K goes to the search, from anywhere. */
function useSearchShortcut(): void {
  const navigate = useNavigate();
  const { section, open } = useSection();
  useEffect(() => {
    const listen = (event: KeyboardEvent) => {
      const modifier = isMac ? event.metaKey : event.ctrlKey;
      if (!modifier || event.key.toLowerCase() !== "k") return;
      event.preventDefault();
      const field = document.getElementById(SEARCH_ID);
      if (field?.offsetParent) {
        field.focus();
        return;
      }
      // The list is covered, or this section has none.
      const path =
        section === "settings"
          ? "/"
          : SECTIONS.find(({ name }) => name === section)?.path;
      void Promise.resolve(navigate(path ?? "/")).then(() =>
        requestAnimationFrame(() =>
          document.getElementById(SEARCH_ID)?.focus(),
        ),
      );
    };
    document.addEventListener("keydown", listen);
    return () => document.removeEventListener("keydown", listen);
  }, [navigate, section, open]);
}

function useTitle(): void {
  const { conversations } = useInbox();
  const unread = conversations.reduce((sum, item) => sum + item.unread, 0);
  useEffect(() => {
    document.title = unread > 0 ? `(${unread}) lintumi` : "lintumi";
  }, [unread]);
}

/** List and conversation side by side, or one at a time on a narrow screen. */
export function Shell() {
  const { section, open } = useSection();
  useSearchShortcut();
  useTitle();
  return (
    <div className="flex h-full flex-col wide:flex-row">
      <SideNav />
      {(section === "messages" || section === "codes") && (
        <ConversationList key={section} section={section} covered={open} />
      )}
      {section === "contacts" && <ContactList covered={open} />}
      <main
        className={cn("min-h-0 min-w-0 flex-1 wide:block", !open && "hidden")}
      >
        <Outlet />
      </main>
      {(!open || section === "settings") && <BottomNav />}
    </div>
  );
}
