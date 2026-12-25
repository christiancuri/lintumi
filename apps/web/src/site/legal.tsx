import { Bird } from "../components/bird.tsx";
import type { SiteContent } from "./content/en.ts";
import type { LegalPage } from "./content/legal-en.ts";
import { Footer } from "./parts.tsx";

/** Text with its [label](address) links. */
function Linked({ text }: { text: string }) {
  // Split by two groups: text, label, address, text, label, address, text...
  const parts = text.split(/\[([^\]]+)\]\(([^)]+)\)/);
  return parts.map((part, index) => {
    if (index % 3 === 0) return part;
    if (index % 3 === 2) return null;
    const href = parts[index + 1];
    return (
      <a
        key={index}
        href={href}
        className="font-medium text-brand underline underline-offset-2 [overflow-wrap:anywhere]"
      >
        {part}
      </a>
    );
  });
}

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
            <Linked text={page.note} />
          </p>
          {page.sections.map(({ title, text, steps, points }) => (
            <section key={title} className="mt-10">
              <h2 className="mb-2 text-[22px] font-semibold">{title}</h2>
              {steps && (
                <ol className="mb-3 list-decimal space-y-2 pl-6">
                  {steps.map((step) => (
                    <li key={step}>
                      <Linked text={step} />
                    </li>
                  ))}
                </ol>
              )}
              {text && (
                <p className="text-[#3d4b48]">
                  <Linked text={text} />
                </p>
              )}
              {points && (
                <ul className="mt-2 list-disc space-y-2 pl-5 text-[#3d4b48]">
                  {points.map((point) => (
                    <li key={point}>
                      <Linked text={point} />
                    </li>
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
