# Bloodrusher Backend — Master Checklist

Последнее обновление: 30.12.2026
Рабочая ветка: `feature/bloodrusher-backend-api`

Этот файл — единый контрольный список разработки. Галочка ставится только после реализации и проверки. Компиляция без тестов не считается завершением модуля.

## Правила готовности каждого модуля

- [ ] Доменные инварианты и правила доступа определены.
- [ ] API-контракты версионированы и документированы.
- [ ] Валидация входных данных и безопасные ошибки.
- [ ] Ограничения БД, индексы, миграция и snapshot.
- [ ] Unit-тесты домена.
- [ ] Интеграционные тесты PostgreSQL.
- [ ] Тесты авторизации, ownership и конкурентных запросов.
- [ ] Логи не содержат секретов, токенов и персональных данных сверх необходимого.
- [ ] Проверка уязвимостей зависимостей.
- [ ] Документация и operational notes.

## Этап 0. Основа и инженерные практики

- [x] Выделенная backend feature-ветка.
- [x] .NET 10 LTS и CI.
- [x] Dockerfile с non-root runtime.
- [x] PostgreSQL 16 в CI.
- [x] Автоматический NuGet vulnerability audit.
- [x] TreatWarningsAsErrors.
- [x] Первичная миграция Identity.
- [ ] Зафиксировать API conventions, ProblemDetails и единый error contract.
- [ ] Добавить OpenAPI/Swagger с auth схемами и контрактными тестами.
- [ ] Добавить correlation/request IDs и структурированное редактирование чувствительных полей в логах.
- [ ] Добавить архитектурные тесты зависимостей слоёв.
- [ ] Проверить Docker image на CVE и SBOM.

## Этап 1. Identity и Authentication

### Уже реализовано
- [x] E.164 phone value object.
- [x] Account domain entity.
- [x] Phone verification domain state machine.
- [x] FlashCall HTTP adapter.
- [x] Start/poll API endpoints.
- [x] Одноразовый session secret, в БД только SHA-256 hash.
- [x] JWT access tokens.
- [x] Opaque refresh tokens, hash-only persistence.
- [x] Refresh rotation и reuse family revocation.
- [x] Logout-all / revoke all refresh sessions.
- [x] Подавление HttpClient URL-логирования для защиты FlashCall query token.
- [x] Базовые per-IP и per-phone ограничения.
- [x] PostgreSQL migration/model mapping.
- [x] Unit, provider и базовые PostgreSQL integration tests.

### Открытые задачи — блокируют production
- [ ] Разделить registration и login flow с защитой от account enumeration.
- [ ] Добавить стабильную идемпотентность start-verification и безопасное восстановление после provider success / DB failure.
- [ ] Убрать race condition в provider polling: concurrency-safe claim/lease и атомарное завершение сессии.
- [ ] Уточнить refresh replay handling для двух одновременных refresh-запросов; гарантировать family revocation без lost update.
- [ ] Сделать revoke атомарным и поддержать revoke all sessions.
- [ ] Добавить logout-all и список/отзыв устройств.
- [ ] Добавить распределённый rate limiter и отдельные лимиты по IP, phone, account, provider cost.
- [ ] Ввести configurable cooldown, provider timeout budget и circuit breaker.
- [ ] Добавить cleanup job с retention policy.
- [ ] Добавить тесты race conditions, provider timeout, retries, DB outage, malformed provider payloads.
- [ ] Проверить JWT key rotation/key ID и процедуру emergency rotation.
- [ ] Утвердить пользовательские согласия и юридические условия FlashCall.

## Этап 2. Account и Profile
- [x] GET текущего профиля.
- [x] PUT профиля с optimistic concurrency (stale write → 409).
- [x] Уникальный display name без учёта регистра через DB unique index и миграцию.
- [ ] Привязка/подтверждение email.
- [x] Смена телефона через отдельную verification purpose и подтверждение FlashCall.
- [ ] Деактивация/удаление аккаунта и политика удаления данных.
- [ ] Просмотр активных сессий/устройств и отзыв.
- [x] Тесты ownership/concurrency и конфликтов уникальности display name (PostgreSQL CI).\n- [ ] Тесты enumeration и полного lifecycle email/phone.

## Этап 3. Characters и Skins
- [x] Character CRUD и лимит 10 персонажей на аккаунт.
- [x] Единственный active character на аккаунт через PostgreSQL partial unique index.
- [x] Переключение active character в транзакции с DB uniqueness guard.
- [ ] PNG parser validation, 64x64/64x32, лимит байтов, decompression safeguards.
- [ ] Проверка допустимых форматов Minecraft skin и slim/classic model.
- [ ] SHA-256 deduplication.
- [ ] Object storage abstraction и private bucket.
- [ ] Signed upload/download URLs, malware/content validation policy.
- [ ] Версии/история скинов, удаление и orphan cleanup.
- [ ] Интеграционные тесты хранения и доступа.

