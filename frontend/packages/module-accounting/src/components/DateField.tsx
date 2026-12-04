"use client";

import { useLocale, useTranslations } from "next-intl";
import { datePlaceholder, formatDate, parseDate } from "@erp/i18n";
import { DateInput, type DateInputProps } from "@erp/ui";

type DateFieldProps = Omit<DateInputProps, "format" | "parse" | "pickLabel" | "invalidMessage" | "outOfRangeMessage">;

/** DateInput wired to the current language's date pattern and messages. */
export function DateField(props: DateFieldProps) {
  const locale = useLocale();
  const tc = useTranslations("common");
  const format = (iso: string) => formatDate(iso, locale);
  const placeholder = datePlaceholder(locale);
  return (
    <DateInput
      placeholder={placeholder}
      {...props}
      format={format}
      parse={(text) => parseDate(text, locale)}
      pickLabel={tc("pickDate")}
      invalidMessage={tc("invalidDate", { format: placeholder })}
      outOfRangeMessage={props.min && props.max
        ? tc("dateOutOfRange", { from: format(props.min), to: format(props.max) })
        : undefined}
    />
  );
}
