import { Button as BaseButton } from "@base-ui/react/button";
import { cva } from "class-variance-authority";
import type { VariantProps } from "class-variance-authority";

import { cn } from "../lib/cn.ts";

/** For links that look like a button. */
export const buttonVariants = cva(
  "inline-flex flex-none items-center justify-center gap-2 whitespace-nowrap font-semibold transition-colors disabled:cursor-default disabled:opacity-50",
  {
    variants: {
      variant: {
        default: "bg-primary text-primary-foreground hover:bg-primary/90",
        secondary: "bg-secondary text-foreground hover:bg-accent",
        ghost: "bg-transparent text-foreground hover:bg-secondary",
        code: "bg-code text-on-code hover:bg-code/90",
        destructive:
          "bg-destructive text-card hover:bg-destructive/90 dark:text-background",
        link: "bg-transparent text-primary underline-offset-2 hover:underline",
      },
      size: {
        default: "h-11 rounded-[14px] px-4",
        small: "h-[38px] rounded-xl px-3.5 text-[13px]",
        icon: "size-11 rounded-full",
        send: "size-[52px] rounded-[18px]",
        inline: "h-6 rounded-md px-1 text-xs",
      },
    },
    defaultVariants: { variant: "default", size: "default" },
  },
);

type ButtonProps = Omit<BaseButton.Props, "className"> &
  VariantProps<typeof buttonVariants> & { className?: string };

export function Button({ className, variant, size, ...props }: ButtonProps) {
  return (
    <BaseButton
      className={cn(buttonVariants({ variant, size }), className)}
      {...props}
    />
  );
}
