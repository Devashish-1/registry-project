"use client";
import { useEffect, useState, useCallback } from "react";
import { api } from "@/lib/api";

interface TreeNode {
  id: string;
  name: string;
  path: string;
  subKeyCount: number;
  valueCount: number;
  isDeleted: boolean;
  lastWriteTime: string | null;
  offset: number;
  children?: TreeNode[];
  expanded?: boolean;
  loaded?: boolean;
}

export default function ExplorerPage() {
  const [cases, setCases] = useState<any[]>([]);
  const [evidence, setEvidence] = useState<any[]>([]);
  const [selectedCaseId, setSelectedCaseId] = useState("");
  const [selectedEvidenceId, setSelectedEvidenceId] = useState("");
  const [tree, setTree] = useState<TreeNode[]>([]);
  const [selectedKey, setSelectedKey] = useState<TreeNode | null>(null);
  const [values, setValues] = useState<any[]>([]);
  const [selectedValue, setSelectedValue] = useState<any>(null);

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

  useEffect(() => {
    if (selectedEvidenceId) {
      api.keys.roots(selectedEvidenceId).then((keys) => {
        setTree(keys.map(mapKey));
      }).catch(() => {});
    }
  }, [selectedEvidenceId]);

  function mapKey(k: any): TreeNode {
    return {
      id: k.id || k.Id,
      name: k.name || k.Name,
      path: k.path || k.Path,
      subKeyCount: k.subKeyCount ?? k.SubKeyCount ?? 0,
      valueCount: k.valueCount ?? k.ValueCount ?? 0,
      isDeleted: k.isDeleted ?? k.IsDeleted ?? false,
      lastWriteTime: k.lastWriteTime || k.LastWriteTime || null,
      offset: k.offset ?? k.Offset ?? 0,
      expanded: false,
      loaded: false,
    };
  }

  const toggleNode = useCallback(async (node: TreeNode) => {
    const newTree = [...tree];
    if (node.expanded) {
      node.expanded = false;
      setTree([...tree]);
      return;
    }
    if (!node.loaded && node.subKeyCount > 0) {
      const children = await api.keys.children(selectedEvidenceId, node.id);
      node.children = children.map(mapKey);
      node.loaded = true;
    }
    node.expanded = true;
    setTree([...tree]);
  }, [tree, selectedEvidenceId]);

  const selectKey = useCallback(async (node: TreeNode) => {
    setSelectedKey(node);
    setSelectedValue(null);
    try {
      const vals = await api.keys.values(selectedEvidenceId, node.id);
      setValues(vals);
    } catch { setValues([]); }
  }, [selectedEvidenceId]);

  const renderTree = (nodes: TreeNode[], depth: number = 0): React.ReactNode => {
    return nodes.map((node) => (
      <div key={node.id}>
        <div
          className={`flex items-center gap-1 py-1 px-2 cursor-pointer hover:bg-[#1a1a1f] rounded text-sm ${selectedKey?.id === node.id ? "bg-blue-500/10 text-blue-400" : ""}`}
          style={{ paddingLeft: `${depth * 16 + 8}px` }}
        >
          {node.subKeyCount > 0 ? (
            <button onClick={() => toggleNode(node)} className="text-gray-500 hover:text-white w-4 text-xs">
              {node.expanded ? "▼" : "▶"}
            </button>
          ) : (
            <span className="w-4" />
          )}
          <span onClick={() => selectKey(node)} className={`flex-1 truncate ${node.isDeleted ? "text-red-400 line-through" : ""}`}>
            📁 {node.name}
          </span>
          <span className="text-[10px] text-gray-600">{node.valueCount > 0 ? `${node.valueCount}v` : ""}</span>
        </div>
        {node.expanded && node.children && renderTree(node.children, depth + 1)}
      </div>
    ));
  };

  return (
    <div className="flex h-full fade-in">
      {/* Left: Tree */}
      <div className="w-[350px] border-r border-[#1e1e24] flex flex-col shrink-0">
        <div className="p-3 border-b border-[#1e1e24] space-y-2">
          <select value={selectedCaseId} onChange={(e) => setSelectedCaseId(e.target.value)} className="w-full text-xs">
            {cases.map((c) => <option key={c.Id || c.id} value={c.Id || c.id}>{c.Name || c.name}</option>)}
          </select>
          <select value={selectedEvidenceId} onChange={(e) => setSelectedEvidenceId(e.target.value)} className="w-full text-xs">
            {evidence.map((e) => <option key={e.Id || e.id} value={e.Id || e.id}>{e.FileName || e.fileName}</option>)}
          </select>
        </div>
        <div className="flex-1 overflow-y-auto p-1">
          {tree.length > 0 ? renderTree(tree) : (
            <p className="text-gray-500 text-xs text-center py-10">No keys loaded. Import a hive first.</p>
          )}
        </div>
      </div>

      {/* Right: Values and Details */}
      <div className="flex-1 flex flex-col">
        {/* Key Path Bar */}
        <div className="px-4 py-2 border-b border-[#1e1e24] bg-[#111114]">
          <p className="mono text-xs text-gray-400 truncate">
            {selectedKey ? selectedKey.path : "Select a key from the tree..."}
          </p>
        </div>

        {/* Values Table */}
        <div className="flex-1 overflow-auto">
          {values.length > 0 ? (
            <table>
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Type</th>
                  <th>Data</th>
                  <th>Deleted</th>
                  <th>Offset</th>
                </tr>
              </thead>
              <tbody>
                {values.map((v: any, i: number) => (
                  <tr key={i} onClick={() => setSelectedValue(v)} className={`cursor-pointer ${selectedValue === v ? "!bg-blue-500/10" : ""}`}>
                    <td className="font-medium text-white mono text-xs">{v.name || v.Name || "(Default)"}</td>
                    <td><span className="badge badge-blue">{v.type || v.Type}</span></td>
                    <td className="mono text-xs max-w-xs truncate">{v.dataAsString || v.DataAsString || ""}</td>
                    <td>{(v.isDeleted || v.IsDeleted) ? <span className="badge badge-red">Yes</span> : "—"}</td>
                    <td className="mono text-xs text-gray-500">0x{(v.offset || v.Offset || 0).toString(16).toUpperCase()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : (
            <p className="text-gray-500 text-sm text-center py-10">
              {selectedKey ? "No values for this key." : "Select a key to view its values."}
            </p>
          )}
        </div>

        {/* Hex Viewer / Properties */}
        {selectedValue && (
          <div className="h-[200px] border-t border-[#1e1e24] bg-[#0d0d10] overflow-auto">
            <div className="p-3">
              <p className="text-[10px] text-gray-500 uppercase tracking-wider font-bold mb-2">Hex Viewer</p>
              <pre className="mono text-xs text-emerald-400 whitespace-pre-wrap break-all leading-5">
                {selectedValue.hexDump || selectedValue.HexDump || "No binary data"}
              </pre>
            </div>
          </div>
        )}

        {/* Key Properties */}
        {selectedKey && !selectedValue && (
          <div className="h-[200px] border-t border-[#1e1e24] bg-[#0d0d10] overflow-auto p-4">
            <p className="text-[10px] text-gray-500 uppercase tracking-wider font-bold mb-3">Key Properties</p>
            <div className="grid grid-cols-2 gap-2 text-xs">
              <div><span className="text-gray-500">Name:</span> <span className="text-white">{selectedKey.name}</span></div>
              <div><span className="text-gray-500">Path:</span> <span className="text-gray-300 mono">{selectedKey.path}</span></div>
              <div><span className="text-gray-500">Last Modified:</span> <span className="text-gray-300">{selectedKey.lastWriteTime ? new Date(selectedKey.lastWriteTime).toLocaleString() : "—"}</span></div>
              <div><span className="text-gray-500">Offset:</span> <span className="text-gray-300 mono">0x{selectedKey.offset.toString(16).toUpperCase()}</span></div>
              <div><span className="text-gray-500">Subkeys:</span> <span className="text-gray-300">{selectedKey.subKeyCount}</span></div>
              <div><span className="text-gray-500">Values:</span> <span className="text-gray-300">{selectedKey.valueCount}</span></div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
