# Bloodrusher API

Initial .NET 8 backend scaffold. This project is intentionally not deployed and does not expose phone-verification endpoints yet.

## Build

From repository root:

```bash
dotnet restore src/Bloodrusher.Api/Bloodrusher.Api.csproj
dotnet build src/Bloodrusher.Api/Bloodrusher.Api.csproj --configuration Release --no-restore
```

Docker build from repository root:

```bash
docker build -f src/Bloodrusher.Api/Dockerfile -t bloodrusher-api:local .
```

## Configuration

- `ConnectionStrings__Bloodrusher`: PostgreSQL connection string, supplied only at runtime.
- `FLASHCALL_TOKEN`: FlashCall project key, supplied only at runtime.
- FlashCall base URL and timeout are non-secret values in appsettings.

Never commit credentials, place them in the launcher, or print them in logs. FlashCall requires the token in the status query string; therefore HTTP request URL logging for this named client must remain disabled or redact the token-bearing query.

## FlashCall adapter contract

- `POST /api/v1/get-phone` with `token` and an E.164 phone number.
- `GET /api/v1/status` with `token` and provider verification ID.
- The create response's destination number is the JSON `phone` property.
- Provider statuses map to `Pending`, `Confirmed`, and `Expired`.

## Security boundary

No public verification endpoints are enabled yet. Before enabling them, implement server-owned verification-session records, owner/purpose binding, per-IP/per-number/per-account rate limits, resend cooldowns, expiry enforcement, abuse controls, and an authenticated account flow. Never accept a raw provider verification ID from a client. The client must use an opaque Bloodrusher session ID and the server must resolve it to the provider record.

FlashCall has no webhook at present; status is polled. Polling cadence and deadline belong to an application service so abandoned sessions can be stopped and provider load remains bounded.