## Этап 4. Economy
- [ ] Wallet и currency definitions.
- [ ] Append-only ledger; запрет UPDATE/DELETE операций ledger.
- [ ] Транзакционное изменение баланса только через application use cases.
- [ ] Idempotency keys и уникальные ограничения.
- [ ] Защита от отрицательного баланса и double spend.
- [ ] Корректировки с reason и actor audit.
- [ ] Reconciliation jobs и invariant tests.
- [ ] Тесты параллельных списаний/начислений.

## Этап 5. Shop и Entitlements
- [ ] Каталог, категории, цены и валюты.
- [ ] Серверная проверка цены/наличия/права.
- [ ] Purchase lifecycle и идемпотентность.
- [ ] Entitlement grants/revocation/expiry.
- [ ] История покупок, отмены и возвраты.
- [ ] Синхронизация привилегий с игровыми серверами.
- [ ] Тесты гонок, повторов и частичных отказов.

## Этап 6. Promo Codes и Battle Pass
- [ ] Промокоды, лимиты, сроки, аудит.
- [ ] Атомарное погашение и защита от повторного использования.
- [ ] Seasons, XP, levels, reward tracks.
- [ ] Бесплатная и premium ветки.
- [ ] Задания и проверяемые источники XP.
- [ ] Claim rewards с идемпотентностью.
- [ ] Закрытие сезона и архивирование.
- [ ] Тесты границ сезона и конкурентного claim.

## Этап 7. News и Notifications
- [ ] Новости, категории, публикация по расписанию.
- [ ] Медиа и безопасная обработка изображений.
- [ ] Read/unread state.
- [ ] In-app notifications и пользовательские настройки.
- [ ] Outbox delivery и retry/dead-letter policy.
- [ ] Тесты доставки и повторной обработки.

## Этап 8. Game server integration
- [ ] Сервисная идентичность серверов и ротация credentials.
- [ ] Подписанные запросы / mTLS и replay protection.
- [ ] Реальные online/ping/status telemetry.
- [ ] Heartbeat TTL и stale state.
- [ ] Server-side entitlement sync.
- [ ] Audit и мониторинг.
- [ ] Никаких demo/fake значений в production.

## Этап 9. Launcher delivery
- [ ] Versioned manifest и rollout channels.
- [ ] SHA-256/подпись артефактов.
- [ ] Object storage/CDN.
- [ ] Resume/retry downloads.
- [ ] Release signing и key rotation.
- [ ] Compatibility matrix и rollback.
- [ ] Status endpoint.

## Этап 10. Admin API
- [ ] Отдельная административная идентичность.
- [ ] RBAC и deny-by-default.
- [ ] MFA и step-up authentication.
- [ ] Аудит всех привилегированных действий.
- [ ] User/account moderation.
- [ ] Economy/shop/promo/Battle Pass/news management.
- [ ] Ограничение доступа к секретам и PII.
- [ ] Break-glass procedure.

## Этап 11. Production readiness
- [ ] Threat model и security review.
- [ ] Load/soak tests и capacity planning под VPS 1.8 GiB RAM.
- [ ] Distributed rate limiting и abuse monitoring.
- [ ] Secrets provisioning/rotation.
- [ ] Reverse proxy, HTTPS, firewall.
- [ ] Backup encryption, retention и restore drill.
- [ ] Monitoring, alerts, dashboards, structured logs.
- [ ] Database migration/rollback playbook.
- [ ] Deployment automation и health-gated rollout.
- [ ] Incident response и operational runbooks.
- [ ] Отдельное разрешение пользователя на production deployment.

## Этап 12. Launcher integration
- [ ] Полный API contract freeze.
- [ ] Client auth/session handling.
- [ ] Profile, characters, skins.
- [ ] Wallet, shop, purchases.
- [ ] News, notifications.
- [ ] Update delivery.
- [ ] Safe local data migration.
- [ ] E2E tests и release acceptance.

## Текущая очередь

1. Закрыть критические auth race/idempotency/revocation проблемы.
2. Завершить Identity security tests.
3. Реализовать Account/Profile API.
4. Реализовать Characters/Skins.
5. Продолжить по этапам 4–12.

Production deployment и применение миграций на рабочем VPS не выполнять без отдельного согласования.
