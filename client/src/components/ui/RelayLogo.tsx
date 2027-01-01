import { cn } from '../../lib/utils';

export function RelayLogo({ className }: { className?: string }) {
  return (
    <svg
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 64 64"
      fill="none"
      aria-label="Relay logo"
      className={cn('shrink-0', className)}
    >
      <rect
        x="1"
        y="1"
        width="62"
        height="62"
        rx="15"
        fill="#0A0A0A"
        stroke="#2A2A2A"
        strokeWidth="2"
      />
      <path
        d="M13 19.5C13 18.12 14.12 17 15.5 17H21.2C22.02 17 22.79 17.4 23.26 18.08L31.4 29.95C32.2 31.12 32.2 32.68 31.4 33.85L23.26 45.72C22.79 46.4 22.02 46.8 21.2 46.8H15.5C14.12 46.8 13 45.68 13 44.3C13 43.77 13.17 43.25 13.48 42.82L21.35 31.9L13.48 20.98C13.17 20.55 13 20.03 13 19.5Z"
        fill="#F5F5F5"
      />
      <path
        d="M27 19.5C27 18.12 28.12 17 29.5 17H35.2C36.02 17 36.79 17.4 37.26 18.08L45.4 29.95C46.2 31.12 46.2 32.68 45.4 33.85L37.26 45.72C36.79 46.4 36.02 46.8 35.2 46.8H29.5C28.12 46.8 27 45.68 27 44.3C27 43.77 27.17 43.25 27.48 42.82L35.35 31.9L27.48 20.98C27.17 20.55 27 20.03 27 19.5Z"
        fill="#F5F5F5"
      />
      <circle cx="51" cy="31.9" r="4.2" fill="#2563EB" />
    </svg>
  );
}
