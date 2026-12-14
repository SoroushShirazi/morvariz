# State Management Map (Batch103)

Server: useApi per view + refresh-after-mutation (no duplicated caches, no second cache lib). Form: local useState + ReasonDialog/Field (server is authority; no optimistic writes). UI-local: tabs/drawer/selection near owner (no globalizing). URL: search/filter/page via useSearchParams (shareable, Back-safe). Prefs: localStorage (theme/lang/display/views — non-sensitive). Auth: memory token + HttpOnly cookie (never localStorage). No sensitive state in URLs. No race defects found (abort + cancelled flags where racing; refresh-after-write everywhere).
