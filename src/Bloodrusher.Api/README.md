# Bloodrusher API

Standalone ASP.NET Core 10 API for the Bloodrusher platform. The API is under active development and is not deployed to the production VPS.

## Build and test

From repository root:

```bash
dotnet restore tests/Bloodrusher.Api.Tests/Bloodrusher.Api.Tests.csproj
dotnet build src/Bloodrusher.Api/Bloodrusher.Api.csproj --configuration Release --no-restore
dotnet test tests/Bloodrusher.Api.Tests/Bloodrusher.Api.Tests.csproj --configuration Release --no-restore
```

Build the production container from repository root:

```bash
docker build -f src/Bloodrusher.Api/Dockerfile -t bloodrusher-api:local .
```

The runtime image listens on port 8080 and runs as a non-root user.

## Runtime configuration

Required outside Development:

- `ConnectionStrings__Bloodrusher`: PostgreSQL connection string.
- `AUTH_SIGNING_KEY`: at least 64 characters of high-entropy signing material. Keep it in the server secret store.
- `FLASHCALL_TOKEN`: FlashCall project key. Keep it in the server secret store.

The API creates an ephemeral signing key in Development only. Never use that behavior in production. Never commit credentials, place them in the launcher, or print them in logs.

FlashCall requires the token in the status query string. HTTP request URL logging for the FlashCall client must remain disabled or redact the token-bearing query.

## Account profile API

- `GET /api/v1/account/profile` — returns the authenticated account profile.
- `PUT /api/v1/account/profile` — updates the display name; display names are unique without regard to case. The request must include the `expectedUpdatedAt` value returned by the latest profile read; stale writes return HTTP 409.
- `POST /api/v1/auth/revoke-all` — revokes all refresh sessions for the authenticated account.
- `POST /api/v1/account/phone/change/start` — starts a verified phone-number change for the authenticated account. Complete it using the existing `POST /api/v1/auth/phone/poll` flow and its returned session secret.

## Characters API

All character endpoints require an authenticated account. A maximum of 10 characters is allowed per account.

- `GET /api/v1/characters` — list the current account's characters.
- `POST /api/v1/characters` — create a character; the first character becomes active.
- `PUT /api/v1/characters/{characterId}/name` — rename with an `expectedUpdatedAt` concurrency value.
- `POST /api/v1/characters/{characterId}/activate` — switch the active character.
- `DELETE /api/v1/characters/{characterId}` — delete; deleting the active character activates the oldest remaining character.

Character names are unique per account without regard to case. A partial unique index guarantees at most one active character per account.

## Current authentication API

- `POST /api/v1/auth/phone/start` — starts phone verification; request body: `{ "phone": "+79161234567" }`.
- `POST /api/v1/auth/phone/poll` — checks status; request body contains `verificationId` and the one-time `sessionSecret` returned by start.
- `POST /api/v1/auth/refresh` — rotates a refresh token.
- `POST /api/v1/auth/revoke` — revokes the supplied refresh session and requires a valid access token.

The provider verification ID is never returned to the launcher. The session secret is generated from 256 bits of randomness; only its SHA-256 hash is persisted. Access tokens are short-lived JWTs. Refresh tokens are opaque, random, rotated on use, and stored as hashes.

Authentication start, poll and refresh routes have per-IP in-process rate limits. A database-backed per-phone hourly attempt limit is also applied. These limits are useful for a single API instance; production multi-instance deployments need a shared distributed limiter and additional abuse controls.

## Persistence

The initial PostgreSQL migration is in `Infrastructure/Persistence/Migrations`. It creates accounts, phone verification sessions, refresh sessions, their foreign keys, unique constraints, and indexes. Apply migrations deliberately with the EF Core CLI after reviewing the target database; production startup does not automatically mutate the schema.

The EF model uses explicit snake_case column names matching the migration. A model test guards these mappings.

## FlashCall adapter

- `POST /api/v1/get-phone` with `token` and an E.164 phone number.
- `GET /api/v1/status` with `token` and provider verification ID.
- The create response's destination number is the JSON `phone` property.
- Provider statuses map to `Pending`, `Confirmed`, and `Expired`.

No real provider request is made by CI. Live integration testing requires explicit operational approval and a configured secret.

## Current limitations before production

- Authentication endpoints need PostgreSQL integration tests, provider contract tests, concurrency tests against PostgreSQL, and load/abuse testing.
- Rate limits are process-local and need a shared store before horizontal scaling.
- Refresh-token family revocation is implemented; access JWTs remain valid until their short expiry after logout or suspected replay.
- FlashCall duplicate-session behavior can return HTTP 409 when the provider reuses an active provider verification ID. The caller should continue the original attempt.
- No account/profile/characters/skins/economy/shop/news modules are production-ready yet.
- No deployment, schema migration, firewall, DNS, or VPS changes have been performed by this project branch.

Do not deploy this API until integration tests, secret provisioning, backups, monitoring, reverse-proxy configuration, rollback steps, and operational review are complete.
