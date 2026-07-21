const API_BASE = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';

async function request<T>(path: string, options?: RequestInit): Promise<T> {
  const res = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...options?.headers,
    },
  });
  if (!res.ok) {
    const err = await res.json().catch(() => ({ error: res.statusText }));
    throw new Error(err.error || res.statusText);
  }
  return res.json();
}

// Cases
export const api = {
  cases: {
    list: () => request<any[]>('/api/cases'),
    get: (id: string) => request<any>(`/api/cases/${id}`),
    create: (data: { name: string; investigator: string; description: string }) =>
      request<any>('/api/cases', { method: 'POST', body: JSON.stringify(data) }),
    stats: (id: string) => request<any>(`/api/cases/${id}/stats`),
  },
  evidence: {
    list: (caseId: string) => request<any[]>(`/api/cases/${caseId}/evidence`),
    import: (caseId: string, filePath: string, logFilePaths?: string[]) =>
      request<any>(`/api/cases/${caseId}/evidence`, {
        method: 'POST',
        body: JSON.stringify({ filePath, logFilePaths }),
      }),
  },
  keys: {
    roots: (evidenceId: string) => request<any[]>(`/api/evidence/${evidenceId}/keys`),
    children: (evidenceId: string, parentId: string) =>
      request<any[]>(`/api/evidence/${evidenceId}/keys/${parentId}/children`),
    values: (evidenceId: string, keyId: string) =>
      request<any[]>(`/api/evidence/${evidenceId}/keys/${keyId}/values`),
    deleted: (evidenceId: string) => request<any[]>(`/api/evidence/${evidenceId}/deleted-keys`),
  },
  search: {
    query: (evidenceId: string, queryText: string) =>
      request<{ count: number; results: any[] }>('/api/search', {
        method: 'POST',
        body: JSON.stringify({ evidenceId, query: queryText }),
      }),
  },
  timeline: {
    get: (caseId: string) => request<any[]>(`/api/cases/${caseId}/timeline`),
  },
  findings: {
    list: (caseId: string) => request<any[]>(`/api/cases/${caseId}/findings`),
    add: (caseId: string, data: any) =>
      request<any>(`/api/cases/${caseId}/findings`, {
        method: 'POST',
        body: JSON.stringify(data),
      }),
  },
  bookmarks: {
    list: (caseId: string) => request<any[]>(`/api/cases/${caseId}/bookmarks`),
    add: (caseId: string, data: any) =>
      request<any>(`/api/cases/${caseId}/bookmarks`, {
        method: 'POST',
        body: JSON.stringify(data),
      }),
  },
};
