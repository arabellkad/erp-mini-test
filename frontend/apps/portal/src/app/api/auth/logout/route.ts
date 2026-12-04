import type { NextRequest } from "next/server";
import { signOut } from "@erp/auth";

export const POST = (request: NextRequest) => signOut(request);
