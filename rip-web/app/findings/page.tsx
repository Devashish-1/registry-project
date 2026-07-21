"use client";
import { useEffect, useState } from "react";
import { api } from "@/lib/api";

export default function FindingsPage() {
  const [cases, setCases] = useState<any[]>([]);
  const [selectedCaseId, setSelectedCaseId] = useState("");
  const [findings, setFindings] = useState<any[]>([]);
  const [bookmarks, setBookmarks] = useState<any[]>([]);

  // Form state
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [severity, setSeverity] = useState("Medium");
  const [mitreAttack, setMitreAttack] = useState("");
  const [registryPath, setRegistryPath] = useState("");
  const [message, setMessage] = useState("");

  useEffect(() => {
    api.cases.list().then((c) => {
      setCases(c);
      if (c.length > 0) setSelectedCaseId(c[0].Id || c[0].id);
    }).catch(() => {});
  }, []);

  useEffect(() => {
    if (selectedCaseId) {
      api.findings.list(selectedCaseId).then(setFindings).catch(() => setFindings([]));
      api.bookmarks.list(selectedCaseId).then(setBookmarks).catch(() => setBookmarks([]));
    }
  }, [selectedCaseId]);

  const saveFinding = async () => {
    if (!title || !selectedCaseId) return;
    try {
      await api.findings.add(selectedCaseId, {
        title, description, severity, mitreAttack, registryPath,
      });
      setMessage("Finding saved successfully.");
      setTitle(""); setDescription(""); setMitreAttack(""); setRegistryPath("");
      api.findings.list(selectedCaseId).then(setFindings);
    } catch (e: any) { setMessage(`Error: ${e.message}`); }
  };

  const getSeverityBadge = (s: string) => {
    switch (s?.toLowerCase()) {
      case "critical": return "badge-red";
      case "high": return "badge-amber";
      case "medium": return "badge-blue";
      case "low": return "badge-green";
      default: return "badge-gray";
    }
  };

  return (
    <div className="p-8 fade-in">
      <h1 className="text-2xl font-bold mb-2">Findings & Notes</h1>
      <p className="text-gray-500 text-sm mb-6">Document forensic findings with MITRE ATT&CK mappings</p>

      <select value={selectedCaseId} onChange={(e) => setSelectedCaseId(e.target.value)} className="text-xs w-64 mb-6">
        {cases.map((c) => <option key={c.Id || c.id} value={c.Id || c.id}>{c.Name || c.name}</option>)}
      </select>

      {message && (
        <div className={`mb-4 p-3 rounded-lg text-sm ${message.startsWith("Error") ? "bg-red-900/20 text-red-400" : "bg-emerald-900/20 text-emerald-400"}`}>
          {message}
        </div>
      )}

      <div className="grid grid-cols-3 gap-6">
        {/* Findings List */}
        <div className="col-span-2 space-y-6">
          <div className="card">
            <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider mb-4">Forensic Findings</h2>
            {findings.length > 0 ? (
              <table>
                <thead>
                  <tr><th>Title</th><th>Severity</th><th>MITRE ATT&CK</th><th>Registry Path</th></tr>
                </thead>
                <tbody>
                  {findings.map((f: any, i: number) => (
                    <tr key={i}>
                      <td className="font-medium text-white">{f.Title || f.title}</td>
                      <td><span className={`badge ${getSeverityBadge(f.Severity || f.severity)}`}>{f.Severity || f.severity}</span></td>
                      <td className="mono text-xs text-amber-400">{f.MitreAttack || f.mitreAttack || "—"}</td>
                      <td className="mono text-[11px] text-gray-500 max-w-xs truncate">{f.RegistryPath || f.registryPath || "—"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            ) : (
              <p className="text-gray-500 text-sm text-center py-8">No findings logged yet.</p>
            )}
          </div>

          <div className="card">
            <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider mb-4">Bookmarks</h2>
            {bookmarks.length > 0 ? (
              <table>
                <thead>
                  <tr><th>Name</th><th>Path</th><th>Description</th><th>Created</th></tr>
                </thead>
                <tbody>
                  {bookmarks.map((b: any, i: number) => (
                    <tr key={i}>
                      <td className="font-medium text-white">{b.Name || b.name}</td>
                      <td className="mono text-xs text-blue-400 max-w-xs truncate">{b.Path || b.path}</td>
                      <td className="text-xs">{b.Description || b.description || "—"}</td>
                      <td className="mono text-xs text-gray-500">{new Date(b.CreatedAt || b.createdAt).toLocaleString()}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            ) : (
              <p className="text-gray-500 text-sm text-center py-8">No bookmarks yet.</p>
            )}
          </div>
        </div>

        {/* Add Finding Form */}
        <div className="card h-fit">
          <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider mb-4">Log Finding</h2>
          <div className="space-y-3">
            <input placeholder="Finding Title" value={title} onChange={(e) => setTitle(e.target.value)} className="w-full" />
            <select value={severity} onChange={(e) => setSeverity(e.target.value)} className="w-full text-sm">
              <option>Low</option><option>Medium</option><option>High</option><option>Critical</option>
            </select>
            <input placeholder="MITRE ATT&CK (e.g. T1547.001)" value={mitreAttack} onChange={(e) => setMitreAttack(e.target.value)} className="w-full mono text-xs" />
            <input placeholder="Registry Path" value={registryPath} onChange={(e) => setRegistryPath(e.target.value)} className="w-full mono text-xs" />
            <textarea placeholder="Description & Notes" value={description} onChange={(e) => setDescription(e.target.value)} className="w-full h-28 resize-none" />
            <button onClick={saveFinding} className="btn-primary w-full">Save Finding</button>
          </div>
        </div>
      </div>
    </div>
  );
}
