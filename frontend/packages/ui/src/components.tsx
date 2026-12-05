import * as React from "react";
import { cn } from "./cn";

type ButtonVariant = "primary" | "secondary" | "ghost" | "danger";

const buttonVariants: Record<ButtonVariant, string> = {
  primary: "bg-accent text-accent-fg hover:bg-accent/90",
  secondary: "border border-line bg-surface text-fg hover:bg-muted",
  ghost: "text-fg hover:bg-muted",
  danger: "bg-danger text-white hover:bg-danger/90",
};

export function Button({
  variant = "primary",
  size = "md",
  className,
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement> & { variant?: ButtonVariant; size?: "sm" | "md" }) {
  return (
    <button
      className={cn(
        "inline-flex items-center justify-center gap-2 rounded-md font-medium transition-colors",
        "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent",
        "disabled:pointer-events-none disabled:opacity-50",
        size === "sm" ? "h-8 px-3 text-sm" : "h-10 px-4 text-sm",
        buttonVariants[variant],
        className,
      )}
      {...props}
    />
  );
}

const fieldClass =
  "h-10 w-full rounded-md border border-line bg-surface px-3 text-sm text-fg placeholder:text-fg-muted " +
  "focus:outline-2 focus:outline-offset-0 focus:outline-accent disabled:opacity-60 aria-invalid:border-danger";

export const Input = React.forwardRef<HTMLInputElement, React.InputHTMLAttributes<HTMLInputElement>>(
  function Input({ className, ...props }, ref) {
    return <input ref={ref} className={cn(fieldClass, className)} {...props} />;
  },
);

export function Select({ className, ...props }: React.SelectHTMLAttributes<HTMLSelectElement>) {
  return <select className={cn(fieldClass, "pr-8", className)} {...props} />;
}

export function Label({ className, ...props }: React.LabelHTMLAttributes<HTMLLabelElement>) {
  return <label className={cn("text-sm font-medium text-fg", className)} {...props} />;
}

export function Field({ label, htmlFor, hint, error, children }: {
  label: string;
  htmlFor: string;
  hint?: string;
  /** A problem with the value, shown instead of the hint. */
  error?: string;
  children: React.ReactNode;
}) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={htmlFor}>{label}</Label>
      {children}
      {error ? <p className="text-xs text-danger" role="alert">{error}</p> : hint ? <p className="text-xs text-fg-muted">{hint}</p> : null}
    </div>
  );
}

export function Card({ className, ...props }: React.HTMLAttributes<HTMLDivElement>) {
  return <div className={cn("rounded-lg border border-line bg-surface shadow-sm", className)} {...props} />;
}

export function CardBody({ className, ...props }: React.HTMLAttributes<HTMLDivElement>) {
  return <div className={cn("p-4 sm:p-6", className)} {...props} />;
}

export function PageHeader({ title, description, actions }: {
  title: string;
  description?: string;
  actions?: React.ReactNode;
}) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight text-fg">{title}</h1>
        {description ? <p className="mt-1 text-sm text-fg-muted">{description}</p> : null}
      </div>
      {actions ? <div className="flex flex-wrap gap-2">{actions}</div> : null}
    </div>
  );
}

type BadgeTone = "neutral" | "success" | "warning" | "danger" | "info";
const badgeTones: Record<BadgeTone, string> = {
  neutral: "bg-muted text-fg-muted",
  success: "bg-success/15 text-success",
  warning: "bg-warning/15 text-warning",
  danger: "bg-danger/15 text-danger",
  info: "bg-accent/15 text-accent",
};

export function Badge({ tone = "neutral", className, ...props }: React.HTMLAttributes<HTMLSpanElement> & { tone?: BadgeTone }) {
  return (
    <span
      className={cn("inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium", badgeTones[tone], className)}
      {...props}
    />
  );
}

export function Alert({ tone = "danger", className, ...props }: React.HTMLAttributes<HTMLDivElement> & { tone?: "danger" | "info" | "success" }) {
  const tones = {
    danger: "border-danger/40 bg-danger/10 text-danger",
    info: "border-accent/40 bg-accent/10 text-fg",
    success: "border-success/40 bg-success/10 text-success",
  };
  return <div role="alert" className={cn("rounded-md border px-4 py-3 text-sm", tones[tone], className)} {...props} />;
}

/** Horizontally scrollable table wrapper; tables are the only thing allowed to be wider than the screen. */
export function DataTable({ className, children }: { className?: string; children: React.ReactNode }) {
  return (
    <div className={cn("overflow-x-auto rounded-lg border border-line bg-surface", className)}>
      <table className="w-full border-collapse text-sm">{children}</table>
    </div>
  );
}

export function Th({ className, numeric, ...props }: React.ThHTMLAttributes<HTMLTableCellElement> & { numeric?: boolean }) {
  return (
    <th
      className={cn(
        "border-b border-line bg-muted px-3 py-2 text-left text-xs font-semibold uppercase tracking-wide text-fg-muted whitespace-nowrap",
        numeric && "text-right",
        className,
      )}
      {...props}
    />
  );
}

export function Td({ className, numeric, ...props }: React.TdHTMLAttributes<HTMLTableCellElement> & { numeric?: boolean }) {
  return (
    <td
      className={cn("border-b border-line px-3 py-2 align-top text-fg", numeric && "text-right tabular-nums whitespace-nowrap", className)}
      {...props}
    />
  );
}

