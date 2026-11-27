# OWNER DEMO GUIDE — Morvariz Demo (Batch108)

No backend knowledge needed. Every command runs from the repository root
(`.../proud-wolf`) in PowerShell.

## A. Start the demo (one command)
```
powershell -ExecutionPolicy Bypass -File scripts/demo/start-demo.ps1
```
Wait for `DEMO UP`. Open `http://127.0.0.1:5390`. If the DB was never set up:
`scripts/demo/setup-demo-db.ps1` first, then seed (C).

## B. Open it on your phone
1. Same Wi-Fi on PC and phone.
2. `powershell -ExecutionPolicy Bypass -File scripts/demo/start-mobile-preview.ps1`
3. Scan the printed QR (or type the `http://192.168.100.XXX:5391` URL).
4. If the phone can't connect: allow `vite` TCP inbound on Private networks in Windows Firewall, then retry. Re-run the script if the IP changed.
5. Optional: browser menu → "Add to Home screen" (PWA).

## C. Accounts & data
- Owner: `demo.owner@demo.lab` · Technician: `demo.tech@demo.lab`. Passwords are in `$env:TEMP/demo-credentials.json` on the PC (copy them to the guest privately; never post them publicly).
- Seed (first time / after reset): `scripts/demo/seed-demo-data.ps1 -ApiUrl http://127.0.0.1:5399` — safe to re-run.
- Walkthrough: Dashboard (real counts) → Cases (filter Draft→Completed) → open DEMO-1004 (bridge + 3D asset + revision request) → Work queue as tech → QC inspection on DEMO-1005 → Shipment TRK-DEMO-1 → issued invoice (PDF) → Inventory balances.

## D. Invite a remote guest (needs cloudflared installed)
1. Start Demo + seed. 2. `scripts/demo/start-demo-tunnel.ps1` → copy the `https://*.trycloudflare.com` URL. 3. Share URL + `demo.tech` credentials 1:1. 4. Stop with Ctrl+C (URL dies instantly). 5. Rotate: reset + re-seed for fresh passwords.

## E. Reset the demo
`scripts/demo/reset-demo-data.ps1` (type DEMO to confirm) — wipes ONLY the Demo org, then re-seed (C).

## F. Stop everything
`scripts/demo/stop-demo.ps1` (Demo stack only). Check: `scripts/demo/status-demo.ps1`.

## G. Troubleshooting
API down → restart start-demo; dashboard error → check API first, then Refresh; 429 on login → wait a minute and retry; phone issues → see B; guest stuck → confirm they use `demo.tech`, not owner.
