"use client";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";

export default function SearchPage() {
  const [cases, setCases] = useState<any[]>([]);
  const [evidence, setEvidence] = useState<any[]>([]);
  const [selectedCaseId, setSelectedCaseId] = useState("");
  const [selectedEvidenceId, setSelectedEvidenceId] = useState("");
  const [query, setQuery] = useState("");
  const [results, setResults] = useState<any[]>([]);
  const [count, setCount] = useState(0);
  const [searching, setSearching] = useState(false);

  useEffect(() => {
    api.cases.list().then((c) => {
      setCases(c);
      if (c.length > 0) setSelectedCaseId(c[0].Id || c[0].id);
    }).catch(() => {});
  }, []);

  useEffect(() => {
    if (selectedCaseId) {
      api.evidence.list(selectedCaseId).then((ev) => {
        setEvidence(ev);
        if (ev.length > 0) setSelectedEvidenceId(ev[0].Id || ev[0].id);
      }).catch(() => {});
    }
  }, [selectedCaseId]);

  const runSearch = async () => {
    if (!selectedEvidenceId) return;
    setSearching(true);
    try {
      const res = await api.search.query(selectedEvidenceId, query);
      setResults(res.results);
      setCount(res.count);
    } catch { setResults([]); setCount(0); }
    setSearching(false);
  };

  return (
    <div className="p-8 fade-in">
      <h1 className="text-2xl font-bold mb-2">Search Engine</h1>
      <p className="text-gray-500 text-sm mb-6">FTS5 trigram full-text search with advanced filters</p>

      <div className="card mb-6">
        <div className="flex gap-3 items-end">
          <div className="flex-1 space-y-2">
            <div className="flex gap-3">
              <select value={selectedCaseId} onChange={(e) => setSelectedCaseId(e.target.value)} className="w-48 text-xs">
                {cases.map((c) => <option key={c.Id || c.id} value={c.Id || c.id}>{c.Name || c.name}</option>)}
              </select>
              <select value={selectedEvidenceId} onChange={(e) => setSelectedEvidenceId(e.target.value)} className="w-48 text-xs">
                {evidence.map((e) => <option key={e.Id || e.id} value={e.Id || e.id}>{e.FileName || e.fileName}</option>)}
              </select>
            </div>
            <input
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              onKeyDown={(e) => e.key === "Enter" && runSearch()}
              placeholder="Search query (e.g. path:Run value:Chrome deleted:true contains:malware)"
              className="w-full mono text-xs"
            />
          </div>
          <button onClick={runSearch} disabled={searching} className="btn-primary h-10 px-8">
            {searching ? "Searching..." : "Search"}
          </button>
        </div>
        <div className="mt-3 flex gap-2">
          <span className="text-[10px] text-gray-500">Filters:</span>
          {["path:", "value:", "type:", "deleted:true", "contains:"].map((f) => (
            <button key={f} onClick={() => setQuery(q => q + " " + f)} className="text-[10px] px-2 py-0.5 rounded bg-[#1a1a1f] text-gray-400 hover:text-white border border-[#2a2a32]">
              {f}
            </button>
          ))}
        </div>
      </div>

      <div className="card">
        <div className="flex items-center justify-between mb-4">
          <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider">Results</h2>
          <span className="text-xs text-gray-500">{count} matches</span>
        </div>
        {results.length > 0 ? (
          <div className="overflow-auto max-h-[60vh]">
            <table>
              <thead>
                <tr>
                  <th>Path</th>
                  <th>Value Name</th>
                  <th>Type</th>
                  <th>Data</th>
                  <th>Deleted</th>
                  <th>Offset</th>
                </tr>
              </thead>
              <tbody>
                {results.map((r: any, i: number) => (
                  <tr key={i}>
                    <td className="mono text-xs max-w-sm truncate text-blue-400">{r.path || r.Path}</td>
                    <td className="mono text-xs text-white">{r.valueName || r.ValueName}</td>
                    <td><span className="badge badge-gray">{r.valueType || r.ValueType}</span></td>
                    <td className="mono text-xs max-w-xs truncate">{r.dataAsString || r.DataAsString}</td>
                    <td>{(r.isDeleted || r.IsDeleted) ? <span className="badge badge-red">Yes</span> : "—"}</td>
                    <td className="mono text-xs text-gray-500">0x{(r.offset || r.Offset || 0).toString(16).toUpperCase()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : (
          <p className="text-gray-500 text-sm text-center py-10">Run a search to see results.</p>
        )}
      </div>
    </div>
  );
}
