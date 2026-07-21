"use client";
import { useState, useEffect } from "react";
import { api } from "@/lib/api";

export default function CasesPage() {
  const [cases, setCases] = useState<any[]>([]);
  const [loaded, setLoaded] = useState(false);
  const [name, setName] = useState("");
  const [investigator, setInvestigator] = useState("");
  const [description, setDescription] = useState("");
  const [importCaseId, setImportCaseId] = useState("");
  const [hivePath, setHivePath] = useState("");
  const [logPaths, setLogPaths] = useState("");
  const [importing, setImporting] = useState(false);
  const [message, setMessage] = useState("");

  const loadCases = async () => {
    try {
      const c = await api.cases.list();
      setCases(c);
      setLoaded(true);
      if (c.length > 0 && !importCaseId) setImportCaseId(c[0].Id || c[0].id);
    } catch { setLoaded(true); }
  };

  useEffect(() => {
    if (!loaded) loadCases();
  }, [loaded]);

  const createCase = async () => {
    if (!name) return;
    try {
      const c = await api.cases.create({ name, investigator, description });
      setMessage(`Case "${name}" created successfully.`);
      setName(""); setInvestigator(""); setDescription("");
      loadCases();
    } catch (e: any) { setMessage(`Error: ${e.message}`); }
  };

  const importHive = async () => {
    if (!importCaseId || !hivePath) return;
    setImporting(true);
    setMessage("");
    try {
      const logs = logPaths ? logPaths.split(",").map(s => s.trim()).filter(Boolean) : undefined;
      await api.evidence.import(importCaseId, hivePath, logs);
      setMessage(`Hive "${hivePath}" imported and parsed successfully.`);
      setHivePath(""); setLogPaths("");
    } catch (e: any) { setMessage(`Error: ${e.message}`); }
    setImporting(false);
  };

  return (
    <div className="p-8 fade-in">
      <h1 className="text-2xl font-bold mb-6">Case Manager</h1>

      <div className="grid grid-cols-2 gap-6 mb-8">
        {/* Create Case */}
        <div className="card">
          <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider mb-4">Create New Investigation</h2>
          <div className="space-y-3">
            <input placeholder="Case Name" value={name} onChange={(e) => setName(e.target.value)} className="w-full" />
            <input placeholder="Lead Investigator" value={investigator} onChange={(e) => setInvestigator(e.target.value)} className="w-full" />
            <textarea placeholder="Case Description" value={description} onChange={(e) => setDescription(e.target.value)} className="w-full h-20 resize-none" />
            <button onClick={createCase} className="btn-primary w-full">Initialize Case</button>
          </div>
        </div>

        {/* Import Evidence */}
        <div className="card">
          <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider mb-4">Import Registry Hive</h2>
          <div className="space-y-3">
            <select value={importCaseId} onChange={(e) => setImportCaseId(e.target.value)} className="w-full text-sm">
              <option value="">Select Case...</option>
              {cases.map((c) => (
                <option key={c.Id || c.id} value={c.Id || c.id}>{c.Name || c.name}</option>
              ))}
            </select>
            <input placeholder="Hive File Path (e.g. C:\Windows\System32\config\SYSTEM)" value={hivePath} onChange={(e) => setHivePath(e.target.value)} className="w-full mono text-xs" />
            <input placeholder="Transaction Log Paths (comma-separated, optional)" value={logPaths} onChange={(e) => setLogPaths(e.target.value)} className="w-full mono text-xs" />
            <button onClick={importHive} disabled={importing} className="btn-primary w-full disabled:opacity-50">
              {importing ? "Parsing & Importing..." : "Import & Parse Hive"}
            </button>
          </div>
        </div>
      </div>

      {message && (
        <div className={`mb-6 p-3 rounded-lg text-sm ${message.startsWith("Error") ? "bg-red-900/20 text-red-400 border border-red-800/30" : "bg-emerald-900/20 text-emerald-400 border border-emerald-800/30"}`}>
          {message}
        </div>
      )}

      {/* Cases List */}
      <div className="card">
        <h2 className="text-sm font-bold text-gray-400 uppercase tracking-wider mb-4">Existing Cases</h2>
        {cases.length === 0 ? (
          <p className="text-gray-500 text-sm py-8 text-center">No cases created yet.</p>
        ) : (
          <table>
            <thead>
              <tr>
                <th>Case Name</th>
                <th>Investigator</th>
                <th>Created</th>
                <th>Last Modified</th>
              </tr>
            </thead>
            <tbody>
              {cases.map((c) => (
                <tr key={c.Id || c.id}>
                  <td className="font-medium text-white">{c.Name || c.name}</td>
                  <td>{c.Investigator || c.investigator || "—"}</td>
                  <td className="mono text-xs">{new Date(c.CreatedAt || c.createdAt).toLocaleString()}</td>
                  <td className="mono text-xs">{new Date(c.ModifiedAt || c.modifiedAt).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
