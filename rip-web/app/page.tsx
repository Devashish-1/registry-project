"use client";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";

export default function DashboardPage() {
  const [cases, setCases] = useState<any[]>([]);
  const [stats, setStats] = useState<any>(null);
  const [activeCase, setActiveCase] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    api.cases.list().then((c) => {
      setCases(c);
      if (c.length > 0) {
        setActiveCase(c[0].Id || c[0].id);
      }
      setLoading(false);
    }).catch(() => setLoading(false));
  }, []);

  useEffect(() => {
    if (activeCase) {
      api.cases.stats(activeCase).then(setStats).catch(() => {});
    }
  }, [activeCase]);

  return (
    <div className="p-8 fade-in">
      <div className="mb-8">
        <h1 className="text-2xl font-bold tracking-tight">Investigation Dashboard</h1>
        <p className="text-gray-500 text-sm mt-1">Registry Intelligence Platform — Forensic Overview</p>
      </div>

      {loading ? (
        <div className="text-gray-500 text-center py-20">Loading cases...</div>
      ) : cases.length === 0 ? (
        <div className="card text-center py-20">
          <p className="text-gray-400 text-lg mb-2">No cases found</p>
          <p className="text-gray-500 text-sm mb-6">Create a new investigation case to get started.</p>
          <a href="/cases" className="btn-primary">Go to Case Manager →</a>
        </div>
      ) : (
        <>
          {/* Active Case Selector */}
          <div className="mb-6 flex items-center gap-3">
            <span className="text-xs text-gray-500 uppercase tracking-wider font-bold">Active Case:</span>
            <select
              value={activeCase || ""}
              onChange={(e) => setActiveCase(e.target.value)}
              className="text-sm"
            >
              {cases.map((c) => (
                <option key={c.Id || c.id} value={c.Id || c.id}>
                  {c.Name || c.name}
                </option>
              ))}
            </select>
          </div>

          {/* Stats Grid */}
          {stats && (
            <div className="grid grid-cols-5 gap-4 mb-8">
              <div className="stat-card">
                <p className="text-[11px] text-gray-500 uppercase font-bold tracking-wider mb-2">Evidence Files</p>
                <p className="text-3xl font-bold text-blue-400">{stats.evidenceCount}</p>
              </div>
              <div className="stat-card">
                <p className="text-[11px] text-gray-500 uppercase font-bold tracking-wider mb-2">Registry Keys</p>
                <p className="text-3xl font-bold text-emerald-400">{stats.keyCount?.toLocaleString()}</p>
              </div>
              <div className="stat-card">
                <p className="text-[11px] text-gray-500 uppercase font-bold tracking-wider mb-2">Timeline Events</p>
                <p className="text-3xl font-bold text-amber-400">{stats.timelineCount}</p>
              </div>
              <div className="stat-card">
                <p className="text-[11px] text-gray-500 uppercase font-bold tracking-wider mb-2">Findings</p>
                <p className="text-3xl font-bold text-red-400">{stats.findingCount}</p>
              </div>
              <div className="stat-card">
                <p className="text-[11px] text-gray-500 uppercase font-bold tracking-wider mb-2">Bookmarks</p>
                <p className="text-3xl font-bold text-purple-400">{stats.bookmarkCount}</p>
              </div>
            </div>
          )}

          {/* Quick Actions */}
          <div className="grid grid-cols-3 gap-4">
            <a href="/explorer" className="card hover:border-blue-500/30 transition-colors group">
              <div className="text-2xl mb-3">🗂️</div>
              <h3 className="font-semibold text-sm group-hover:text-blue-400 transition-colors">Registry Explorer</h3>
              <p className="text-xs text-gray-500 mt-1">Browse hive keys, values, and hex data</p>
            </a>
            <a href="/search" className="card hover:border-blue-500/30 transition-colors group">
              <div className="text-2xl mb-3">🔍</div>
              <h3 className="font-semibold text-sm group-hover:text-blue-400 transition-colors">FTS5 Search Engine</h3>
              <p className="text-xs text-gray-500 mt-1">Full-text search across all registry data</p>
            </a>
            <a href="/timeline" className="card hover:border-blue-500/30 transition-colors group">
              <div className="text-2xl mb-3">⏱️</div>
              <h3 className="font-semibold text-sm group-hover:text-blue-400 transition-colors">Forensic Timeline</h3>
              <p className="text-xs text-gray-500 mt-1">Chronological event reconstruction</p>
            </a>
          </div>
        </>
      )}
    </div>
  );
}
