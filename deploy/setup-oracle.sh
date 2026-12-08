#!/usr/bin/env bash
# Christmas Heist — Oracle Cloud Always Free VM setup.
# Run on a fresh Ubuntu VM (x86 or ARM Ampere both fine):
#   curl -sL <this-file> | sudo bash
# or: sudo bash setup-oracle.sh
set -euo pipefail

APP_DIR=/opt/christmas-heist
APP_USER=heist

echo "=== Christmas Heist server setup ==="

# --- Node.js 22 LTS ---
if ! command -v node >/dev/null; then
  curl -fsSL https://deb.nodesource.com/setup_22.x | bash -
  apt-get install -y nodejs
fi
node --version

# --- Caddy (HTTPS reverse proxy -> wss + http on 443) ---
if ! command -v caddy >/dev/null; then
  apt-get install -y debian-keyring debian-archive-keyring apt-transport-https curl
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' > /etc/apt/sources.list.d/caddy-stable.list
  apt-get update && apt-get install -y caddy
fi

# --- App user + code ---
id -u "$APP_USER" >/dev/null 2>&1 || useradd --system --home "$APP_DIR" --shell /usr/sbin/nologin "$APP_USER"
mkdir -p "$APP_DIR"
if [ ! -d "$APP_DIR/.git" ]; then
  git clone --depth 1 https://github.com/MahrajUlHasan/Christmas-Hiest.git "$APP_DIR"
else
  git -C "$APP_DIR" pull --ff-only
fi
cd "$APP_DIR/server"
npm ci --omit=dev
chown -R "$APP_USER":"$APP_USER" "$APP_DIR"

# --- systemd service ---
cat > /etc/systemd/system/christmas-heist.service <<UNIT
[Unit]
Description=Christmas Heist game server
After=network.target

[Service]
Type=simple
User=$APP_USER
WorkingDirectory=$APP_DIR/server
Environment=PORT=3000
ExecStart=/usr/bin/node server.js
Restart=always
RestartSec=3

[Install]
WantedBy=multi-user.target
UNIT

systemctl daemon-reload
systemctl enable --now christmas-heist
systemctl status christmas-heist --no-pager | head -5

echo
echo "=== Done. Next step: put your DuckDNS domain in /etc/caddy/Caddyfile ==="
echo "Use deploy/Caddyfile from the repo: cp $APP_DIR/deploy/Caddyfile /etc/caddy/Caddyfile"
echo "edit the domain line, then: systemctl reload caddy"
echo
echo "IMPORTANT: open port 443 (and 80) in BOTH the Oracle Security List"
echo "(VCN -> subnet -> security rules) AND any OS firewall."
echo "  Oracle: Networking -> Virtual Cloud Networks -> your VCN -> Subnets -> Security List"
echo "  add Ingress: TCP 443 and TCP 80 from 0.0.0.0/0"
echo "  Ubuntu ufw (if enabled): ufw allow 80,443/tcp"
