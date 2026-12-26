#!/usr/bin/env bash
set -euo pipefail
umask 077

if [[ "${GITHUB_ACTIONS:-}" != true || "${RUNNER_OS:-}" != Linux ]]; then
  echo 'Run this disposable SQL integration job on its Linux GitHub Actions runner.' >&2
  exit 1
fi

image='mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff'
scratch=$(mktemp -d "$RUNNER_TEMP/eig-sql.XXXXXXXX")
name="eig-sql-ci-${scratch##*.}"
container=''
volume=''

cleanup() {
  local status=$?
  trap - EXIT
  if [[ -n "$container" ]]; then docker rm -f "$container" >/dev/null || status=1; fi
  if [[ -n "$volume" ]]; then docker volume rm "$volume" >/dev/null || status=1; fi
  rm -rf -- "$scratch" || status=1
  exit "$status"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

mkdir "$scratch/trust" "$scratch/seed"
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -sha256 \
  -subj '/CN=EIG disposable integration root' \
  -addext 'basicConstraints=critical,CA:TRUE,pathlen:0' \
  -addext 'keyUsage=critical,keyCertSign,cRLSign' \
  -keyout "$scratch/ca.key" -out "$scratch/trust/ca.pem" 2>"$scratch/openssl.log"
openssl req -new -newkey rsa:2048 -nodes -subj '/CN=localhost' \
  -keyout "$scratch/seed/server.key" -out "$scratch/server.csr" 2>"$scratch/openssl.log"
cat > "$scratch/server.ext" <<'EOF'
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectAltName=IP:127.0.0.1,DNS:localhost
EOF
openssl x509 -req -in "$scratch/server.csr" \
  -CA "$scratch/trust/ca.pem" -CAkey "$scratch/ca.key" -CAserial "$scratch/ca.srl" \
  -CAcreateserial -days 1 -sha256 -extfile "$scratch/server.ext" \
  -out "$scratch/seed/server.pem"
openssl verify -purpose sslserver -verify_ip 127.0.0.1 \
  -CAfile "$scratch/trust/ca.pem" "$scratch/seed/server.pem"
openssl rehash "$scratch/trust"
chmod 0755 "$scratch/trust"
chmod 0644 "$scratch/trust/ca.pem"

cat > "$scratch/seed/mssql.conf" <<'EOF'
[network]
tlscert = /var/opt/mssql/tls/server.pem
tlskey = /var/opt/mssql/tls/server.key
tlsprotocols = 1.2
forceencryption = 1
EOF

MSSQL_SA_PASSWORD="Aa1!$(openssl rand -hex 24)"
provisioner_password="Aa1!$(openssl rand -hex 24)"
runtime_password="Aa1!$(openssl rand -hex 24)"
printf '::add-mask::%s\n' "$MSSQL_SA_PASSWORD" "$provisioner_password" "$runtime_password"
export MSSQL_SA_PASSWORD

volume=$(docker volume create "$name")
docker run --rm --network none --user 0 --entrypoint /bin/bash \
  --mount "type=bind,src=$scratch/seed,dst=/seed,readonly" \
  --mount "type=volume,src=$volume,dst=/var/opt/mssql" \
  "$image" -euc '
    chown 10001:0 /var/opt/mssql
    install -d -o 10001 -g 0 -m 0700 /var/opt/mssql/tls
    install -o 10001 -g 0 -m 0400 /seed/server.key /var/opt/mssql/tls/server.key
    install -o 10001 -g 0 -m 0400 /seed/server.pem /var/opt/mssql/tls/server.pem
    install -o 10001 -g 0 -m 0400 /seed/mssql.conf /var/opt/mssql/mssql.conf
  '
container=$(docker create --name "$name" --hostname localhost --publish 127.0.0.1:14333:1433 \
  --mount "type=volume,src=$volume,dst=/var/opt/mssql" \
  --mount "type=bind,src=$scratch/trust,dst=/run/eig-ca,readonly" \
  --mount "type=bind,src=$scratch/trust/ca.pem,dst=/etc/ssl/certs/ca-certificates.crt,readonly" \
  --env ACCEPT_EULA=Y --env MSSQL_PID=Developer --env MSSQL_SA_PASSWORD "$image")
docker start "$container" >/dev/null

sqlcmd() {
  SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" docker exec -i --env SQLCMDPASSWORD \
    --env SSL_CERT_FILE=/run/eig-ca/ca.pem --env SSL_CERT_DIR=/run/eig-ca \
    "$container" /opt/mssql-tools18/bin/sqlcmd \
    -S tcp:localhost,1433 -U sa -N -b -l 3 -t 15 "$@"
}

ready=false
for (( attempt = 1; attempt <= 30; attempt++ )); do
  if sqlcmd -Q 'SET NOCOUNT ON; SELECT 1;' >"$scratch/readiness.log" 2>&1; then
    ready=true
    break
  fi
  sleep 2
done
if [[ "$ready" != true ]]; then
  echo 'SQL Server did not accept a certificate-validated connection in time.' >&2
  cat "$scratch/readiness.log" >&2
  exit 1
fi

# The interpolated credential literals contain only a fixed prefix and generated hex digits.
sqlcmd <<SQL
CREATE DATABASE [EIG_Test_CI];
GO
CREATE LOGIN [eig_ci_provisioner] WITH PASSWORD = '$provisioner_password';
CREATE LOGIN [eig_ci_runtime] WITH PASSWORD = '$runtime_password';
GO
USE [EIG_Test_CI];
CREATE USER [eig_ci_provisioner] FOR LOGIN [eig_ci_provisioner];
ALTER ROLE [db_owner] ADD MEMBER [eig_ci_provisioner];
CREATE USER [eig_ci_runtime] FOR LOGIN [eig_ci_runtime];
GRANT SELECT, INSERT ON SCHEMA::[dbo] TO [eig_ci_runtime];
GO
SQL
unset MSSQL_SA_PASSWORD

connection="Server=127.0.0.1,14333;Initial Catalog=EIG_Test_CI;Encrypt=True;TrustServerCertificate=False;HostNameInCertificate=localhost;Connect Timeout=5"
SSL_CERT_FILE="$scratch/trust/ca.pem" SSL_CERT_DIR="$scratch/trust" \
  EIG_DATABASE_TEST_PROVISIONER_CONNECTION_STRING="$connection;User ID=eig_ci_provisioner;Password=$provisioner_password" \
  EIG_DATABASE_TEST_RUNTIME_CONNECTION_STRING="$connection;User ID=eig_ci_runtime;Password=$runtime_password" \
  dotnet test tests/IntegrationTests/Database/Database.IntegrationTests.csproj \
    --configuration Release --no-build --no-restore --results-directory "$scratch/results" \
    --logger 'trx;LogFileName=sql-integration.trx'

python3 - "$scratch/results/sql-integration.trx" <<'PY'
import sys
import xml.etree.ElementTree as ET

root = ET.parse(sys.argv[1]).getroot()
results = root.findall(".//{*}UnitTestResult")
counters = root.find(".//{*}Counters")
if (
    not results
    or counters is None
    or int(counters.get("total", "0")) != len(results)
    or int(counters.get("passed", "0")) != len(results)
    or any(test.get("outcome") != "Passed" for test in results)
):
    raise SystemExit("SQL integration requires at least one executed test and no failed or skipped tests.")
print(f"Verified {len(results)} passing SQL integration tests.")
PY
