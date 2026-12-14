# Server State & Cache Architecture (Batch103)

No cache library and none needed: every view fetches on mount/param-change/refresh; mutations call refresh() (§7.2 convention). No stale-data bugs found (specs assert post-write content: batch84/95/96 mocked + real suites). Palette uses direct api() + abort (not useApi) to avoid hook-state races. No duplicated server data across contexts (roster fetched per view, small). No second cache invented.
