"use client";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";

export default function TimelinePage() {
  const [cases, setCases] = useState<any[]>([]);
  const [selectedCaseId, setSelectedCaseId] = useState("");
  const [events, setEvents] = useState<any[]>([]);
  const [filterType, setFilterType] = useState("All");

  useEffect(() => {
    api.cases.list().then((c) => {
      setCases(c);
      if (c.length > 0) setSelectedCaseId(c[0].Id || c[0].id);
    }).catch(() => {});
  }, []);

  useEffect(() => {
    if (selectedCaseId) {
      api.timeline.get(selectedCaseId).then(setEvents).catch(() => setEvents([]));
    }
  }, [selectedCaseId]);

  const types = ["All", ...new Set(events.map((e) => e.Type || e.type))];
  const filtered = filterType === "All" ? events : events.filter((e) => (e.Type || e.type) === filterType);

  const getTypeBadge = (type: string) => {
    switch (type) {
      case "Registry": return "badge-blue";
      case "USB": return "badge-amber";
      case "Service": return "badge-green";
      case "Program": return "badge-red";
      default: return "badge-gray";
    }
  };

  return (
    <div className="p-8 fade-in">
      <h1 className="text-2xl font-bold mb-2">Forensic Timeline</h1>
      <p className="text-gray-500 text-sm mb-6">Chronological reconstruction of registry events</p>

      <div className="flex gap-3 mb-6 items-center">
        <select value={selectedCaseId} onChange={(e) => setSelectedCaseId(e.target.value)} className="text-xs w-64">
          {cases.map((c) => <option key={c.Id || c.id} value={c.Id || c.id}>{c.Name || c.name}</option>)}
        </select>

        <div className="flex gap-1 ml-4">
          {types.map((t) => (
            <button
              key={t}
              onClick={() => setFilterType(t)}
              className={`text-xs px-3 py-1.5 rounded ${filterType === t ? "bg-blue-600 text-white" : "bg-[#1a1a1f] text-gray-400 hover:text-white border border-[#2a2a32]"}`}
            >
              {t}
            </button>
          ))}
        </div>

        <span className="ml-auto text-xs text-gray-500">{filtered.length} events</span>
      </div>

      <div className="card">
        {filtered.length > 0 ? (
          <div className="overflow-auto max-h-[70vh]">
            <table>
              <thead>
                <tr>
                  <th>Timestamp (UTC)</th>
                  <th>Type</th>
                  <th>Source</th>
                  <th>Description</th>
                  <th>Registry Path</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((e: any, i: number) => (
                  <tr key={i}>
                    <td className="mono text-xs whitespace-nowrap">{new Date(e.Timestamp || e.timestamp).toISOString().replace("T", " ").slice(0, 19)}</td>
                    <td><span className={`badge ${getTypeBadge(e.Type || e.type)}`}>{e.Type || e.type}</span></td>
                    <td className="text-xs">{e.Source || e.source}</td>
                    <td className="text-xs max-w-md truncate">{e.Description || e.description}</td>
                    <td className="mono text-[11px] text-gray-500 max-w-xs truncate">{e.Path || e.path}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : (
          <p className="text-gray-500 text-sm text-center py-10">
            {selectedCaseId ? "No timeline events. Import evidence to generate timeline data." : "Select a case to view timeline."}
          </p>
        )}
      </div>
    </div>
  );
}
