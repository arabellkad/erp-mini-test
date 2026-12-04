import type { NextRequest } from "next/server";
import { selectCompany } from "@erp/auth";

export const POST = (request: NextRequest) => selectCompany(request);
