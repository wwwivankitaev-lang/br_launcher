# Bloodrusher Backend — целевая архитектура

Статус: архитектурная спецификация и начало реализации. Не означает, что функции уже реализованы или развёрнуты.

## Принципы

1. Backend — самостоятельный продуктовый сервис. Launcher, будущий сайт и административный интерфейс являются клиентами одного versioned API.
2. Сначала завершаются серверные контракты, доменная логика, persistence, миграции и тесты. Клиентская интеграция начинается после стабилизации API.
3. PostgreSQL остаётся приватным; наружу публикуется только HTTPS reverse proxy.
4. Никакие цены, права, баланс, результаты покупок или владение ресурсами не принимаются на доверии от клиента.
5. Все денежные/игровые операции идемпотентны и атомарны. Баланс изменяется через неизменяемый ledger, а не прямой редактируемый счётчик.
6. Внешние провайдеры изолированы интерфейсами. Секреты хранятся только в runtime secret storage.
7. Offline-first данные лаунчера не удаляются до успешной миграции и подтверждённой синхронизации.
8. Система проектируется для ограниченного VPS: минимальное число процессов, bounded concurrency, ограниченные очереди и разумные таймауты.

## Структура решения

- Bloodrusher.Api — HTTP composition root, маршруты, middleware и auth policies.
- Bloodrusher.Application — сценарии использования, команды/запросы, DTO и интерфейсы портов.
- Bloodrusher.Domain — сущности, value objects, инварианты и доменные события.
- Bloodrusher.Infrastructure — EF Core/PostgreSQL, внешние API, файловое хранилище, криптография и реализация портов.
- Bloodrusher.Tests.Unit — unit tests.
- Bloodrusher.Tests.Integration — PostgreSQL/API integration tests.

Не создавать искусственные слои без реальной ответственности. Сначала вертикальные сценарии, затем расширение модулей.

## Функциональные модули

### Identity & Accounts
- Account ID — UUID.
- Телефон в нормализованном E.164; email — nullable и отдельно подтверждаемый атрибут.
- Идентификаторы входа отделены от профиля, чтобы в будущем добавить email login или внешний identity provider без смены Account ID.
- Уникальность нормализованных подтверждённых контактов обеспечивается БД.
- Access token короткоживущий; refresh token — случайный opaque secret, в БД только хеш, ротация при каждом refresh, reuse detection и отзыв семейства.
- Пароли не вводятся, пока не утверждён password-based login; нельзя хранить обратимо секреты пользователя.

### Phone verification / FlashCall
- Провайдер вызывается только с backend.
- Сначала создать локальную verification session с собственным UUID, owner/purpose/phone/status/expiry/attempt metadata, затем сохранить provider ID после успешного вызова.
- Клиенту никогда не отдавать provider token или provider verification ID.
- Status endpoint принимает только наш session ID и проверяет владельца/назначение.
- Статусы провайдера маппятся в собственные enum.
- Polling выполняется по запросу клиента с серверным throttling и дедлайном; никакого бесконечного фонового polling.
- Лимиты на account, IP, номер телефона и окно времени; cooldown; защита от enumeration.
- В FlashCall сейчас нет webhook; результат запрашивается GET /status.
- Провайдер поддерживает российские номера; это ограничение явно показывается в UX.
- Не логировать token, query URL, полный номер или provider response body.

### Profiles & Characters
- Character принадлежит account; проверка ownership на каждом запросе.
- Stable UUID и concurrency version.
- Skin: PNG, валидные размеры/тип, лимит байтов, декодирование и повторная проверка содержимого, SHA-256 dedup.
- Файлы вне PostgreSQL; метаданные/ownership/hash в БД.
- Синхронизация с локальным лаунчером — после API стабилизации, с версионированием и явным разрешением конфликтов.

