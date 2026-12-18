import { NextResponse, type NextRequest } from "next/server";
import { AUTH_COOKIE } from "@/lib/auth";

// Optimistic redirect so signed-out visitors never receive a protected page. Not a security boundary.
// Exactly one `mode`, matching how the page reads it.
function isGuestPlay({ pathname, searchParams }: NextRequest["nextUrl"]) {
  const modes = searchParams.getAll("mode");
  return pathname === "/play" && modes.length === 1 && modes[0].toLowerCase() === "guest";
}

export function proxy(request: NextRequest) {
  if (isGuestPlay(request.nextUrl)) return NextResponse.next();
  if (request.cookies.get(AUTH_COOKIE)?.value === "1") return NextResponse.next();
  return NextResponse.redirect(new URL("/login", request.url));
}

export const config = {
  matcher: ["/hub/:path*", "/armory/:path*", "/play/:path*"],
};
