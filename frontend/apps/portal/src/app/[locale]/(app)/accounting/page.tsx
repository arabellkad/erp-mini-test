import { redirect } from "@/i18n/navigation";

export default async function AccountingIndex({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  redirect({ href: "/accounting/journal", locale });
}
