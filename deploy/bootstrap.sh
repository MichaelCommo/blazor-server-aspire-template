#!/usr/bin/env bash
# Idempotent provisioning on Fly.io; safe to re-run: existing resources are skipped.
# Env: FLY_API_TOKEN (or `fly auth login`), FLY_ORG (default: personal), and both or neither of SeedUsers__0__Email, SeedUsers__0__Password.

set -euo pipefail

APP="your-app"
DB_APP="your-app-db"
REGION="iad"
ORG="${FLY_ORG:-personal}"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

command -v flyctl >/dev/null 2>&1 || { echo "flyctl is required: https://fly.io/docs/flyctl/install/" >&2; exit 1; }

echo "==> Web app"
if flyctl status -a "$APP" >/dev/null 2>&1; then
  echo "    $APP exists, skipping"
else
  flyctl apps create "$APP" --org "$ORG"
fi

echo "==> Postgres"
if flyctl status -a "$DB_APP" >/dev/null 2>&1; then
  echo "    $DB_APP exists, skipping"
  # Its password is only ever known below, so a web app without the secret cannot be repaired from here.
  if ! flyctl secrets list -a "$APP" | grep "ConnectionStrings__appdb" >/dev/null; then
    echo "    $APP has no ConnectionStrings__appdb secret, so it could not connect. Set it by hand, or destroy $DB_APP if it holds no data, then run this again." >&2
    exit 1
  fi
else
  PG_PASSWORD="$(openssl rand -hex 16)"
  # Saved before the database exists: if a run stops in between, the next one replaces both.
  # ADO.NET keyword format: Npgsql cannot parse postgres:// URIs. SSL is off because Fly
  # private-network traffic is already WireGuard-encrypted and unmanaged Fly Postgres has no certs.
  flyctl secrets set -a "$APP" --stage \
    "ConnectionStrings__appdb=Host=$DB_APP.flycast;Port=5432;Username=postgres;Password=$PG_PASSWORD;Database=appdb;SSL Mode=Disable"
  flyctl postgres create \
    --name "$DB_APP" --org "$ORG" --region "$REGION" \
    --initial-cluster-size 1 --vm-size shared-cpu-2x --volume-size 5 \
    --password "$PG_PASSWORD"
fi

echo "==> appdb database"
# attach is used only because it creates the appdb database; the app never reads the
# DATABASE_URL secret it sets, so that secret's presence just marks this step as done.
# Not grep -q, which stops reading at the match: flyctl then fails, and pipefail makes that "not attached".
if flyctl secrets list -a "$APP" | grep DATABASE_URL >/dev/null; then
  echo "    already attached, skipping"
else
  flyctl postgres attach "$DB_APP" -a "$APP" --database-name appdb
fi

echo "==> Default admin account"
if [ -n "${SeedUsers__0__Email:-}" ] && [ -n "${SeedUsers__0__Password:-}" ]; then
  flyctl secrets set -a "$APP" --stage \
    "SeedUsers__0__Email=$SeedUsers__0__Email" \
    "SeedUsers__0__Password=$SeedUsers__0__Password"
elif [ -n "${SeedUsers__0__Email:-}${SeedUsers__0__Password:-}" ]; then
  # The app refuses to boot on half an account, so staging one would ship a crash loop.
  echo "    Set both SeedUsers__0__Email and SeedUsers__0__Password, or neither." >&2
  exit 1
else
  echo "    not given: nobody can sign in until there is an admin."
fi

echo "==> First deploy"
# --ha=false: exactly one machine each. Blazor Server has no sticky sessions on Fly's proxy, and a second worker would run every job twice.
flyctl deploy "$SCRIPT_DIR/.." --remote-only --ha=false

echo "==> Done: https://$APP.fly.dev"
echo "    First time? Sign in as the default admin and change its password: https://$APP.fly.dev/account/password"