### Economy
- Ledger append-only: immutable transaction records.
- Wallet balance — вычисляемая/транзакционно обновляемая проекция, сверяемая с ledger.
- Idempotency key обязателен для операций с побочными эффектами.
- Покупка: единая DB transaction, проверка цены/наличия/права, списание и выдача entitlement атомарно.
- Никаких клиентских сумм и клиентского подтверждения платежа.
- Админские ручные начисления/списания — reason, actor, audit trail.

### Shop, entitlements, seasons
- Каталог отделён от факта владения.
- Покупка выдаёт entitlement, не просто меняет UI.
- Battle Pass сезонный; XP/nаграды с защитой от повторного получения.
- Промокоды имеют ограничения по сроку, числу активаций, аккаунту и типу награды; активация атомарна.

### News, notifications, launcher delivery
- Публикации с draft/published state, расписанием и категориями.
- Версионированный launcher manifest; только доверенные HTTPS download URLs и SHA-256.
- Обязательное обновление задаётся сервером, но клиент проверяет подпись/хеш артефакта.
- Уведомления имеют прочитано/непрочитано и дедупликацию.

### Game server telemetry
- Никаких fake online/ping в production endpoints.
- Источник телеметрии — отдельный адаптер к реальному серверному источнику; если данных нет, состояние unknown.
- Игровые серверы и Minecraft runtime не меняются в рамках создания backend без отдельного согласования.

### Administration & audit
- Админские права — отдельные роли/permissions, deny-by-default.
- MFA для администраторов до публичного запуска панели.
- Audit log для изменения пользователей, ролей, экономики, товаров, промокодов и публикаций.
- Не публиковать незащищённую admin surface.

## API conventions

- Prefix /api/v1.
- JSON camelCase, UTC timestamps ISO 8601.
- Ошибки в application/problem+json, стабильный machine-readable error code.
- Pagination cursor-based для растущих коллекций.
- Idempotency-Key для критических команд.
- Request correlation ID, structured logs с редактированием PII.
- Health: liveness отдельно от readiness; readiness проверяет обязательные зависимости.
- Rate limits на границе и в сценариях, а не только на UI.

## Данные и инфраструктура

- PostgreSQL 16 существующего Docker volume сохраняется.
- Схема создаётся EF Core migrations; не применять автоматический EnsureCreated в production.
- Секреты: runtime env/secret files с минимальными правами; никакого секретного значения в Git/CI output/command line.
- Skin storage — отдельный persistent volume и лимиты; резервное копирование БД и файлов согласовано по retention.
- Docker Compose с healthcheck, restart policy, resource limits и внутренней сетью.
- Caddy как HTTPS reverse proxy после проверки DNS и входящих 80/443.
- Не разворачивать до готовности CI, миграций, резервного копирования и smoke tests.

## Этапы поставки

1. Стабильная структура решения, CI, конфигурация, health и DB connectivity.
2. Identity, FlashCall session workflow, refresh sessions, abuse protection.
3. Profiles, characters, skin storage.
4. Economy ledger, wallet, entitlements, shop.
5. Promo codes, seasons/Battle Pass.
6. News, notifications, launcher manifest.
7. Game telemetry adapter.
8. Admin application services, roles, audit.
9. Security review, load/abuse tests, backup/restore drill.
10. Production deploy, HTTPS smoke tests, monitoring.
11. Только после этого — интеграция Launcher и миграция локальных данных.

## Definition of Done

Модуль считается завершённым только когда есть:
- миграции и ограничения БД;
- unit и integration tests;
- авторизация/ownership/permissions;
- валидация входных данных и rate limiting;
- идемпотентность там, где есть side effects;
- structured logging без секретов/лишних PII;
- API contract и примеры;
- проверка сборки в CI;
- документация operational/backup/recovery;
- проверка ошибок и повторных запросов.

## Явные исключения

На этом этапе не менять launcher UI, не публиковать публичный API на VPS, не менять PostgreSQL volume/compose production, не трогать Minecraft/Bisquit Server. Интеграция клиента начинается после стабилизации всего backend API.
