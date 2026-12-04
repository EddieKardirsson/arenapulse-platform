import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "ArenaPulse",
  description: "2D top-down arena survival game with persistent meta-progression.",
};

export default function RootLayout({
                                     children,
                                   }: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="en">
    <body className="min-h-screen bg-zinc-950 text-zinc-100 antialiased">
    {children}
    </body>
    </html>
  );
}