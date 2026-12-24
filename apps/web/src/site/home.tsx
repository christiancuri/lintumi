import type { ReactNode } from "react";

import { Bird } from "../components/bird.tsx";
import { Icon } from "../components/icon.tsx";
import type { IconName } from "../components/icon.tsx";
import { ANDROID, SOURCE_URL } from "../config.ts";
import type { SiteContent } from "./content/en.ts";
import { CodePicture, HeroPicture } from "./mocks.tsx";
import {
  AndroidButton,
  Footer,
  GitHubLogo,
  MacButton,
  SourceButton,
  WebAppButton,
} from "./parts.tsx";

export function Home({ t }: { t: SiteContent }) {
  return (
    <div className="overflow-hidden">
      <Hero t={t} />
      <main>
        <section
          id="codes"
          className="gutter flex flex-wrap items-center gap-x-[72px] gap-y-12 bg-code py-[88px] text-on-code"
        >
          <div className="min-w-0 flex-[1_1_400px]">
            <h2 className="display">{t.codes.title}</h2>
            <p className="mt-[22px] max-w-[460px] text-[19px]">
              {t.codes.text}
            </p>
          </div>
          <CodePicture t={t.codes} />
        </section>
        <Steps t={t.steps} />
        <Privacy t={t.privacy} />
        <section
          id="source"
          className="gutter flex flex-wrap items-center gap-x-[72px] gap-y-8 bg-[#d8eeeb] py-20"
        >
          <div className="min-w-0 flex-[1_1_480px]">
            <h2 className="display">{t.source.title}</h2>
            <p className="mt-[22px] max-w-[620px] text-[19px]">
              {t.source.text}
            </p>
          </div>
          <SourceButton>{t.source.button}</SourceButton>
        </section>
        <section className="gutter flex flex-wrap gap-x-[72px] gap-y-8 py-24">
          <h2 className="display min-w-0 flex-[1_1_320px]">
            {t.questions.title}
          </h2>
          <div className="min-w-0 flex-[2_1_520px]">
            {t.questions.list.map(({ question, answer }) => (
              <div
                key={question}
                className="border-t border-[#d9e3e0] py-[22px]"
              >
                <h3 className="mb-1.5 text-[19px] font-semibold">{question}</h3>
                <p className="text-[#52625f]">{answer}</p>
              </div>
            ))}
          </div>
        </section>
        <section
          id="download"
          className="gutter flex flex-wrap items-center gap-x-[72px] gap-y-10 bg-brand py-20 text-white"
        >
          <div className="min-w-0 flex-[1_1_480px]">
            <h2 className="display">{t.end.title}</h2>
            <div className="mt-[34px] flex flex-wrap gap-3">
              <AndroidButton t={t.android} />
              <MacButton t={t.mac} />
              <WebAppButton>{t.nav.openApp}</WebAppButton>
            </div>
          </div>
          <Bird size={290} className="flex-[0_1_290px]" />
        </section>
      </main>
      <Footer t={t} otherPath={t.otherLanguage.base || "/"} />
    </div>
  );
}

function Hero({ t }: { t: SiteContent }) {
  const link = "py-2.5 text-base font-medium hover:underline";
  return (
    <div className="gutter bg-brand text-white">
      <header className="flex flex-wrap items-center gap-x-8 gap-y-2 py-[22px]">
        <span className="flex flex-1 items-center gap-3">
          <Bird size={40} />
          <span className="text-[23px] font-semibold">lintumi</span>
        </span>
        <nav className="order-last flex w-full flex-wrap gap-x-5 md:order-none md:gap-x-8 md:w-auto">
          <a href="#codes" className={link}>
            {t.nav.codes}
          </a>
          <a href="#privacy" className={link}>
            {t.nav.privacy}
          </a>
          <a href="#download" className={link}>
            {t.nav.download}
          </a>
          <a
            href={t.otherLanguage.base || "/"}
            hrefLang={t.otherLanguage.lang}
            lang={t.otherLanguage.lang}
            className={link}
          >
            {t.otherLanguage.name}
          </a>
        </nav>
        <a
          href={SOURCE_URL}
          aria-label="GitHub"
          className="flex size-[46px] items-center justify-center rounded-xl hover:bg-white/15"
        >
          <GitHubLogo size={26} />
        </a>
        <a
          href="/app"
          className="inline-flex h-[46px] items-center rounded-xl bg-white px-5 text-base font-semibold text-brand-dark"
        >
          {t.nav.openApp}
        </a>
      </header>
      <div className="flex flex-wrap items-center gap-x-14 gap-y-6">
        <div className="min-w-0 flex-[1_1_440px] pt-10 pb-14">
          <h1 className="font-serif text-[clamp(52px,6.6vw,94px)] leading-[0.98] tracking-[-0.025em] text-balance">
            {t.hero.title}
          </h1>
          <p className="mt-[26px] mb-8 max-w-[480px] text-xl leading-normal">
            {t.hero.text}
          </p>
          <div className="flex flex-wrap gap-3">
            <AndroidButton t={t.android} />
            <MacButton t={t.mac} />
          </div>
        </div>
        <HeroPicture t={t.mock} />
      </div>
    </div>
  );
}

function Steps({ t }: { t: SiteContent["steps"] }) {
  const steps = [
    { title: t.install.title, text: t.install[ANDROID.stage] },
    t.open,
    t.scan,
  ];
  return (
    <section className="gutter py-24">
      <h2 className="display">{t.title}</h2>
      <ol className="mt-11 grid grid-cols-[repeat(auto-fit,minmax(min(280px,100%),1fr))] gap-x-10 gap-y-9">
        {steps.map(({ title, text }) => (
          <li key={title} className="border-t-2 border-[#0b1614] pt-[18px]">
            <h3 className="mb-2 text-[22px] leading-[1.25] font-semibold">
              {title}
            </h3>
            <p className="text-[#52625f]">{text}</p>
          </li>
        ))}
      </ol>
    </section>
  );
}

function Privacy({ t }: { t: SiteContent["privacy"] }) {
  return (
    <section id="privacy" className="gutter bg-[#0b1614] py-24 text-white">
      <h2 className="display max-w-[820px]">{t.title}</h2>
      <div className="mt-[52px] grid grid-cols-[repeat(auto-fit,minmax(min(280px,100%),1fr))] gap-x-12 gap-y-10">
        <Fact icon="lock" title={t.encrypted.title}>
          {t.encrypted.text}
        </Fact>
        <Fact icon="phone" title={t.unlink.title}>
          {t.unlink.text}
        </Fact>
        <Fact icon="globe" title={t.server.title}>
          {t.server.text}
        </Fact>
      </div>
    </section>
  );
}

interface FactProps {
  icon: IconName;
  title: string;
  children: ReactNode;
}

function Fact({ icon, title, children }: FactProps) {
  return (
    <div>
      <Icon name={icon} size={28} className="mb-3.5 text-[#45c9bd]" />
      <h3 className="mb-2 text-xl leading-[1.3] font-semibold">{title}</h3>
      <p className="text-[#a9bab6]">{children}</p>
    </div>
  );
}
