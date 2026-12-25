import "./app.css";

import { CSPProvider } from "@base-ui/react/csp-provider";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { z } from "zod";

import { freeAttachments } from "./attachments.tsx";
import { startClient } from "./lib/client.ts";
import { useClient } from "./lib/store.ts";
import {
  BlockedScreen,
  LinkScreen,
  UnsupportedScreen,
} from "./link-screen.tsx";
import { NewText } from "./new-text.tsx";
import { Settings } from "./settings.tsx";
import { Shell } from "./shell.tsx";
import { NothingOpen, Thread } from "./thread.tsx";
import { Toaster } from "./ui/toast.tsx";

// The CSP forbids the code zod would write to go faster.
z.config({ jitless: true });

const queryClient = new QueryClient();
freeAttachments(queryClient);
// Nothing of an account outlives its link.
useClient.subscribe(({ link }, before) => {
  if (link !== "linked" && before.link === "linked") queryClient.clear();
});

function App() {
  const link = useClient((state) => state.link);
  if (link === "loading") return null;
  if (link === "unsupported") return <UnsupportedScreen />;
  if (link === "blocked") return <BlockedScreen />;
  if (link === "none") return <LinkScreen />;
  return (
    <Routes>
      <Route element={<Shell />}>
        <Route index element={<NothingOpen />} />
        <Route path="new" element={<NewText />} />
        <Route path="c/:id" element={<Thread />} />
        <Route path="codes">
          <Route index element={<NothingOpen />} />
          <Route path=":id" element={<Thread />} />
        </Route>
        <Route path="contacts">
          <Route index element={<NothingOpen />} />
          <Route path=":id" element={<Thread />} />
        </Route>
        <Route path="settings" element={<Settings />} />
        <Route path="*" element={<Navigate replace to="/" />} />
      </Route>
    </Routes>
  );
}

const root = document.getElementById("root");
if (!root) throw new Error("No root element");

createRoot(root).render(
  <StrictMode>
    <CSPProvider disableStyleElements>
      <QueryClientProvider client={queryClient}>
        <BrowserRouter basename="/app">
          <App />
        </BrowserRouter>
        <Toaster />
      </QueryClientProvider>
    </CSPProvider>
  </StrictMode>,
);

void startClient();
