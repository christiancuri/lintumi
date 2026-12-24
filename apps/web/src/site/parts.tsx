import type { ReactNode } from "react";

import { Icon } from "../components/icon.tsx";
import { ANDROID, MAC_URL, SOURCE_URL } from "../config.ts";
import type { SiteContent } from "./content/en.ts";

const BADGE =
  "inline-flex h-[60px] items-center gap-3 rounded-xl border border-[#a6a6a6] bg-black pr-5 pl-4 whitespace-nowrap text-white";
const BUTTON =
  "inline-flex h-[60px] items-center gap-2.5 rounded-xl border px-[22px] text-[17px] font-semibold whitespace-nowrap";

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

function TwoLines({ top, main }: { top: string; main: string }) {
  return (
    <span className="flex flex-col leading-[1.1]">
      <span className="text-xs">{top}</span>
      <span className="text-[21px] font-medium">{main}</span>
    </span>
  );
}

/** The Play badge only once Google has approved the app: see config.ts. */
export function AndroidButton({ t }: { t: SiteContent["android"] }) {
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

export function MacButton({ t }: { t: SiteContent["mac"] }) {
  return (
    <a
      href={MAC_URL}
      className={`${BUTTON} border-white bg-white text-[#0b1614]`}
    >
      <Icon name="laptop" size={21} />
      {t.download}
    </a>
  );
}

export function WebAppButton({ children }: { children: ReactNode }) {
  return (
    <a href="/app" className={`${BUTTON} border-[#8ccbc5] text-white`}>
      <Icon name="globe" size={21} />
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
    <footer className="gutter flex flex-wrap gap-x-7 gap-y-2 bg-[#083f3d] pt-7 pb-9 text-[15px] text-[#d8eeeb]">
      <span className="flex-[1_1_100%] sm:flex-[1_1_260px]">{t.footer.by}</span>
      <a href={`${t.base}/privacy`} className={link}>
        {t.footer.privacy}
      </a>
      <a href={`${t.base}/terms`} className={link}>
        {t.footer.terms}
      </a>
      <a href={SOURCE_URL} className={link}>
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
