# Bloodrusher API

Initial .NET 8 backend scaffold. This project is intentionally not deployed and does not expose phone-verification endpoints yet.

## FlashCall integration

The provider adapter implements the documented FlashCall REST contract:

- `POST /api/v1/get-phone` with `token` and an E.164 phone number.
- `GET /api/v1/status` with `token` and provider verification ID.
- Provider statuses map to `Pending`, `Confirmed`, and `Expired`.

Configure the project token only through the server environment variable `FLASHCALL_TOKEN`. Never commit it, return it to the launcher, or log outbound request URLs. FlashCall requires the token in the status query string, so HTTP request/URL logging for this named client must be disabled or redacted.

## Important implementation boundary

Before adding public verification endpoints, implement persistent verification-session ownership, rate limits, resend cooldowns, abuse controls, and an authenticated account flow. Do not trust a provider verification ID supplied by an arbitrary client. The API must look up the provider ID through a server-owned session record and only confirm the phone bound to that session.

The current FlashCall contract has no webhook; status is polled. The adapter does not poll in a background loop: polling cadence and deadline belong to an application service so abandoned sessions can be stopped and provider load remains bounded.

## Local development

```bash
dotnet restore src/Bloodrusher.Api/Bloodrusher.Api.csproj
dotnet build src/Bloodrusher.Api/Bloodrusher.Api.csproj --no-restore
```

Set `FLASHCALL_TOKEN` in the local process environment only when performing a controlled integration test. The repository intentionally contains no real credentials.
