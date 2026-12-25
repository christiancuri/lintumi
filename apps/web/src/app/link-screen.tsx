import { useEffect, useState } from "react";
import type { ReactNode } from "react";

import { Bird } from "../components/bird.tsx";
import { Icon } from "../components/icon.tsx";
import { chooseLanguage, useLanguage, useT } from "./i18n/language.ts";
import type { Language } from "./i18n/language.ts";
import { openClient } from "./lib/client.ts";
import { deviceName } from "./lib/device-name.ts";
import { ApiError } from "./lib/http.ts";
import { linkBrowser } from "./lib/linking.ts";
import type { LinkingStep } from "./lib/linking.ts";
import { useClient } from "./lib/store.ts";
import { Qr } from "./qr.tsx";
import { Spinner } from "./ui/spinner.tsx";

type Step =
  | Exclude<LinkingStep, { step: "lost" }>
  | { step: "making" }
  | { step: "failed"; tooMany: boolean };

/** One QR code after another, each until it is used or expires. */
function useLinking(): { step: Step; restart: () => void } {
  const [attempt, setAttempt] = useState(0);
  const [step, setStep] = useState<Step>({ step: "making" });
  useEffect(() => {
    const stop = new AbortController();
    const { signal } = stop;
    const show = (next: Step | LinkingStep) => {
      if (signal.aborted) return;
      if (next.step === "lost") setAttempt((current) => current + 1);
      else setStep(next);
    };
    show({ step: "making" });
    // Not in the effect's dependencies: another language is not another code.
    const name = deviceName(navigator.userAgent, useLanguage.getState().t.link);
    linkBrowser(name, signal, show)
      .then((linked) => (linked ? openClient() : undefined))
      .catch((error: unknown) => {
        const tooMany = error instanceof ApiError && error.status === 429;
        show({ step: "failed", tooMany });
      });
    return () => stop.abort();
  }, [attempt]);
  return { step, restart: () => setAttempt((current) => current + 1) };
}

function Frame({ children }: { children: ReactNode }) {
  const { t, language } = useLanguage();
  const languages: [Language, string][] = [
    ["en", "English"],
    ["pt", "Português"],
  ];
  return (
    <div className="flex h-full flex-col overflow-y-auto bg-brand px-[clamp(20px,5vw,72px)] pt-7 pb-12 text-[17px] leading-normal text-white">
      <header className="flex flex-none items-center gap-3">
        <a
          href={language === "pt" ? "/pt-br" : "/"}
          className="flex items-center gap-3"
        >
          <Bird size={38} />
          <span className="text-[21px] font-semibold">lintumi</span>
        </a>
        <span className="flex-1" />
        <div role="group" aria-label={t.link.language} className="flex gap-1">
          {languages.map(([value, name]) => (
            <button
              key={value}
              type="button"
              lang={value === "pt" ? "pt-BR" : "en"}
              aria-pressed={language === value}
              onClick={() => chooseLanguage(value)}
              className="rounded-lg px-2.5 py-1.5 text-[15px] aria-pressed:bg-brand-dark aria-pressed:font-semibold"
            >
              {name}
            </button>
          ))}
        </div>
      </header>
      {children}
    </div>
  );
}

export function LinkScreen() {
  const t = useT();
  const notice = useClient((state) => state.notice);
  const { step, restart } = useLinking();
  return (
    <Frame>
      <main className="flex flex-1 flex-wrap items-center justify-center gap-x-24 gap-y-12 py-10">
        <div className="min-w-0 flex-[0_1_500px]">
          {notice && (
            <p
              role="status"
              className="mb-6 rounded-2xl bg-brand-dark px-4 py-3 text-[15px]"
            >
              {t.link.unlinked}
            </p>
          )}
          <h1 className="mb-5 font-serif text-[clamp(44px,6vw,76px)] leading-none tracking-[-0.02em]">
            {t.link.title}
          </h1>
          <ol className="list-decimal pl-[22px]">
            {t.link.steps.map((text) => (
              <li key={text} className="py-2 pl-1.5">
                {text}
              </li>
            ))}
          </ol>
          <p className="mt-6 flex max-w-[440px] gap-3 text-[15px]">
            <Icon name="lock" size={22} />
            <span>{t.link.privacy}</span>
          </p>
        </div>
        <div className="relative w-full min-w-0 flex-[0_1_412px] rounded-[32px] bg-white p-6 text-[#0b1614] wide:p-9">
          <div className="relative flex aspect-square w-full items-center justify-center">
            <Code step={step} onRestart={restart} />
          </div>
        </div>
      </main>
    </Frame>
  );
}

function Code({ step, onRestart }: { step: Step; onRestart: () => void }) {
  const t = useT();
  if (step.step === "scan") {
    return (
      <>
        {/* The fake phone of a developer reads it from here. */}
        <div
          className="w-full"
          data-link={import.meta.env.DEV ? step.link : undefined}
        >
          <Qr text={step.link} label={t.link.qr} />
        </div>
        <span className="absolute top-1/2 left-1/2 size-[23.5%] -translate-1/2 rounded-[27.5%] bg-white p-[1.76%]">
          <span className="flex size-full items-center justify-center rounded-[27.5%] bg-brand">
            <Bird size={48} className="size-[70%]" />
          </span>
        </span>
      </>
    );
  }
  if (step.step === "making" || step.step === "opening") {
    return (
      <p role="status" className="flex items-center gap-3 text-[#52625f]">
        <Spinner />
        {step.step === "making" ? t.link.making : t.link.opening}
      </p>
    );
  }
  let problem = t.link.expired;
  if (step.step === "refused") problem = t.link.refused;
  if (step.step === "failed") {
    problem = step.tooMany ? t.link.tooMany : t.link.failed;
  }
  return (
    <div role="alert" className="flex flex-col items-center gap-5 text-center">
      <p>{problem}</p>
      <button
        type="button"
        onClick={onRestart}
        className="h-11 rounded-[14px] bg-brand px-5 text-[15px] font-semibold text-white hover:bg-brand-dark"
      >
        {step.step === "failed" ? t.common.tryAgain : t.link.newCode}
      </button>
    </div>
  );
}

function Message({ title, text }: { title: string; text: string }) {
  return (
    <Frame>
      <main className="flex flex-1 flex-col items-center justify-center gap-5 py-10 text-center">
        <h1 className="max-w-3xl font-serif text-[clamp(44px,6vw,76px)] leading-none tracking-[-0.02em]">
          {title}
        </h1>
        <p className="max-w-xl">{text}</p>
      </main>
    </Frame>
  );
}

export function UnsupportedScreen() {
  const { link } = useT();
  return <Message title={link.unsupported} text={link.unsupportedText} />;
}

/** An old tab keeps the texts of this browser open. */
export function BlockedScreen() {
  const { link } = useT();
  return <Message title={link.blocked} text={link.blockedText} />;
}
