# Bloodrusher Backend — план работ и критерии приёмки

## Область работ

Цель — законченный backend для Bloodrusher Launcher и будущих web clients. Это не означает, что все функции уже реализованы. Разработка ведётся в ветке feature/bloodrusher-backend-api; production VPS и launcher main не меняются до отдельного release gate.

## Реестр модулей

| ID | Модуль | Основные сценарии | Критерий готовности |
|---|---|---|---|
| BR-01 | Platform | конфигурация, ошибки, health, tracing | CI + readiness + integration tests |
| BR-02 | Persistence | PostgreSQL, migrations, constraints | чистый deploy и upgrade tests |
| BR-03 | Identity | account, phone/email identities, sessions | lifecycle и security tests |
| BR-04 | FlashCall | start/status/expiry/cooldown | provider contract tests и тестовый звонок |
| BR-05 | Authorization | access/refresh, rotation, revocation | replay/reuse tests |
| BR-06 | Profiles | профиль, настройки | ownership и validation |
| BR-07 | Characters | CRUD, active character | cross-account tests |
| BR-08 | Skins | upload/download/hash | MIME/content/size/path traversal tests |
| BR-09 | Economy | wallet, immutable ledger | concurrency/idempotency/reconciliation |
| BR-10 | Shop | catalog, orders, entitlements | atomic purchase tests |
| BR-11 | Promo codes | activate/limits | race-condition tests |
| BR-12 | Battle Pass | seasons, XP, claims | duplicate claim and season-boundary tests |
| BR-13 | News | drafts, publish, feed | visibility and pagination tests |
| BR-14 | Notifications | inbox, read state | deduplication and ownership |
| BR-15 | Launcher delivery | manifest, versions, artifacts | hash/signature and rollout tests |
| BR-16 | Game telemetry | server status and ping | stale/unknown state and adapter tests |
| BR-17 | Administration | permissions, operations | deny-by-default, MFA, audit |
| BR-18 | Operations | backups, restore, monitoring | restore drill and incident runbook |

## Правила реализации

- Один модуль не считается завершённым по наличию контроллера или DTO.
- Не делать fake data в production endpoints.
- Внешние API вызываются через typed HttpClient с таймаутами и ограничением concurrency.
- Для внешних операций учитывать повторный запрос, сетевой timeout после успешной операции и неизвестный результат.
- Не запускать миграции на production автоматически при старте приложения до отдельной проверенной процедуры.
- Не размещать секреты в GitHub, source code, issue/PR, CI log, command line или клиентском приложении.
- Не использовать общий API key как credential пользователя.
- Нельзя обещать нулевые ошибки; вместо этого требуются автоматические проверки, наблюдаемость, backup и rollback.
- Любой production deploy требует backup, migration plan, health check и rollback plan.

## Порядок приёмки

1. Backend CI должен проходить на каждом push.
2. Unit/integration tests проходят на чистой тестовой PostgreSQL.
3. Security tests проверяют ownership, privilege escalation, rate limiting, replay и mass assignment.
4. DB migration tests проверяют upgrade с предыдущей схемы и восстановление backup.
5. API contract tests проверяют фактические ответы и ошибки.
6. VPS deployment сначала на отдельном staging compose/service; production только после проверки.
7. Launcher integration — отдельная ветка/PR после заморозки API v1 contract.
