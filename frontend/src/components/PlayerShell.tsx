"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useAuth } from "@/context/AuthContext";

const NAV = [
  { href: "/hub", label: "Hub" },
  { href: "/armory", label: "Armory" },
] as const;

export default function PlayerShell({ children }: Readonly<{ children: React.ReactNode }>) {
  const { user, logout } = useAuth();
  const pathname = usePathname();

  return (
    <div className="min-h-screen">
      <header className="border-b border-rail bg-deck">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-8 gap-y-3 px-6 py-3">
          <span className="font-display text-lg font-bold text-arc">ArenaPulse</span>
          <nav aria-label="Main">
            <ul className="flex gap-6">
              {NAV.map((item) => (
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
            <p className="min-w-0 truncate">
              <span className="sr-only">Signed in as </span>
              <span className="font-semibold">{user?.username}</span>
            </p>
            <button type="button" onClick={logout} className="btn btn-secondary h-10 shrink-0 px-4">
              Sign out
            </button>
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-5xl px-6 py-12">{children}</main>
    </div>
  );
}
