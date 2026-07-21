import type { Metadata } from "next";
import "./globals.css";
import Link from "next/link";
import ChatWidget from "../components/ChatWidget";
export const metadata: Metadata = {
  title: "RIP — Registry Intelligence Platform",
  description: "Next-generation Windows Registry Forensics for DFIR, Malware Analysis, and Incident Response.",
};

const navItems = [
  { href: "/", label: "Dashboard", icon: "📊" },
  { href: "/cases", label: "Cases", icon: "📁" },
  { href: "/explorer", label: "Explorer", icon: "🗂️" },
  { href: "/search", label: "Search", icon: "🔍" },
  { href: "/timeline", label: "Timeline", icon: "⏱️" },
  { href: "/findings", label: "Findings", icon: "🎯" },
];

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" className="dark">
      <body className="bg-[#0a0a0c] text-gray-100 font-sans antialiased">
        <div className="flex h-screen overflow-hidden">
          {/* Sidebar */}
          <aside className="w-[220px] bg-[#111114] border-r border-[#1e1e24] flex flex-col shrink-0">
            <div className="p-5 border-b border-[#1e1e24]">
              <h1 className="text-lg font-bold tracking-tight">
                <span className="text-blue-500">RIP</span>
                <span className="text-gray-400 text-xs ml-2 font-normal">v1.0</span>
              </h1>
              <p className="text-[10px] text-gray-500 mt-0.5 tracking-widest uppercase">Registry Intelligence</p>
            </div>
            <nav className="flex-1 py-3">
              {navItems.map((item) => (
                <Link
                  key={item.href}
                  href={item.href}
                  className="flex items-center gap-3 px-5 py-2.5 text-sm text-gray-400 hover:text-white hover:bg-[#1a1a1f] transition-colors"
                >
                  <span className="text-base">{item.icon}</span>
                  {item.label}
                </Link>
              ))}
            </nav>
            <div className="p-4 border-t border-[#1e1e24]">
              <div className="flex items-center gap-2">
                <div className="w-2 h-2 rounded-full bg-emerald-500 animate-pulse" />
                <span className="text-[11px] text-gray-500">OFFLINE MODE</span>
              </div>
            </div>
          </aside>

          {/* Main content */}
          <main className="flex-1 overflow-y-auto">
            {children}
          </main>
        </div>
        <ChatWidget />
      </body>
    </html>
  );
}
