# Digital Studio UX & Tool Catalog (Batch109)

Layout: top command bar (camera presets, fit/frame/capture/fullscreen — grouped, not 70-in-a-row), case-context banner (ref, status, patient ref, Back to case), central viewport (orbit/pan/zoom, grid/axes/bbox, shading modes, clipping via Display panel), left scene explorer (Models + collections + Case models grouped by scan role + Sources), right properties (render mode, material, opacity, collection, scan role, scale + provenance/stats), bottom contextual panels (Display & measure, Review notes, Design handoff, transform matrix, undo/redo).

Discoverability: tool groups with section headings, per-control tooltips/titles, disabled states with reasons ("Requires an accepted case…", "No case model loaded"), empty states with next actions, local-only badges, keyboard: Escape cancels armed tools. Command palette: global Ctrl+K covers module/record search; in-Studio tool search is Post-V1 polish (tools are grouped + labeled; panel count is bounded).

Dental context: case → patient ref → lines (tooth/shade) → asset roles → revision → review → handoff → production, all visible in one scroll. Odontogram lives on the case chart tab (linked, same tooth refs).
