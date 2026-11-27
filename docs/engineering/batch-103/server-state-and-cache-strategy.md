# Server State & Cache Strategy (Batch103)

No cache library and none needed: mount/param-change/refetch via useApi; mutations call refresh(); palette uses direct api()+AbortController to avoid hook-state races. No duplicated server data across contexts (roster fetched per view). No optimistic updates for irreversible ops. Stale-arrival prevented (cancelled flags + abort). No second cache invented.
