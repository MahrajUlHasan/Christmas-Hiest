# Free hosting: Oracle Cloud Always Free

Costs $0 forever. One-time setup ~30 min.

## You do this (accounts/console)

1. **DuckDNS** — https://www.duckdns.org → sign in (Google/GitHub) → create a
   subdomain like `christmasheist` → you get `christmasheist.duckdns.org`.
   Leave the IP field empty for now.

2. **Oracle Cloud** — https://cloud.oracle.com → Create account (Always Free,
   card required for ID but never charged on Always Free resources).
   - Create → Compute → Instances → Create instance.
   - Image: **Ubuntu 22.04** (or 24.04). Shape: **VM.Standard.E2.1.Micro**
     (Always Free, x86) or an Ampere ARM A1 (also Always Free).
   - Networking: default VCN is fine. Assign a **public IPv4** (default).
   - Add your SSH public key (generate one with `ssh-keygen` if needed).
   - Create. Note the **public IP**.

3. **Point DuckDNS at it** — put the VM's public IP in your DuckDNS subdomain.

4. **Open ports in Oracle** — VCN → Subnets → your subnet → Security List →
   Add Ingress Rules: TCP **80** and TCP **443** from `0.0.0.0/0`. (The Oracle
   Security List is a separate firewall from the OS — this step is the one
   everyone forgets.)

## On the VM (one paste)

```bash
ssh ubuntu@<VM-IP>
curl -fsSL https://raw.githubusercontent.com/MahrajUlHasan/Christmas-Hiest/main/deploy/setup-oracle.sh | sudo bash
```

Then edit `/etc/caddy/Caddyfile`: replace `christmasheist.duckdns.org` with your
subdomain, and run `sudo systemctl reload caddy`.

## Result

- `https://<yoursubdomain>.duckdns.org` → the phone page (create/join by room code)
- `wss://<yoursubdomain>.duckdns.org/ws?role=...&room=CODE` → WebSocket over TLS
- Server auto-restarts (systemd). Update = `cd /opt/christmas-heist && sudo git pull && cd server && sudo npm ci --omit=dev && sudo systemctl restart christmas-heist`

## Notes

- The VM's public IP is ephemeral by default — it's free to keep, or assign a
  reserved IP (also free) if you want it permanent.
- Host page has no auth — treat room codes as the only gate. Fine for parties;
  don't post the URL publicly.
- For the office LAN version you don't need any of this — just `node server.js`.
