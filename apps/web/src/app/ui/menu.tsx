import { Menu as BaseMenu } from "@base-ui/react/menu";
import type { ReactElement, ReactNode } from "react";

import { Icon } from "../../components/icon.tsx";
import type { IconName } from "../../components/icon.tsx";
import { cn } from "../lib/cn.ts";

interface MenuProps {
  /** The button that opens it. */
  trigger: ReactElement;
  children: ReactNode;
}

export function Menu({ trigger, children }: MenuProps) {
  return (
    <BaseMenu.Root modal={false}>
      <BaseMenu.Trigger render={trigger} />
      <BaseMenu.Portal>
        <BaseMenu.Positioner align="end" sideOffset={4} className="z-10">
          <BaseMenu.Popup className="min-w-48 rounded-2xl border bg-card p-1.5 shadow-lg outline-none">
            {children}
          </BaseMenu.Popup>
        </BaseMenu.Positioner>
      </BaseMenu.Portal>
    </BaseMenu.Root>
  );
}

interface MenuChoicesProps {
  label: string;
  value: string;
  onChange: (value: string) => void;
  children: ReactNode;
}

/** One of these is chosen: `MenuChoice` for each. */
export function MenuChoices({
  label,
  value,
  onChange,
  children,
}: MenuChoicesProps) {
  return (
    <BaseMenu.RadioGroup
      aria-label={label}
      value={value}
      onValueChange={onChange}
    >
      {children}
    </BaseMenu.RadioGroup>
  );
}

export function MenuChoice({
  value,
  children,
}: {
  value: string;
  children: ReactNode;
}) {
  return (
    <BaseMenu.RadioItem
      value={value}
      closeOnClick
      className="flex min-h-11 cursor-pointer items-center gap-4 rounded-[10px] px-3 py-1.5 outline-none data-highlighted:bg-secondary"
    >
      <span className="min-w-0 flex-1">{children}</span>
      <BaseMenu.RadioItemIndicator
        keepMounted
        className="data-unchecked:invisible"
      >
        <Icon name="check" size={18} />
      </BaseMenu.RadioItemIndicator>
    </BaseMenu.RadioItem>
  );
}

interface MenuItemProps {
  icon: IconName;
  destructive?: boolean;
  onClick: () => void;
  children: ReactNode;
}

export function MenuItem({
  icon,
  destructive = false,
  onClick,
  children,
}: MenuItemProps) {
  return (
    <BaseMenu.Item
      onClick={onClick}
      className={cn(
        "flex h-10 cursor-pointer items-center gap-3 rounded-[10px] px-3 font-medium outline-none data-highlighted:bg-secondary",
        destructive && "text-destructive",
      )}
    >
      <Icon name={icon} size={18} />
      {children}
    </BaseMenu.Item>
  );
}
