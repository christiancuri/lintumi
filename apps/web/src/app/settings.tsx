import { useState } from "react";
import type { ReactNode } from "react";
import { createMutation, createQuery } from "react-query-kit";

import { meResponseSchema } from "@lintumi/common";
import type { MeResponse } from "@lintumi/common";

import { Icon } from "../components/icon.tsx";
import { SOURCE_URL } from "../config.ts";
import { chooseLanguage, useLanguage } from "./i18n/language.ts";
import type { LanguageChoice } from "./i18n/language.ts";
import { unlinkThisBrowser } from "./lib/client.ts";
import { cn } from "./lib/cn.ts";
import { authorized } from "./lib/session.ts";
import { chooseTheme, useTheme } from "./lib/theme.ts";
import type { ThemeChoice } from "./lib/theme.ts";
import { Button } from "./ui/button.tsx";
import { Confirm } from "./ui/confirm.tsx";
import { toast } from "./ui/toast.tsx";

const useMe = createQuery<MeResponse>({
  queryKey: ["me"],
  fetcher: async (_variables, { signal }) =>
    meResponseSchema.parse(await (await authorized("/me", { signal })).json()),
});

const useUnlink = createMutation({ mutationFn: unlinkThisBrowser });

export function Settings() {
  const { t, times, choice, language } = useLanguage();
  const theme = useTheme((state) => state.choice);
  const me = useMe();
  const [asking, setAsking] = useState(false);
  const unlink = useUnlink({
    onError: () => toast(t.settings.unlinkFailed),
    onSettled: () => setAsking(false),
  });
  const site = language === "pt" ? "/pt-br" : "";

  return (
    <div className="h-full overflow-y-auto">
      <div className="mx-auto flex max-w-[640px] flex-col gap-8 px-5 pt-[22px] pb-10 wide:px-8">
        <h1 className="font-serif text-4xl leading-none tracking-[-0.02em]">
          {t.settings.title}
        </h1>
        <Group title={t.settings.language}>
          <Choices<LanguageChoice>
            label={t.settings.language}
            value={choice}
            onChange={chooseLanguage}
            options={[
              ["system", t.settings.system],
              ["en", "English"],
              ["pt", "Português"],
            ]}
          />
        </Group>
        <Group title={t.settings.theme}>
          <Choices<ThemeChoice>
            label={t.settings.theme}
            value={theme}
            onChange={chooseTheme}
            options={[
              ["system", t.settings.system],
              ["light", t.settings.light],
              ["dark", t.settings.dark],
            ]}
          />
        </Group>
        <Group title={t.settings.browser}>
          {me.data && (
            <div className="flex items-center gap-3.5 rounded-2xl bg-secondary p-4">
              <Icon name="laptop" size={22} className="text-primary" />
              <div className="min-w-0">
                <div className="font-semibold">{me.data.device.name}</div>
                <div className="text-[13px] text-muted-foreground">
                  {t.settings.linkedSince(times.date(me.data.device.createdAt))}
                </div>
                <div className="truncate text-[13px] text-muted-foreground">
                  {t.settings.account}: {me.data.user.email}
                </div>
              </div>
            </div>
          )}
          <p className="text-muted-foreground">{t.settings.others}</p>
          <Button
            variant="secondary"
            className="self-start text-destructive"
            onClick={() => setAsking(true)}
          >
            {t.settings.unlink}
          </Button>
          <Confirm
            open={asking}
            onOpenChange={setAsking}
            title={t.settings.unlinkTitle}
            action={t.settings.unlinkConfirm}
            busy={unlink.isPending}
            onConfirm={() => unlink.mutate()}
          >
            {t.settings.unlinkBody}
          </Confirm>
        </Group>
        <Group title={t.settings.about}>
          <p className="flex gap-3 text-muted-foreground">
            <Icon name="lock" />
            <span>{t.settings.encryption}</span>
          </p>
          <p className="flex flex-wrap gap-x-5 gap-y-2 text-primary [&_a]:underline-offset-2 [&_a:hover]:underline">
            <a href={`${site}/privacy`}>{t.settings.privacy}</a>
            <a href={`${site}/terms`}>{t.settings.terms}</a>
            <a href={SOURCE_URL}>{t.settings.source}</a>
            <a href="/licenses.txt">{t.settings.licenses}</a>
          </p>
          <p className="text-[13px] text-muted-foreground">
            {t.settings.version(__APP_VERSION__)}
          </p>
        </Group>
      </div>
    </div>
  );
}

function Group({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-[15px] font-semibold">{title}</h2>
      {children}
    </section>
  );
}

interface ChoicesProps<T extends string> {
  label: string;
  value: T;
  options: [value: T, name: string][];
  onChange: (value: T) => void;
}

function Choices<T extends string>({
  label,
  value,
  options,
  onChange,
}: ChoicesProps<T>) {
  return (
    <fieldset className="flex gap-1 self-start rounded-[14px] bg-secondary p-1">
      <legend className="sr-only">{label}</legend>
      {options.map(([option, name]) => (
        <label
          key={option}
          className={cn(
            "flex h-9 cursor-pointer items-center rounded-[10px] px-4 font-medium has-focus-visible:outline-2 has-focus-visible:outline-code",
            option === value
              ? "bg-card text-foreground shadow-xs"
              : "text-muted-foreground",
          )}
        >
          <input
            type="radio"
            name={label}
            checked={option === value}
            onChange={() => onChange(option)}
            className="sr-only"
          />
          {name}
        </label>
      ))}
    </fieldset>
  );
}
