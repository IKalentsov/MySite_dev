# 01 — Устранить находки полного код-ревью

Type: task
Status: resolved

## Как работать с этой задачей

**Правила работы с проектом — `.dsh/AGENT-TASKS.md`.** Прочитай его первым, до первой правки: там команды, ветки, среда и критерий готовности. Ниже — только специфика этой задачи.

- Ветка: `feature/code-review-remediation` от свежего `develop`; push ветки и PR в `develop` — работа исполнителя, слияние — владельца.
- Загрузи скиллы до начала работы: `csharp-expert` для маршрутизации, затем профильные `analyzing-dotnet-performance`, `optimizing-ef-core-queries`, `dotnet-webapi`, `vercel-react-best-practices`, `better-accessibility` и `run-tests` перед запуском .NET-тестов.
- Границы: только восемь пунктов ниже. Не добавлять админку, аутентификацию, деплой, новые продукты и не переписывать тексты владельца. Если по ходу найдено что-то ещё — записать в отчёт, не расширять дифф.

**Условие остановки:** все восемь пунктов закрыты исправлениями с регрессионными тестами, относящиеся к ним документы и генерируемые артефакты обновлены, все применимые гейты зелёные, ветка запушена и PR в `develop` открыт.

## Что установлено на входе

Ревью проведено 2026-12-15; его дерево совпадает с `develop` на `22f125c`. Тогда `dotnet build MySite.slnx -m:1` прошёл без предупреждений и ошибок; 22 юнит-теста и 16 архитектурных тестов зелёные; frontend прошёл `pnpm lint`, `pnpm typecheck` и 19 Vitest-тестов. Пять интеграционных тестов не запустились из-за недоступного Docker-демона — это ограничение среды ревью, а не известный дефект; исполнитель обязан прогнать их с работающим Docker. Исходники ревью не менялись.

## Что исправить

### 1. Seed: падение на `null` и неполная валидация

**Где:** `backend/src/MySite.Application/Content/Seeding/ContentSeedValidator.cs:59–65`, `SiteContentFile.cs`, `backend/src/MySite.Web/Seeding/SeedCommand.cs`, `backend/content/README.md:52–64`.

**Сейчас:** JSON с `profile.translations.ru: null` воспроизводимо даёт необработанный `NullReferenceException` при `kvp.Value.Headline`, а не ошибку входных данных. Такие же `null` возможны для элемента `projects`, значения перевода проекта и элемента `stack`. Валидатор проверяет только непустоту, хотя README задаёт пределы: `headline` и `title` — 200 символов, `link` — 500, `summary` — 500, элемент `stack` — 100. Слишком длинное значение проходит валидацию и падает уже на записи в БД. `link` не проверяется на схему, хотя фронтенд подставляет его в `href`.

**Нужно:**
- Сделать валидацию устойчивой к `null` во вложенных объектах и коллекциях: возвращать `SeedContentStatus.Invalid` с понятными ошибками и код выхода `1`, не бросая необработанных исключений.
- Проверять объявленные пределы длины и требовать для `link` абсолютный URI со схемой `http` или `https`; отклонять неподходящее значение до записи в БД.
- Сохранить контракт кодов выхода: `1` — неверный вход, `2` — ошибка БД. Учесть, что EF оборачивает ошибки записи в `DbUpdateException`, который текущий `catch (DbException)` в `SeedCommand` не поймает.
- Добавить регрессии: `profile.translations.ru = null`, `projects[0] = null`, `projects[0].translations.ru = null`, `null` в `stack`, значения длиной ровно в предел и на один символ больше, недопустимая схема ссылки. Для невалидного входа writer не вызывается.

### 2. `SortOrder` не участвует в публичном порядке

**Где:** `backend/src/MySite.Infrastructure.Postgres/Persistence/Repositories/ContentRepository.cs:34–50`, `backend/src/MySite.Application/Content/ProjectCursor.cs`, `backend/src/MySite.Domain/Content/Project.cs:68–79`, `backend/content/README.md:61`.

**Сейчас:** поле описано как позиция проекта внутри года; в контенте значения `1, 2, 3`, а стек сортируется по позиции по возрастанию. Публичный запрос сортирует только по `Year DESC, Id DESC`, поэтому `SortOrder` ни на что не влияет.

