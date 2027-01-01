import { useEffect, useRef, useState } from 'react';
import { HelpCircle, Info } from 'lucide-react';
import { cn } from '../../lib/utils';

type Placement = 'top' | 'bottom' | 'left' | 'right';

export function InfoTip({
  text,
  title,
  variant = 'info',
  placement = 'top',
  className,
}: {
  text: string;
  title?: string;
  variant?: 'info' | 'help';
  placement?: Placement;
  className?: string;
}) {
  const [open, setOpen] = useState(false);
  const wrapperRef = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!open) return;
    const onPointerDown = (e: MouseEvent) => {
      if (wrapperRef.current && !wrapperRef.current.contains(e.target as Node)) {
        setOpen(false);
      }
    };
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setOpen(false);
    };
    document.addEventListener('mousedown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('mousedown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [open]);

  const Icon = variant === 'help' ? HelpCircle : Info;

  const positionClass: Record<Placement, string> = {
    top: 'bottom-full left-1/2 -translate-x-1/2 mb-1.5',
    bottom: 'top-full left-1/2 -translate-x-1/2 mt-1.5',
    left: 'right-full top-1/2 -translate-y-1/2 mr-1.5',
    right: 'left-full top-1/2 -translate-y-1/2 ml-1.5',
  };

  return (
    <span
      ref={wrapperRef}
      className={cn('relative inline-flex items-center shrink-0', className)}
      onMouseEnter={() => setOpen(true)}
      onMouseLeave={() => setOpen(false)}
      onClick={(e) => e.stopPropagation()}
    >
      <button
        type="button"
        onClick={(e) => {
          e.stopPropagation();
          setOpen((prev) => !prev);
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => setOpen(false)}
        aria-label={title ? `${title}: ${text}` : text}
        className="inline-flex items-center justify-center rounded-full text-[#9CA3AF] hover:text-[#374151] dark:text-[#666666] dark:hover:text-[#D4D4D4] transition-colors focus:outline-none focus-visible:ring-1 focus-visible:ring-[#2563EB]"
      >
        <Icon className="h-3.5 w-3.5" strokeWidth={1.6} />
      </button>

      {open && (
        <span
          role="tooltip"
          className={cn(
            'absolute z-50 w-56 max-w-[75vw] rounded-md px-2.5 py-2 text-left font-sans normal-case tracking-normal font-normal leading-snug',
            'border border-[#E5E7EB] dark:border-[#2E2E2E] bg-white dark:bg-[#171717] text-[#374151] dark:text-[#D4D4D4] text-[11.5px]',
            'shadow-sm pointer-events-none',
            positionClass[placement],
          )}
        >
          {title && (
            <span className="block text-[11.5px] font-semibold text-[#111827] dark:text-[#F5F5F5] mb-0.5">
              {title}
            </span>
          )}
          {text}
        </span>
      )}
    </span>
  );
}
