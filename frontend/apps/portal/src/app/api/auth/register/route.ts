import type { NextRequest } from "next/server";
import { signIn } from "@erp/auth";

export const POST = (request: NextRequest) => signIn(request, "register");