**Нужно:** привести поведение к контракту: внутри года выводить проекты по `SortOrder` по возрастанию (меньшее значение — раньше), год — по убыванию. Добавить стабильный tie-breaker `Id`, чтобы порядок был однозначным и при одинаковом `SortOrder`. Курсор и фильтр продолжения должны учитывать все ключи сортировки, а не только `Year` и `Id`; формат курсора можно поменять, но описание в DTO, тесты и сгенерированный OpenAPI обязаны ему соответствовать. Если исполнитель считает, что поле нужно удалить, это отдельное решение владельца, не самовольное изменение контракта.

**Проверка:** тесты на порядок проектов разных и одного года, одинаковый `SortOrder`, продолжение со страницы с тем же годом и смена года; отсутствие пропусков и дублей при обходе.

### 3. Пагинация считается до фильтрации переводов; лишняя загрузка данных

**Где:** `backend/src/MySite.Application/Content/ContentService.cs:50–71`, `ContentRepository.cs:25–53`.

**Сейчас:** репозиторий читает `pageSize + 1` строк и подтягивает все переводы и весь стек, затем сервис скрывает проекты без перевода. Если скрытая строка попала на страницу, она короче `pageSize`, возможна пустая страница с `hasMore: true`; показанных элементов может быть меньше, чем обещает контракт. Два коллекционных `Include` к тому же дают декартово произведение строк и загружают переводы, которые не будут показаны.

**Нужно:** определить страницу по тому, что реально можно показать: выбор перевода с fallback на `ru`, фильтрация и упорядочивание по пункту 2 должны происходить в SQL до `Take`. `nextCursor` и `hasMore` должны описывать страницу отображаемых проектов; обход всех страниц обязан вернуть каждый подходящий проект ровно один раз и завершиться. Предпочтительный путь — проекция сразу в `ProjectResponse` с нужным переводом и упорядоченным стеком, без загрузки ненужных переводов и без двух коллекционных `Include`. Если структура остаётся сущностной, устранить размножение строк иначе и обосновать это в PR.

**Проверка:** скрытый проект в начале, середине и конце выборки; все строки скрыты; полная страница; переход по курсору через скрытые строки; смешанные `ru`/`en`/fallback; проект без обоих переводов не попадает в выдачу.

### 4. Frontend молча показывает только первые 20 проектов

**Где:** `frontend/apps/web/src/_pages/home/api/get-home-content.ts:14–17`, `frontend/packages/api-client/src/index.ts`.

**Сейчас:** страница берёт только `projects.items` из `GET /api/v1/home`, не передаёт `pageSize` и игнорирует `nextCursor`/`hasMore`. При более чем 20 опубликованных проектах остальные не видны без ошибки в интерфейсе.

**Нужно:** убрать молчаливое обрезание. Для текущего одностраничного интерфейса предпочтительно, чтобы серверный слой данных обходил страницы по курсору до исчерпания и отдавал представлению полный список. Альтернатива — явный элемент продолжения («показать ещё»), но это уже изменение интерфейса и его состояний; выбрать один вариант и закрепить тестом. Не заменять обход увеличением `pageSize` до 100: это всё равно обрежет список. Запросы к API остаются на серверной стороне и в допустимой FSD-границе.

**Проверка:** клиентский тест с ответом из нескольких страниц (например, 20 + 1 и 20 + 20 + 1), проверка продолжения по курсору и отсутствия дублей; при выборе UI-варианта — тест взаимодействия. E2E с данными должны проверять, что проекты за пределами первой страницы видны.

### 5. Индексы не поддерживают итоговый запрос проектов

**Где:** `backend/src/MySite.Infrastructure.Postgres/Persistence/Configurations/ProjectConfiguration.cs:33–35`, миграция `20261006231005_ContentSchema.cs:124–132`.

**Сейчас:** в БД есть отдельные индексы по `is_published` и `sort_order`, а запрос фильтрует по `is_published` и сортирует по `year`, `sort_order`, `id` (после пункта 2). Подходящего индекса под фильтр и итоговый `ORDER BY` нет.

**Нужно:** после фиксации порядка добавить в модель и сгенерированную миграцию составной индекс под фактический запрос: `is_published` первым, затем ключи сортировки с нужными направлениями и стабильным `Id`. Не править миграцию или снапшот руками: создать миграцию командой, накатить её на локальную БД и убедиться, что pending-миграций нет. Проверить `EXPLAIN` на представительном наборе данных; если индекс фактически не используется или существующие одиночные индексы стали лишними, зафиксировать это в отчёте и не оставлять дубли без причины. Не заявлять ускорение без замера.

