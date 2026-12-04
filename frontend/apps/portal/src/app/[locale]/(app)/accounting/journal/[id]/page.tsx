"use client";

import { use } from "react";
import { JournalEntryPage } from "@erp/module-accounting";

export default function Page({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  return <JournalEntryPage entryId={id} />;
}
