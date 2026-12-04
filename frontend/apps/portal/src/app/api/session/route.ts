import type { NextRequest } from "next/server";
import { session } from "@erp/auth";

export const dynamic = "force-dynamic";
export const GET = (request: NextRequest) => session(request);
