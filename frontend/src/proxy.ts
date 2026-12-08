import { NextResponse, type NextRequest } from "next/server";
import { AUTH_COOKIE } from "@/lib/auth";

// Optimistic redirect so signed-out visitors never receive a protected page. Not a security boundary.
export function proxy(request: NextRequest) {
  if (request.cookies.get(AUTH_COOKIE)?.value === "1") return NextResponse.next();
  return NextResponse.redirect(new URL("/login", request.url));
}

export const config = {
  matcher: ["/hub/:path*", "/armory/:path*", "/play/:path*"],
};
