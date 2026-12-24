import { Bird } from "../components/bird.tsx";
import type { SiteContent } from "./content/en.ts";
import type { LegalPage } from "./content/legal-en.ts";
import { Footer } from "./parts.tsx";

interface LegalProps {
  t: SiteContent;
  page: LegalPage;
  otherPath: string;
}

export function Legal({ t, page, otherPath }: LegalProps) {
  return (
    <>
      <header className="gutter bg-brand py-[22px] text-white">
        <a
          href={t.base || "/"}
          aria-label={t.legal.home}
          className="inline-flex items-center gap-3"
        >
          <Bird size={40} />
          <span className="text-[23px] font-semibold">lintumi</span>
        </a>
      </header>
      <main className="gutter py-16">
        <div className="max-w-[720px]">
          <h1 className="display">{page.title}</h1>
          <p className="mt-8 rounded-2xl border-2 border-[#0b1614] p-5">
            <strong className="font-semibold">{t.legal.draft}.</strong>{" "}
            {page.draftNote}
          </p>
          {page.sections.map(({ title, text, points }) => (
            <section key={title} className="mt-10">
              <h2 className="mb-2 text-[22px] font-semibold">{title}</h2>
              {text && <p className="text-[#3d4b48]">{text}</p>}
              {points && (
                <ul className="list-disc space-y-2 pl-5 text-[#3d4b48]">
                  {points.map((point) => (
                    <li key={point}>{point}</li>
                  ))}
                </ul>
              )}
            </section>
          ))}
        </div>
      </main>
      <Footer t={t} otherPath={otherPath} />
    </>
  );
}