export function Spinner({ label }: { label: string }) {
  return (
    <div className="flex items-center gap-2 py-6 text-sm text-fg-muted" role="status">
      <span className="size-4 animate-spin rounded-full border-2 border-line border-t-accent" />
      {label}
    </div>
  );
}

export function EmptyState({ title, description, action }: { title: string; description?: string; action?: React.ReactNode }) {
  return (
    <div className="rounded-lg border border-dashed border-line px-6 py-12 text-center">
      <p className="font-medium text-fg">{title}</p>
      {description ? <p className="mt-1 text-sm text-fg-muted">{description}</p> : null}
      {action ? <div className="mt-4 flex justify-center">{action}</div> : null}
    </div>
  );
}

/** Inline confirmation (the artifact/iframe-safe alternative to window.confirm). */
export function ConfirmButton({ label, confirmLabel, cancelLabel, onConfirm, variant = "danger", disabled }: {
  label: string;
  confirmLabel: string;
  cancelLabel: string;
  onConfirm: () => void;
  variant?: ButtonVariant;
  disabled?: boolean;
}) {
  const [asking, setAsking] = React.useState(false);
  if (!asking) {
    return <Button variant={variant === "danger" ? "secondary" : variant} size="sm" disabled={disabled} onClick={() => setAsking(true)}>{label}</Button>;
  }
  return (
    <span className="inline-flex gap-2">
      <Button variant={variant} size="sm" onClick={() => { setAsking(false); onConfirm(); }}>{confirmLabel}</Button>
      <Button variant="ghost" size="sm" onClick={() => setAsking(false)}>{cancelLabel}</Button>
    </span>
  );
}

export interface DateInputProps
  extends Omit<React.InputHTMLAttributes<HTMLInputElement>, "value" | "onChange" | "type" | "min" | "max"> {
  /** ISO date (yyyy-mm-dd), or "" when empty. */
  value: string;
  onChange: (isoDate: string) => void;
  min?: string;
  max?: string;
  /** Shows an ISO date in the user's language. */
  format: (isoDate: string) => string;
  /** Parses typed text to an ISO date; "" for empty, null if invalid. */
  parse: (text: string) => string | null;
  pickLabel: string;
  invalidMessage: string;
  outOfRangeMessage?: string;
}

/**
 * Date field that shows and accepts dates in the user's language (dd.mm.rrrr in Slovak).
 * A native `<input type="date">` would use the browser's or OS's format instead, so it is kept
 * hidden and only used for its calendar popup.
 */
export function DateInput({
  value, onChange, min, max, format, parse, pickLabel, invalidMessage, outOfRangeMessage,
  className, onBlur, disabled, ...rest
}: DateInputProps) {
  const [draft, setDraft] = React.useState<string | null>(null);
  const textRef = React.useRef<HTMLInputElement>(null);
  const pickerRef = React.useRef<HTMLInputElement>(null);

  const check = (text: string): { iso: string | null; error: string } => {
    const iso = parse(text);
    if (iso === null) return { iso: null, error: invalidMessage };
    if (iso && ((min && iso < min) || (max && iso > max))) return { iso: null, error: outOfRangeMessage ?? invalidMessage };
    return { iso, error: "" };
  };

  const type = (text: string) => {
    setDraft(text);
    const { iso, error } = check(text);
    textRef.current?.setCustomValidity(error);
    if (iso !== null && iso !== value) onChange(iso);
  };

  const pick = (iso: string) => {
    setDraft(null);
    textRef.current?.setCustomValidity("");
    onChange(iso);
  };

  const openPicker = () => {
    const picker = pickerRef.current;
    if (!picker) return;
    try {
      picker.showPicker();
    } catch {
      picker.focus();
      picker.click();
    }
  };

  const invalid = draft !== null && check(draft).iso === null;

  return (
    <div className={cn("relative w-full", className)}>
      <input
        ref={textRef}
        type="text"
        inputMode="numeric"
        autoComplete="off"
        disabled={disabled}
        className={cn(fieldClass, "pr-10")}
        value={draft ?? (value ? format(value) : "")}
        aria-invalid={invalid || undefined}
        onChange={(e) => type(e.target.value)}
        onBlur={(e) => {
          // Show the typed date in the canonical form (4.12.26 → 04.12.2026).
          if (draft !== null && check(draft).iso !== null) setDraft(null);
          onBlur?.(e);
        }}
        {...rest}
      />
      <button
        type="button"
        tabIndex={-1}
        disabled={disabled}
        title={pickLabel}
        aria-label={pickLabel}
        onClick={openPicker}
        className="absolute inset-y-0 right-0 flex w-10 items-center justify-center rounded-r-md text-fg-muted hover:text-fg disabled:opacity-50"
      >
        <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <rect x="3" y="5" width="18" height="16" rx="2" />
          <path d="M3 10h18M8 3v4M16 3v4" />
        </svg>
      </button>
      <input
        ref={pickerRef}
        type="date"
        tabIndex={-1}
        aria-hidden="true"
        className="pointer-events-none absolute bottom-0 left-0 h-px w-px opacity-0"
        value={value}
        min={min}
        max={max}
        onChange={(e) => pick(e.target.value)}
      />
    </div>
  );
}
