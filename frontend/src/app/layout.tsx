import type { Metadata } from "next";
import { Barlow, Chakra_Petch } from "next/font/google";
import SkipLink from "@/components/SkipLink";
import { AuthProvider } from "@/context/AuthContext";
import "./globals.css";

const barlow = Barlow({ subsets: ["latin"], weight: ["400", "500", "600"], variable: "--font-barlow" });
const chakra = Chakra_Petch({ subsets: ["latin"], weight: ["600", "700"], variable: "--font-chakra" });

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
    <html lang="en" className={`${barlow.variable} ${chakra.variable}`}>
    <body className="min-h-screen bg-void font-sans text-frost antialiased">
    <SkipLink />
    <AuthProvider>{children}</AuthProvider>
    </body>
    </html>
  );
}