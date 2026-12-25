import { Icon } from "../components/icon.tsx";
import type { IconName } from "../components/icon.tsx";
import type { SiteContent } from "./content/en.ts";

/** Pictures of the apps, drawn with HTML so that they stay sharp and small. */

const TONES = {
  pink: "bg-[#f6dde8] text-[#83264f]",
  code: "bg-[#ffe3cc] text-[#7a3100]",
  blue: "bg-[#dde6fb] text-[#23438f]",
  olive: "bg-[#e6e9c9] text-[#4c5210]",
  teal: "bg-[#d8eeeb] text-[#0a5450]",
  grey: "bg-[#e2e8e6] text-[#3d4b48]",
};

interface RowProps {
  tone: keyof typeof TONES;
  letters?: string;
  icon?: IconName;
  name: string;
  time: string;
  text: string;
  unread?: number;
}

function Row({ tone, letters, icon, name, time, text, unread }: RowProps) {
  return (
    <div className="flex items-center gap-3.5 py-3 pr-5 pl-4">
      <div
        className={`flex size-12 flex-none items-center justify-center rounded-full text-base font-semibold ${TONES[tone]}`}
      >
        {icon ? <Icon name={icon} size={22} /> : letters}
      </div>
      <div className="min-w-0 flex-1">
        <div className="flex items-baseline gap-2">
          <div
            className={`min-w-0 flex-1 truncate text-base ${unread ? "font-semibold" : "font-medium"}`}
          >
            {name}
          </div>
          <div
            className={`text-[13px] ${unread ? "text-brand" : "text-[#52625f]"}`}
          >
            {time}
          </div>
        </div>
        <div className="flex items-center gap-2">
          <div
            className={`min-w-0 flex-1 truncate text-sm ${unread ? "" : "text-[#52625f]"}`}
          >
            {text}
          </div>
          {unread && (
            <div className="flex h-5 min-w-5 items-center justify-center rounded-full bg-brand text-xs font-semibold text-white">
              {unread}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

function Phone({ t }: { t: SiteContent["mock"] }) {
  const { last } = t;
  return (
    <div className="absolute top-6 left-0 h-[582px] w-[281px] overflow-hidden rounded-t-[34px] bg-[#0b1614] shadow-[0_30px_70px_-24px_rgba(0,24,22,0.8)]">
      <div className="absolute top-2 left-2 h-[574px] w-[265px] overflow-hidden rounded-t-[27px]">
        <div className="relative flex h-[892px] w-[412px] origin-top-left scale-[0.6432] flex-col overflow-hidden bg-[#f5f8f7] pt-10 text-[15px] leading-[1.4] text-[#0b1614]">
          <div className="flex items-center gap-2 pt-1 pr-3 pb-2 pl-5">
            <div className="flex-1 font-serif text-[42px] leading-none tracking-[-0.02em]">
              {t.messages}
            </div>
            <div className="flex size-11 items-center justify-center rounded-full bg-[#d8eeeb] text-brand">
              <Icon name="laptop" size={22} />
            </div>
            <div className="flex size-11 items-center justify-center">
              <Icon name="settings" size={22} />
            </div>
          </div>
          <div className="mx-4 mt-2 flex h-12 flex-none items-center gap-3 rounded-full bg-[#e9f0ee] px-[18px] text-[#52625f]">
            <Icon name="search" />
            <span>{t.search}</span>
          </div>
          <div className="flex gap-1 px-3.5 pt-2 pb-1 text-sm font-medium text-[#52625f]">
            {t.filters.map((name, index) => (
              <div
                key={name}
                className={`flex h-11 items-center rounded-full px-4 whitespace-nowrap ${index === 0 ? "bg-[#0b1614] text-[#f5f8f7]" : ""}`}
              >
                {name}
              </div>
            ))}
          </div>
          <div className="mx-4 mt-1 mb-2 flex flex-none items-center gap-3 rounded-[20px] bg-[#ffebdb] py-3.5 pr-3.5 pl-[18px]">
            <div className="min-w-0 flex-1">
              <div className="text-[13px] text-[#9a3d00]">{t.codeFrom}</div>
              <div className="font-mono text-[28px] leading-[1.25] font-semibold">
                482 913
              </div>
            </div>
            <div className="flex h-12 items-center gap-2 rounded-full bg-code px-5 font-semibold text-on-code">
              <Icon name="copy" size={18} />
              {t.copy}
            </div>
          </div>
          <div>
            <Row
              tone="pink"
              letters="MS"
              name="Marina Sales"
              time="14:32"
              text={last.marina}
              unread={2}
            />
            <Row
              tone="code"
              icon="code"
              name="Banco Aurora"
              time="14:28"
              text={last.bank}
              unread={1}
            />
            <Row
              tone="blue"
              letters="DA"
              name={t.dad}
              time="13:10"
              text={last.dad}
            />
            <Row
              tone="grey"
              icon="code"
              name="Pixwave"
              time="11:46"
              text={last.pixwave}
            />
            <Row
              tone="olive"
              letters="TR"
              name="Tomás Rey"
              time="10:02"
              text={last.tomas}
            />
            <Row
              tone="grey"
              letters="CE"
              name="Correio Express"
              time="09:15"
              text={last.parcel}
            />
            <Row
              tone="grey"
              icon="person"
              name="+55 11 5550-0142"
              time={t.weekday}
              text={last.unknown}
            />
            <Row
              tone="teal"
              letters="CH"
              name="Clínica Horizonte"
              time={t.weekday}
              text={last.clinic}
            />
          </div>
          <div className="absolute right-5 bottom-7 flex h-14 items-center gap-2.5 rounded-[20px] bg-brand pr-6 pl-5 text-base font-semibold text-white shadow-[0_10px_24px_-10px_rgba(4,33,30,0.55)]">
            <Icon name="pencil" />
            {t.newText}
          </div>
        </div>
      </div>
    </div>
  );
}

function Computer({ t }: { t: SiteContent["mock"] }) {
  return (
    <div className="absolute top-14 left-[180px] flex h-[500px] w-[660px] flex-col overflow-hidden rounded-2xl bg-[#f5f8f7] text-[15px] leading-[1.42] text-[#0b1614] shadow-[0_34px_80px_-28px_rgba(0,24,22,0.75)]">
      <div className="flex items-center gap-3 border-b border-[#d9e3e0] bg-white py-3.5 pr-5 pl-[116px]">
        <div
          className={`flex size-10 flex-none items-center justify-center rounded-full text-sm font-semibold ${TONES.pink}`}
        >
          MS
        </div>
        <div>
          <div className="text-base font-semibold">Marina Sales</div>
          <div className="text-[13px] text-[#52625f]">{t.where}</div>
        </div>
      </div>
      <div className="flex flex-1 flex-col justify-end gap-[7px] pt-[18px] pr-[22px] pb-3.5 pl-[116px]">
        {t.chat.map(({ mine, text }) => (
          <div
            key={text}
            className={
              mine
                ? "max-w-[78%] self-end rounded-[20px_20px_6px_20px] bg-brand px-[15px] py-2.5 text-white"
                : "max-w-[78%] self-start rounded-[20px_20px_20px_6px] bg-[#e9f0ee] px-[15px] py-2.5"
            }
          >
            {text}
          </div>
        ))}
      </div>
      <div className="pr-[22px] pb-[22px] pl-[116px]">
        <div className="flex h-[50px] items-center rounded-2xl border border-[#d9e3e0] bg-white px-[18px] text-[#52625f]">
          {t.placeholder}
        </div>
      </div>
    </div>
  );
}

export function HeroPicture({ t }: { t: SiteContent["mock"] }) {
  return (
    <div
      aria-hidden="true"
      className="relative h-[606px] min-w-0 flex-[1_1_520px]"
    >
      <Computer t={t} />
      <Phone t={t} />
    </div>
  );
}

export function CodePicture({ t }: { t: SiteContent["codes"] }) {
  return (
    <div
      aria-hidden="true"
      className="flex min-w-0 flex-[1_1_420px] justify-center"
    >
      <div className="flex w-full max-w-[540px] flex-col items-center rounded-[22px] bg-white px-6 pt-11 pb-[34px] text-[#0b1614]">
        <div className="text-center text-[23px] font-semibold">{t.enter}</div>
        <div className="flex gap-2 pt-[22px] pb-11">
          {[1, 2, 3, 4, 5, 6].map((box) => (
            <span
              key={box}
              className={`h-[58px] w-[clamp(34px,4vw,50px)] rounded-[11px] ${box === 1 ? "border-2 border-[#0b1614]" : "border border-[#b9c6c3]"}`}
            />
          ))}
        </div>
        <div className="flex w-[400px] max-w-full items-center gap-3.5 rounded-[18px] border border-[#263532] bg-[#101a19] p-3.5 text-[#eaf2f0] shadow-[0_18px_44px_-14px_rgba(4,20,18,0.55)]">
          <div className="hidden size-[42px] flex-none items-center justify-center rounded-full border-3 sm:flex border-code text-[#93a5a1]">
            <Icon name="code" size={18} />
          </div>
          <div className="min-w-0 flex-1">
            <div className="truncate text-xs text-[#93a5a1]">{t.from}</div>
            <div className="font-mono text-[22px] leading-[1.3] font-semibold whitespace-nowrap">
              482 913
            </div>
          </div>
          <div className="flex h-9 flex-none items-center gap-[7px] rounded-[10px] bg-[#eaf2f0] px-[13px] text-[13px] font-semibold whitespace-nowrap text-[#08100f]">
            <Icon name="copy" size={15} />
            {t.copy}
          </div>
        </div>
      </div>
    </div>
  );
}