### 6. CI может пропустить устаревшие TypeScript-типы после изменения API

**Где:** `.github/workflows/frontend.yml:3–13`, `.github/workflows/backend.yml:44–58`, описание проверок в `WORKFLOW.md`.

**Сейчас:** frontend-workflow запускается на изменение только `frontend/**` и файла workflow. Backend проверяет актуальность закоммиченного `backend/docs/openapi.json`, но не генерирует по нему TypeScript-типы. Если PR меняет только backend и обновляет OpenAPI, а сгенерированные типы клиента отстают, frontend-workflow не запускается и расхождение проходит зелёным.

**Нужно:** сделать так, чтобы PR с изменённым `backend/docs/openapi.json` обязательно проходил проверку генерации и `git diff --exit-code` для `frontend/packages/api-client`. Минимальный вариант — добавить схему в `paths` нужных событий frontend-workflow; другой допустимый вариант — выполнять эту проверку в backend-workflow. Не ослаблять существующие проверки актуальности схемы и типов.

**Проверка:** сценарий «изменён только OpenAPI, типы не перегенерированы» должен приводить к падению соответствующего CI-job; при синхронном изменении обоих артефактов проверка зелёная.

### 7. Нет тестов на HTTP-контур и основной путь данных; data-path E2E пропускается в CI

**Где:** `backend/tests`, `frontend/apps/web/e2e/page.spec.ts`, `.github/workflows/frontend.yml`, `WORKFLOW.md`.

**Сейчас:** 22 юнит-теста и 16 архитектурных проверяют домен, seed-пайплайн и зависимости, но нет тестов на `ContentController`, `ContentService` и `ContentRepository`. Интеграционные тесты покрывают только seed. Единственный data-path E2E в CI пропускается, потому что job не поднимает API и БД.

**Нужно:**
- Добавить тесты слоя чтения на уровне, который ловит ошибки контракта: HTTP-тесты либо тесты контроллера плюс интеграционные тесты репозитория на настоящем PostgreSQL. Покрыть локаль и её fallback, неверные локаль и курсор (400), `pageSize`: значение по умолчанию, максимум и превышение максимума, граничные значения; корректный порядок, пагинацию со скрытыми строками и пустую выдачу. Ожидаемое поведение для отрицательного `pageSize` должно быть явно закреплено и согласовано с документацией контроллера, а не случайно следовать из реализации.
- Сделать реальный путь «Next.js → API → PostgreSQL» обязательным в CI: job должен поднять инфраструктуру, выполнить миграции и seed, запустить приложение и прогнать data-path E2E без skip. Для локального запуска сохранить документированный способ; можно управлять skip явной переменной среды, а не только `CI`.

Регрессионные тесты из пунктов 1–6 входят в этот объём; не дублировать их отдельным набором ради числа.

### 8. Невалидируемый `X-Correlation-Id` из запроса попадает в ответ и лог

**Где:** `backend/src/MySite.Web/Middleware/CorrelationIdMiddleware.cs:33–52`.

**Сейчас:** любое непустое входящее значение заголовка (включая слишком длинное, с нежелательными символами или несколько значений) без проверки становится идентификатором ответа и полем области логирования. Это загрязняет трассировку и даёт усиление логов; текущий контур только читает публичные данные, поэтому приоритет низкий, но правило нужно закрепить.

**Нужно:** принимать только значение ожидаемого ограниченного формата, например 1–64 символа из безопасного набора или GUID; иначе генерировать собственное. Одно и то же очищенное значение должно попадать в ответ и scope лога. Не логировать отвергнутое сырое значение. Тесты: корректный id сохраняется; пустой, длинный, с переводом строки/управляющими или недопустимыми символами и множественный заголовок заменяются на сгенерированный; заголовок ответа присутствует всегда.

## Общая приёмка

