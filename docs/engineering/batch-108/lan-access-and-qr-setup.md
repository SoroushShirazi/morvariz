# LAN Access & QR Setup (Batch108)

## LAN URL
Printed by both `status-demo.ps1` and `start-mobile-preview.ps1`: first non-loopback IPv4 + web port (this machine: `http://192.168.100.100:5391`). DHCP may change the IP — re-run the script for the current address.

## QR Code
Generated LOCALLY: the script pipes the URL to `npx -y qrcode-terminal` (encoder library download, no external API — the URL never leaves the machine) and prints an ASCII QR for phone scanning. If npx is offline it degrades to URL-only with a clear message (observed in this environment: QR block absent, URL printed — documented, not hidden).
No firewall changes are made by scripts; the owner guide gives the one-time Windows Firewall private-network allowance step.

## Mobile API connectivity
Same-origin design (no `localhost` in any bundle: default `VITE_API_URL` is empty → relative `/api/v1`; dev proxy target is a build-time server concern only). Verified through the LAN IP (page + `/api/v1/info` both 200), which is exactly the path a phone uses.
