# Set up local SQL Server

The [lifecycle scripts](local-automation.md) create a separate SQL environment for each checkout. Use this guide for the standalone SQL environment on port 14333 and its existing databases.

Use Windows, Docker Desktop with its Linux x64 engine, Docker Compose, PowerShell 7 and OpenSSL 3. Git for Windows often supplies OpenSSL in its installation's usr/bin directory. SQL Server 2022 Developer is for development and testing. Verify license eligibility and authorize any trust-store changes on your own machine.

The [Compose file](../../database/local/compose.yaml) pins the image digest and publishes only 127.0.0.1:14333. SQL Server forces encryption. It receives the leaf certificate and key through a read-only volume with restricted permissions. The CA private key stays on the Windows host. [SQL Server TLS documentation](https://learn.microsoft.com/en-us/sql/linux/sql-server-linux-encrypted-connections?tabs=client&view=sql-server-ver16)

## Fresh environment

Run from the repository root on a local Docker context. If existing EIG containers, volumes or a listener on 14333 are present, use the restart procedure instead.

```
docker context show
docker compose version
docker ps -a --filter 'name=^/eig-sql-dev-sqlserver$'
docker volume ls --filter 'name=eig-sql-dev'
Get-NetTCPConnection -State Listen -LocalPort 14333 -ErrorAction SilentlyContinue
```

Generate a development CA and a server certificate for localhost and 127.0.0.1. The block preserves any existing SQL setup directory. Restrict the local folder to your Windows user and authorized administrators. Keep the private keys and generated bootstrap password outside the repository.

```powershell
$ErrorActionPreference = 'Stop'
$opensslCommand = Get-Command openssl.exe -ErrorAction SilentlyContinue
$openssl = if ($opensslCommand) { $opensslCommand.Source } else {
    Join-Path $env:ProgramFiles 'Git\usr\bin\openssl.exe'
}
if (!(Test-Path -LiteralPath $openssl -PathType Leaf)) {
    throw 'OpenSSL 3 was not found. Put it on PATH or point $openssl to its installed executable.'
}
& $openssl version
if ($LASTEXITCODE -ne 0) { throw 'OpenSSL failed to start in this shell.' }
$local = Join-Path $env:LOCALAPPDATA 'EIG\SqlServer\eig-sql-dev'
if (Test-Path -LiteralPath $local) { throw 'EIG SQL inputs already exist. Use the restart procedure.' }
$leaf = Join-Path $local 'server-tls'
New-Item -ItemType Directory -Path $leaf | Out-Null

function Invoke-EigOpenSsl {
    & $openssl @args
    if ($LASTEXITCODE -ne 0) { throw 'OpenSSL failed. Review the local certificate setup before continuing.' }
}

$caKey = Join-Path $local 'ca.key'
$caPem = Join-Path $local 'ca.pem'
$caCer = Join-Path $local 'ca.cer'
$csr = Join-Path $local 'server.csr'
$ext = Join-Path $local 'server.ext'
$serverKey = Join-Path $leaf 'server.key'
$serverPem = Join-Path $leaf 'server.pem'

Invoke-EigOpenSsl req -x509 -newkey rsa:2048 -noenc -days 365 -sha256 -subj '/CN=EIG local development CA' -addext 'basicConstraints=critical,CA:TRUE,pathlen:0' -addext 'keyUsage=critical,keyCertSign,cRLSign' -keyout $caKey -out $caPem
Invoke-EigOpenSsl req -new -newkey rsa:2048 -noenc -subj '/CN=localhost' -keyout $serverKey -out $csr
@(
    'basicConstraints=critical,CA:FALSE'
    'keyUsage=critical,digitalSignature,keyEncipherment'
    'extendedKeyUsage=serverAuth'
    'subjectAltName=IP:127.0.0.1,DNS:localhost'
) | Set-Content -LiteralPath $ext -Encoding ascii
Invoke-EigOpenSsl x509 -req -in $csr -CA $caPem -CAkey $caKey -CAcreateserial -days 90 -sha256 -extfile $ext -out $serverPem
Invoke-EigOpenSsl verify -purpose sslserver -verify_ip 127.0.0.1 -CAfile $caPem $serverPem
Invoke-EigOpenSsl x509 -in $caPem -outform der -out $caCer

$envFile = Join-Path $local 'compose.env'
$bootstrapPassword = 'Aa1!' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
$tlsPath = $leaf.Replace('\', '/').Replace("'", "\'")
@("EIG_SQL_TLS_SOURCE='$tlsPath'", "MSSQL_SA_PASSWORD=$bootstrapPassword") |
    Set-Content -LiteralPath $envFile -Encoding utf8NoBOM
Remove-Variable bootstrapPassword
```

Review the public CA certificate you just generated, then explicitly trust it for your Windows user. Run the provisioner and Gateway as that same user. [Windows Import-Certificate documentation](https://learn.microsoft.com/en-us/powershell/module/pki/import-certificate)

```powershell
Import-Certificate -FilePath $caCer -CertStoreLocation Cert:\CurrentUser\Root | Out-Null
docker compose --env-file $envFile -f .\database\local\compose.yaml config --quiet
if ($LASTEXITCODE -ne 0) { throw 'Invalid Compose configuration.' }
docker compose --env-file $envFile -f .\database\local\compose.yaml up -d
if ($LASTEXITCODE -ne 0) { throw 'SQL Compose startup failed.' }
docker compose --env-file $envFile -f .\database\local\compose.yaml ps
```

Wait until SQL Server is ready for client connections. If needed, inspect the SQL service with docker logs --tail 100 eig-sql-dev-sqlserver. The demo provisioner establishes an authenticated, certificate-validated connection before creating the scoped database and identities. Continue with the [local demo runbook](local-mvp.md).

## Already provisioned

Reuse the existing external inputs and volumes. If the existing EIG SQL container is stopped, start it with docker start eig-sql-dev-sqlserver. Confirm loopback-only publication and a valid, trusted SQL certificate. The bootstrap secret must match that server when provisioning a new database.

Keep the DPAPI credentials and database for each existing demo run. A fresh run uses a new run ID and applies the schema once. Use the [reset procedure](local-mvp.md#reset-between-rehearsals) to clear rehearsal orders from an enrolled database.

The SQL image receives its bootstrap password in its container environment. Restrict local Docker access, since administrators can inspect that environment. Use docker compose config --quiet to validate without printing secrets. Keep TLS validation enabled. To stop the owned SQL container while retaining the volumes, use docker stop eig-sql-dev-sqlserver.
