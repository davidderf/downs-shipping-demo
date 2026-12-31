# DOWNS: Worldwide Shipper Demo

DOWNS (Dependable Overnight Worldwide Network Shipping) is a fictional worldwide shipper. This repo is a public demo of its internal and customer-facing systems.

All companies, people, addresses and shipments in it are synthetic.

## Status

In progress. The first release is the Operations Portal, where staff will search shipments, see a shipment's timeline and work a queue of shipment exceptions, such as delays and damage.

## How it is built

The portal will use React and TypeScript, with a .NET 10 API, hosted on Azure.

- [Project context](docs/references/project-context.md): what is being built, the architecture, and the decisions made so far
- [CLAUDE.md](CLAUDE.md): coding standards and the workflow that people and AI agents follow

## Run it locally

Both ways below open the portal at <http://localhost:5173>, with its API at <http://localhost:5080>. They use the same ports, so stop one before you start the other. Use `localhost`, not `127.0.0.1`, because the API only accepts calls from that address.

You need [Docker](https://docs.docker.com/get-started/get-docker/) with Docker Compose, and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

### Set up once

This creates your own local keys and database password, without showing them. Run it from the repo root:

<details>
<summary>Windows (PowerShell)</summary>

```powershell
if (Test-Path .env) {
  Write-Warning 'There is already a .env file, so nothing was changed.'
} else {
  function New-RandomText {
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    [Convert]::ToBase64String($bytes)
  }
  function New-RsaKey {
    $rsa = New-Object Security.Cryptography.RSACng 3072
    [Convert]::ToBase64String($rsa.Key.Export([Security.Cryptography.CngKeyBlobFormat]::Pkcs8PrivateBlob))
  }
  $password = 'Aa1' + ((New-RandomText) -replace '[^A-Za-z0-9]')
  @{
    'SignIn:SigningKey'       = New-RsaKey
    'SignIn:EncryptionKey'    = New-RsaKey
    'Accounts:ApiKey'         = New-RandomText
    'ConnectionStrings:Downs' = "Server=127.0.0.1,14333;Database=Downs;User ID=sa;Password=$password;TrustServerCertificate=True"
  } | ConvertTo-Json | dotnet user-secrets set --project src/apps/operations-portal/api
  Set-Content .env "LOCAL_SQL_PASSWORD=$password" -Encoding ascii
}
```

</details>

<details>
<summary>macOS or Linux</summary>

```bash
if [ -e .env ]; then
  echo 'There is already a .env file, so nothing was changed.'
else
  new_rsa_key() {
    openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 2>/dev/null |
      openssl pkcs8 -topk8 -nocrypt -outform DER | base64 | tr -d '\n'
  }
  password="Aa1$(openssl rand -hex 24)"
  dotnet user-secrets set --project src/apps/operations-portal/api <<KEYS
{
  "SignIn:SigningKey": "$(new_rsa_key)",
  "SignIn:EncryptionKey": "$(new_rsa_key)",
  "Accounts:ApiKey": "$(openssl rand -base64 32)",
  "ConnectionStrings:Downs": "Server=127.0.0.1,14333;Database=Downs;User ID=sa;Password=$password;TrustServerCertificate=True"
}
KEYS
  (
    umask 077
    echo "LOCAL_SQL_PASSWORD=$password" >.env
    echo 'USER_SECRETS_FOLDER=${HOME}/.microsoft/usersecrets' >>.env
  )
fi
```

On Linux, the API's container can't read the keys until you allow it: `chmod 644 ~/.microsoft/usersecrets/downs-operations-portal-api/secrets.json`. Other accounts on your computer can then read these local keys too.

</details>

It should say "Successfully saved 4 secrets". The keys are in [.NET user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), outside the repo. The `.env` file holds the database password, and git ignores it.

### With Docker

```shell
docker compose up
```

The first start takes a few minutes. It creates the database, then starts the API and the page. After changing code, use `docker compose up --build`. Press Ctrl+C to stop. Accounts are kept for the next start.

### Create your first account

Do this while the portal is running. Use made-up names, and a password of 12 to 128 characters.

<details>
<summary>Windows (PowerShell)</summary>

```powershell
$keys = Get-Content "$env:APPDATA\Microsoft\UserSecrets\downs-operations-portal-api\secrets.json" -Raw | ConvertFrom-Json
$account = Get-Credential -Message 'The new account' -UserName 'pat.example'
$body = @{
  username  = $account.UserName
  firstName = 'Pat'
  lastName  = 'Example'
  password  = $account.GetNetworkCredential().Password
} | ConvertTo-Json
Invoke-RestMethod http://localhost:5080/api/accounts -Method Post -ContentType 'application/json' -Headers @{ 'X-Api-Key' = $keys.'Accounts:ApiKey' } -Body $body
```

</details>

<details>
<summary>macOS or Linux (needs <a href="https://jqlang.org/">jq</a>)</summary>

```bash
printf 'Password for pat.example: ' && read -rs password && echo
PASSWORD=$password jq -n '{username: "pat.example", firstName: "Pat", lastName: "Example", password: env.PASSWORD}' |
  curl -sS http://localhost:5080/api/accounts --json @- \
    -H "X-Api-Key: $(jq -r '."Accounts:ApiKey"' ~/.microsoft/usersecrets/downs-operations-portal-api/secrets.json)"
```

</details>

It answers with the new account's ID and names. Then sign in at <http://localhost:5173>.

### Without Docker for the page and API

This way shows changes to the page's code as you save them. Only the database runs in Docker. You also need the [Node](https://nodejs.org/) version in [.nvmrc](.nvmrc).

1. Start the database and prepare it, from the repo root. This ends when the database is ready, and the database keeps running:

   ```shell
   docker compose run --build --rm database-config
   ```

2. Start the API:

   ```shell
   dotnet run --project src/apps/operations-portal/api
   ```

3. In a second terminal, start the page:

   ```shell
   cd src/apps/operations-portal/web
   npm ci
   npm run dev
   ```

`docker compose stop` stops the database.

### If it doesn't start

| What you see                                 | What to do                                                                                                                                                          |
| -------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `bind source path does not exist`            | The local keys are missing. Follow [Set up once](#set-up-once)                                                                                                      |
| The `LOCAL_SQL_PASSWORD` variable is not set | The `.env` file is missing. Follow [Set up once](#set-up-once). If you ran the portal before, do the next row first                                                 |
| `SQL error 18456` from `database-config`     | The database was created with another password. `docker compose down --volumes` deletes the local database **and its accounts**, and the next start makes a new one |

### Run the tests

- C#: `dotnet test` from the repo root
- TypeScript: `npm ci`, then `npm test`, in `src/apps/operations-portal/web`

## Credits and license

This repo is released under the MIT License, © 2026 David Derf. See [LICENSE](LICENSE).

It started from David Derf's AI-Assisted Development Starter Kit. Most of the skills in [.claude/skills/](.claude/skills/) are derived from [superpowers](https://github.com/obra/superpowers), © 2025 Jesse Vincent, used under the MIT License. See [.claude/skills/LICENSE](.claude/skills/LICENSE).

The portal's fonts, Nunito and Inter, are used under the SIL Open Font License. See the [Nunito license](src/apps/operations-portal/web/public/font-licenses/nunito-LICENSE.txt) and the [Inter license](src/apps/operations-portal/web/public/font-licenses/inter-LICENSE.txt).
