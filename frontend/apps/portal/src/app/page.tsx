import { redirect } from "next/navigation";
import { defaultLocale } from "@erp/i18n";

export default function RootPage() {
  redirect(`/${defaultLocale}`);
}
