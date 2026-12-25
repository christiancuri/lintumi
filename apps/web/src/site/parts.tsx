import type { ReactNode } from "react";

import { Icon } from "../components/icon.tsx";
import {
  ANDROID,
  AUTHOR_URL,
  MAC_URL,
  SOURCE_URL,
  WINDOWS_URL,
} from "../config.ts";
import type { SiteContent } from "./content/en.ts";

const BADGE =
  "inline-flex h-[60px] items-center justify-center gap-3 rounded-xl border border-[#a6a6a6] bg-black pr-5 pl-4 whitespace-nowrap text-white";
const BUTTON =
  "inline-flex h-[60px] items-center justify-center gap-2.5 rounded-xl border px-[18px] text-[17px] font-semibold whitespace-nowrap";

function PlayLogo() {
  return (
    <svg aria-hidden="true" width="26" height="28" viewBox="0 0 26 28">
      <path
        d="M2 1.500 14 14 2 26.500C1.300 26.200 1 25.600 1 24.800V3.200C1 2.400 1.300 1.800 2 1.500Z"
        fill="#00C3FF"
      />
      <path
        d="M2 1.500C2.600 1.200 3.300 1.300 4 1.700L18 9.800 14 14Z"
        fill="#00E676"
      />
      <path
        d="M2 26.500C2.600 26.800 3.300 26.700 4 26.300L18 18.200 14 14Z"
        fill="#FF3D47"
      />
      <path
        d="M18 9.800 23.500 13C24.500 13.600 24.500 14.400 23.500 15L18 18.200 14 14Z"
        fill="#FFCE00"
      />
    </svg>
  );
}

export function GitHubLogo({ size }: { size: number }) {
  return (
    <svg
      aria-hidden="true"
      width={size}
      height={size}
      viewBox="0 0 16 16"
      fill="currentColor"
      className="block flex-none"
    >
      <path d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27s1.36.09 2 .27c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.01 8.01 0 0 0 16 8c0-4.42-3.58-8-8-8Z" />
    </svg>
  );
}

function TwoLines({ top, main }: { top: string; main: string }) {
  return (
    <span className="flex flex-col leading-[1.1]">
      <span className="text-xs">{top}</span>
      <span className="text-[21px] font-medium">{main}</span>
    </span>
  );
}

/** The Play badge only once Google has approved the app: see config.ts. */
function AndroidButton({ t }: { t: SiteContent["android"] }) {
  if (ANDROID.stage === "released") {
    return (
      <a href={ANDROID.url} aria-label={t.playLabel} className={BADGE}>
        <PlayLogo />
        <TwoLines top={t.playTop} main="Google Play" />
      </a>
    );
  }
  const { top, main } = t[ANDROID.stage];
  return (
    <a href={ANDROID.url} className={BADGE}>
      <Icon name="phone" size={26} />
      <TwoLines top={top} main={main} />
    </a>
  );
}

interface DownloadsProps {
  t: SiteContent;
  /** Also a button that opens the web app. */
  web?: boolean;
}

/** The phone in one row, the computers in the next; one column on a phone. */
export function Downloads({ t, web = false }: DownloadsProps) {
  const row = "flex flex-wrap gap-3 *:grow";
  const computer = `${BUTTON} border-white bg-white text-[#0b1614]`;
  return (
    <div className="flex max-w-[540px] flex-col gap-3">
      <div className={row}>
        <AndroidButton t={t.android} />
        {web && (
          <a href="/app" className={`${BUTTON} border-[#8ccbc5] text-white`}>
            <Icon name="globe" size={21} />
            {t.nav.openApp}
          </a>
        )}
      </div>
      <div className={row}>
        <a href={MAC_URL} className={computer}>
          <Icon name="laptop" size={21} />
          {t.computers.mac}
        </a>
        <a href={WINDOWS_URL} className={computer}>
          <Icon name="desktop" size={21} />
          {t.computers.windows}
        </a>
      </div>
    </div>
  );
}

export function SourceButton({ children }: { children: ReactNode }) {
  return (
    <a
      href={SOURCE_URL}
      className={`${BUTTON} border-[#0b1614] bg-[#0b1614] text-white`}
    >
      <GitHubLogo size={22} />
      {children}
    </a>
  );
}

interface FooterProps {
  t: SiteContent;
  /** The same page in the other language. */
  otherPath: string;
}

export function Footer({ t, otherPath }: FooterProps) {
  const link = "py-1 underline underline-offset-2 hover:text-white";
  return (
    <footer className="gutter flex flex-wrap items-center gap-x-7 gap-y-2 bg-[#083f3d] pt-7 pb-9 text-[15px] text-[#d8eeeb]">
      <span className="flex-[1_1_100%] sm:flex-[1_1_260px]">
        {t.footer.madeBy}{" "}
        <a href={AUTHOR_URL} className={`${link} font-semibold text-white`}>
          christiancuri.dev
        </a>
      </span>
      <a href={`${t.base}/privacy`} className={link}>
        {t.footer.privacy}
      </a>
      <a href={`${t.base}/terms`} className={link}>
        {t.footer.terms}
      </a>
      <a href={`${t.base}/delete-account`} className={link}>
        {t.footer.deleteAccount}
      </a>
      <a href={SOURCE_URL} className={`${link} inline-flex items-center gap-2`}>
        <GitHubLogo size={17} />
        {t.footer.source}
      </a>
      <a
        href={otherPath}
        hrefLang={t.otherLanguage.lang}
        lang={t.otherLanguage.lang}
        className={link}
      >
        {t.otherLanguage.name}
      </a>
      {ANDROID.stage === "released" && (
        <span className="flex-[1_1_100%] text-[13px]">
          {t.android.trademark}
        </span>
      )}
    </footer>
  );
}
