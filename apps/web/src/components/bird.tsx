interface BirdProps {
  size: number;
  className?: string;
}

/** The mark: a bird whose body is a speech bubble. For teal backgrounds. */
export function Bird({ size, className }: BirdProps) {
  return (
    <svg
      aria-hidden="true"
      width={size}
      height={size}
      viewBox="0 0 52 48"
      className={className}
    >
      <path
        d="M5 41C11 39 13 35 12.500 29C10 17 18 8 28 8.500C36.500 9 41 15.500 41 23C41 33 32.500 39 22 38.500C16 38.200 11 41 5 41Z"
        fill="#fff"
      />
      <path d="M40 16.500L49 21.500L40.800 26Z" fill="#ff8a3d" />
      <circle cx="32" cy="18" r="2.300" fill="#0b7a75" />
      <path
        d="M12.600 24C17.500 21.200 24 21.800 28.500 26.200C25.500 32.600 15.500 33 12.600 24Z"
        fill="#8ccbc5"
      />
    </svg>
  );
}