- Все восемь пунктов исправлены либо имеют явно обоснованный `reject` по дисциплине `.dsh/AGENT-TASKS.md` §12; молчаливый `defer` не допускается.
- Для backend: чистая сборка `dotnet build MySite.slnx -m:1`, зелёные все три тестовых проекта на работающем Docker. Если Docker недоступен, нельзя называть интеграционную часть проверенной — зафиксировать точную ошибку среды.
- Для frontend: `pnpm lint`, `pnpm typecheck`, `pnpm build`, `pnpm test` и Playwright с поднятым стеком; data-path E2E в CI больше не пропускается.
- Если контракт API изменился, сгенерированные `backend/docs/openapi.json` и `frontend/packages/api-client/src/generated/openapi.d.ts` обновлены командами и проходят проверки расхождения. Миграция для индекса сгенерирована, применена локально, `(Pending)` отсутствует.
- Документы отражают результат: закрытые пункты убраны из `ARCHITECTURE.md` § Known problems; правила и примеры seed обновлены, если меняется контракт; добавленные правила не дублируются. `WORKFLOW.md` и `docs/standards/*` исполнитель не редактирует — нужное изменение описать в отчёте для планера.
- Ветка запушена, PR открыт в `develop`; в отчёте — ветка, коммиты, файлы, дословные результаты гейтов и всё, что осталось за пределами задачи.

## Answer

Ветка: `feature/code-review-remediation`. PR: https://github.com/IKalentsov/MySite_dev/pull/28 (base `develop`).

Коммиты от `fef8dfe`: `8ea1b51` (валидация seed и correlation id), `63c68b8` (порядок, пагинация, индекс, фронтенд, CI и документы), `797e512` (ужесточение курсора, перенос тестов по уровням, авто-сид E2E-фикстуры); коммит с этим Answer — закрывающий в ветке.

### Что сделано

1. **Seed.** `ContentSeedValidator` больше не бросает NRE на `null` в переводе профиля, элементе `projects`, переводе проекта и элементе `stack` — это `SeedContentStatus.Invalid` с ошибками; проверяются объявленные лимиты (200/200/500/500/100) и абсолютный URI только со схемой `http`/`https`. `SeedCommand` ловит и `DbUpdateException` → код 2, сохраняя 1 для невалидного входа и 2 для `DbException`. Регрессии на все перечисленные случаи, границы «ровно в лимит / на 1 больше» и «writer не вызван» — в `SeedContentServiceTests`; коды выхода — в `SeedCommandTests`.
2. **Порядок и курсор.** Публичный порядок: `year DESC, sort_order ASC, id ASC`; курсор `{year}:{sortOrder}:{id}` несёт все ключи, фильтр продолжения учитывает их все. `ProjectCursor`, DTO-описания, XML-комментарии контроллера, `Content.http`, `backend/docs/openapi.json` и сгенерированные TypeScript-типы обновлены. Тесты: `ProjectCursorTests`, порядок/ties/смена года в `ContentRepositoryTests` и `ContentPaginationTests`.
3. **Пагинация до фильтрации.** Репозиторий фильтрует проекты, у которых есть перевод в запрошенной локали или в `ru`, сортирует и применяет keyset в SQL до `Take(pageSize + 1)`, затем проекцией в SQL получает только выбранный перевод (requested → `ru`) и упорядоченный стек; коллекционных `Include` больше нет. `nextCursor`/`hasMore` описывают показанные проекты. Проверены скрытые строки в начале, середине и конце, полная страница, пустая выдача, все скрытые строки, fallback и проект без обоих переводов.
4. **Frontend.** `getHomeContent` обходит все страницы по `nextCursor` до `hasMore === false` (с защитой от отсутствующего/повторяющегося курсора), поэтому представление получает полный список. Vitest: 20 + 1 и 20 + 20 + 1, курсоры, отсутствие дублей. E2E с 22 проектами (19 из фикстуры `e2e/fixtures/many-projects.json`) видит проекты за пределами первой страницы; фикстуру автоматически сеет `e2e/global-setup.ts`, поэтому локальный документированный запуск не требует нового ручного шага.
5. **Индекс.** В `ProjectConfiguration` один композитный индекс `(is_published, year DESC, sort_order, id)`; миграция `20261214225301_ProjectPublicOrderIndex` сгенерирована командой, накатана локально, `(Pending)` нет. Прежние одиночные `ix_projects_is_published` и `ix_projects_sort_order` удалены как избыточные. EXPLAIN (ANALYZE, BUFFERS) на 50 000 проектах (45 128 ru-переводов, 24 945 en, 40 615 видимых в ru): `Index Scan using ix_projects_is_published_year_sort_order_id on projects p ... Index Cond: (is_published = true)`, внутренний `Limit` без отдельной сортировки; время выполнения 0,987 мс. Временная БД после замера удалена, локальная `MySite` не пострадала. В `pg_indexes` для `projects` остались только `pk_projects` и новый композитный индекс.
6. **CI.** `frontend.yml` дополнительно запускается на `backend/docs/openapi.json`; проверки генерации и `git diff --exit-code` не ослаблены. Job поднимает PostgreSQL 18.6, ставит .NET, накатывает миграции, сеет `site-content.json` и фикстуру, запускает API на 5054 и прогоняет Playwright data-path без skip; `E2E_SKIP_DATA_PATH=1` — явный локальный opt-out. Проверка расхождения: после изменения только OpenAPI `git diff --exit-code -- frontend/packages/api-client` вернул 1; после синхронной генерации — 0.
7. **Тесты чтения.** Добавлены `ContentServiceTests`, `ContentControllerTests` (400 на неверную локаль/курсор/неположительный `pageSize`, default 20, границы 1/100, превышение max → cap 100, 200 с пустой выдачей), `ContentRepositoryTests` и `ContentPaginationTests` на настоящем PostgreSQL. Отрицательный и нулевой `pageSize` явно закреплены как 400 и описаны в XML-комментариях контроллера, OpenAPI и `ARCHITECTURE.md`.
8. **Correlation id.** Принимается только одно значение длиной 1–64 из `[A-Za-z0-9._-]`, иначе генерируется GUID; очищенное значение одно и то же в заголовке ответа и scope лога, отвергнутое сырое значение не логируется. Тесты на корректный id, 64/65, пустой, управляющие/недопустимые символы, несколько заголовков, отсутствие заголовка и исключение в pipeline.

