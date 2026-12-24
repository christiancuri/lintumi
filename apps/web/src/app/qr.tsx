import { useMemo } from "react";
import { encode } from "uqr";

interface QrProps {
  text: string;
  label: string;
}

/** Black squares only: the mark in the middle hides less than it can miss. */
export function Qr({ text, label }: QrProps) {
  const { size, path } = useMemo(() => {
    const code = encode(text, { ecc: "Q", border: 0 });
    let squares = "";
    code.data.forEach((row, y) => {
      row.forEach((dark, x) => {
        if (dark) squares += `M${x} ${y}h1v1h-1z`;
      });
    });
    return { size: code.size, path: squares };
  }, [text]);
  return (
    <svg
      role="img"
      aria-label={label}
      viewBox={`0 0 ${size} ${size}`}
      shapeRendering="crispEdges"
      className="block w-full fill-[#0b1614]"
    >
      <path d={path} />
    </svg>
  );
}
