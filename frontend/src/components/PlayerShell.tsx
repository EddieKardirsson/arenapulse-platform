"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useAuth } from "@/context/AuthContext";

const NAV = [
  { href: "/hub", label: "Hub" },
  { href: "/armory", label: "Armory" },
  { href: "/leaderboard", label: "Leaderboard", isPublic: true },
] as const;

export default function PlayerShell({ children, wide = false }: Readonly<{ children: React.ReactNode; wide?: boolean }>) {
  const { user, isLoading, logout } = useAuth();
  const pathname = usePathname();
  // 1328px leaves room for the 1280px arena plus the page padding.
  const width = wide ? "max-w-[1328px]" : "max-w-5xl";
  // Signed-out visitors only get the public pages, so the guarded links are left out.
  const links = NAV.filter((item) => user || "isPublic" in item);

  return (
    <div className="min-h-screen">
      <header className="border-b border-rail bg-deck">
        <div className={`mx-auto flex ${width} flex-wrap items-center gap-x-8 gap-y-3 px-6 py-3`}>
          <span className="font-display text-lg font-bold text-arc">ArenaPulse</span>
          <nav aria-label="Main">
            <ul className="flex gap-6">
              {links.map((item) => (
                <li key={item.href}>
                  <Link
                    href={item.href}
                    aria-current={pathname === item.href ? "page" : undefined}
                    className="block border-b-2 border-transparent py-2 font-display font-semibold text-haze hover:text-frost aria-[current=page]:border-pulse aria-[current=page]:text-frost"
                  >
                    {item.label}
                  </Link>
                </li>
              ))}
            </ul>
          </nav>
          <div className="ml-auto flex min-w-0 items-center gap-4">
            {user && (
              <>
                <p className="min-w-0 truncate">
                  <span className="sr-only">Signed in as </span>
                  <span className="font-semibold">{user.username}</span>
                </p>
                <button type="button" onClick={logout} className="btn btn-secondary h-10 shrink-0 px-4">
                  Sign out
                </button>
              </>
            )}
            {!user && !isLoading && (
              <>
                <Link href="/login" className="btn btn-secondary h-10 shrink-0 px-4">
                  Sign in
                </Link>
                <Link href="/register" className="btn btn-primary h-10 shrink-0 px-4">
                  Create account
                </Link>
              </>
            )}
          </div>
        </div>
      </header>
      <main id="main-content" tabIndex={-1} className={`mx-auto ${width} px-6 py-12 outline-none`}>{children}</main>
    </div>
  );
}