Внутреннее code-review (2 параллельных ревьюера): исправлены найденные ими пустой сегмент курсора (`2024:7:<guid>:` теперь 400), размещение unit-тестов контроллера/middleware в Integration-проекте (перенесены в UnitTests), лишний неиспользуемый `pageSize` в клиентском `GetHomeOptions`. Стилистические дубли хелперов тестов и подзапроса Title/Summary оценены как непринципиальные; функциональных замечаний не осталось.

### Дословные результаты гейтов

```text
cd backend; dotnet build MySite.slnx -m:1
Сборка успешно завершена.
    Предупреждений: 0
    Ошибок: 0
```

```text
cd backend; dotnet test MySite.slnx
PASSED  MySite.IntegrationTests.dll
PASSED  MySite.UnitTests.dll
PASSED  MySite.ArchitectureTests.dll
Сводка тестового запуска: Пройден!
  итог: 139
  сбой: 0
  успешно: 139
  пропущено: 0
DOTNET_TEST_EXIT=0
```

Прямой запуск `MySite.UnitTests.dll` после переноса тестов: `Total: 107, Errors: 0, Failed: 0, Skipped: 0`. В solution 139 тестов: 107 unit + 16 architecture + 16 integration (реальный PostgreSQL через Testcontainers).

```text
cd frontend; pnpm lint        → LINT=0
cd frontend; pnpm typecheck   → TYPECHECK=0
cd frontend; pnpm build       → BUILD_EXIT=0
cd frontend; pnpm test
Test Files  6 passed (6)
Tests  24 passed (24)
Running 10 tests using 6 workers
10 passed (5.9s)
PNPM_TEST_EXIT=0
```

```text
dotnet ef database update -p src/MySite.Infrastructure.Postgres -s src/MySite.Web
Applying migration '20261214225301_ProjectPublicOrderIndex'.
CREATE INDEX ix_projects_is_published_year_sort_order_id ON projects (is_published, year DESC, sort_order, id);
Done.

dotnet ef migrations list -p src/MySite.Infrastructure.Postgres -s src/MySite.Web
20261006231005_ContentSchema
20261214225301_ProjectPublicOrderIndex
(Pending отсутствует)
```

```text
docker compose ps
mysite_postgres   postgres:18.6-alpine   ...   Up 23 minutes   0.0.0.0:5433->5432/tcp
docker compose exec -T postgres pg_isready -U postgres -d MySite
/var/run/postgresql:5432 - accepting connections
```

### Файлы

