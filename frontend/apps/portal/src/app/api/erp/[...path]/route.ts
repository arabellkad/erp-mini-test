import type { NextRequest } from "next/server";
import { proxy } from "@erp/auth";

export const dynamic = "force-dynamic";

type Context = { params: Promise<{ path: string[] }> };

const handler = async (request: NextRequest, { params }: Context) => proxy(request, (await params).path);

export { handler as GET, handler as POST, handler as PUT, handler as PATCH, handler as DELETE };
