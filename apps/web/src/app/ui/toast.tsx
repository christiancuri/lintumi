import { useEffect } from "react";
import { create } from "zustand";

const SHOW_MS = 6000;

const useToast = create<{ text: string | null }>(() => ({ text: null }));

/** Says something once, over whatever is on the screen. */
export function toast(text: string): void {
  useToast.setState({ text });
}

export function Toaster() {
  const text = useToast((state) => state.text);
  useEffect(() => {
    if (!text) return;
    const timer = setTimeout(() => useToast.setState({ text: null }), SHOW_MS);
    return () => clearTimeout(timer);
  }, [text]);
  return (
    <div
      role="status"
      className="pointer-events-none fixed inset-x-4 bottom-24 z-20 flex justify-center"
    >
      {text && (
        <p className="max-w-md rounded-2xl bg-foreground px-4 py-3 font-medium text-background shadow-lg">
          {text}
        </p>
      )}
    </div>
  );
}