Изменены: `.github/workflows/frontend.yml`, `.scratch/code-review-remediation/issues/01-code-review-remediation.md`, `ARCHITECTURE.md`, `backend/content/README.md`, `backend/docs/openapi.json`, `backend/src/MySite.Application/Content/ContentService.cs`, `backend/src/MySite.Application/Content/IContentRepository.cs`, `backend/src/MySite.Application/Content/ProjectCursor.cs`, `backend/src/MySite.Application/Content/Seeding/ContentSeedValidator.cs`, `backend/src/MySite.Infrastructure.Postgres/Migrations/MySiteDbContextModelSnapshot.cs`, `backend/src/MySite.Infrastructure.Postgres/Persistence/Configurations/ProjectConfiguration.cs`, `backend/src/MySite.Infrastructure.Postgres/Persistence/Repositories/ContentRepository.cs`, `backend/src/MySite.Web/Content.http`, `backend/src/MySite.Web/Controllers/ContentController.cs`, `backend/src/MySite.Web/Middleware/CorrelationIdMiddleware.cs`, `backend/src/MySite.Web/Seeding/SeedCommand.cs`, `backend/tests/MySite.UnitTests/Content/Seeding/SeedContentServiceTests.cs`, `backend/tests/MySite.UnitTests/MySite.UnitTests.csproj`, `docs/product.md`, `frontend/apps/web/e2e/fixtures/README.md`, `frontend/apps/web/e2e/page.spec.ts`, `frontend/apps/web/playwright.config.ts`, `frontend/apps/web/src/_pages/home/api/get-home-content.ts`, `frontend/packages/api-client/src/generated/openapi.d.ts`, `frontend/packages/api-client/src/index.ts`.

Созданы: `backend/src/MySite.Application/Content/ProjectListItem.cs`, `backend/src/MySite.Infrastructure.Postgres/Migrations/20261214225301_ProjectPublicOrderIndex.cs`, `backend/src/MySite.Infrastructure.Postgres/Migrations/20261214225301_ProjectPublicOrderIndex.Designer.cs`, `backend/tests/MySite.IntegrationTests/ContentPaginationTests.cs`, `backend/tests/MySite.IntegrationTests/ContentRepositoryTests.cs`, `backend/tests/MySite.IntegrationTests/ContentTestData.cs`, `backend/tests/MySite.UnitTests/Content/ContentServiceTests.cs`, `backend/tests/MySite.UnitTests/Content/ProjectCursorTests.cs`, `backend/tests/MySite.UnitTests/Web/ContentControllerTests.cs`, `backend/tests/MySite.UnitTests/Web/Middleware/CorrelationIdMiddlewareTests.cs`, `backend/tests/MySite.UnitTests/Web/Seeding/SeedCommandTests.cs`, `frontend/apps/web/e2e/fixtures/many-projects.json`, `frontend/apps/web/e2e/global-setup.ts`, `frontend/apps/web/src/_pages/home/api/get-home-content.test.ts`.

Перенесены (не удалены по смыслу): `backend/tests/MySite.IntegrationTests/ContentControllerTests.cs` → `backend/tests/MySite.UnitTests/Web/ContentControllerTests.cs`; `backend/tests/MySite.IntegrationTests/CorrelationIdMiddlewareTests.cs` → `backend/tests/MySite.UnitTests/Web/Middleware/CorrelationIdMiddlewareTests.cs`.

### Что осталось за рамками / для планировщика

- `WORKFLOW.md` не редактировался (правило §10). Нужно обновить: строки 156, 171–174, 210–214 всё ещё говорят, что data-path specs пропускаются в CI и у job нет БД/API — теперь CI поднимает PostgreSQL, миграции, оба seed (плюс Playwright global-setup сеет фикстуру), API на 5054 и запускает E2E; skip только явный `E2E_SKIP_DATA_PATH=1`. В списке проверок фронтенда также стоит отразить, что `frontend.yml` запускается на `backend/docs/openapi.json`. Локальный запуск из WORKFLOW остаётся рабочим без новых ручных шагов благодаря `global-setup.ts`.
- `docs/standards/facts.md` (строка Database) всё ещё говорит «the schema is one generated migration» — миграций теперь две (`ContentSchema`, `ProjectPublicOrderIndex`); это тоже правит планировщик. `ARCHITECTURE.md`, `backend/content/README.md` и `docs/product.md` обновлены.
- Изменение формата курсора — намеренное изменение контракта по тикету; старые курсоры `{year}:{id}` теперь дают 400. Других потребителей в репозитории нет. PR #28 не слит — слияние за владельцем.


