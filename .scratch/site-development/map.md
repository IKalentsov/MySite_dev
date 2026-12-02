# Карта: сайт MySite

Type: wayfinder:map
Status: open

## Destination

Сайт работает целиком локально, end-to-end: реальный контент на русском и английском лежит в
PostgreSQL, одна публичная страница на Next.js читает его через API и показывает, всё
поднимается командами из `WORKFLOW.md`, бэкенд покрыт тестами, фронтенд проходит свои гейты.

Публикация — домен, хостинг, деплой — вне этой карты: владелец отложил её отдельным решением
(«пока что мы всё делаем локально»).

Назначение считается достигнутым, когда тикет 07 (тексты владельца) тоже закрыт: до него
страница показывает заглушки, а не реальный контент.

## Notes

**Этот effort несёт исполнение.** Отклонение от умолчания скилла `wayfinder` («планировать, а не
делать»): тикеты типа `task` здесь не только снимают блокировку с решения, но и делают работу —
иначе карта кончается пачкой решений без сайта. Тикеты `research` / `grilling` остаются
решениями.

**Скиллы, к которым обращаться в тикетах.**

- Бэкенд: `dotnet-webapi`, `tdd`, `karpathy-guidelines`, `optimizing-ef-core-queries`,
  `create-datadriven-aspnetcore`.
- Фронтенд: `vercel-react-best-practices`, `vercel-composition-patterns`, `better-accessibility`,
  `better-layout`, `better-typography`, `better-colors`, `better-ui`, `better-writing`,
  `web-design-guidelines`, `tdd`.
- Планирование и документы: `grilling`, `domain-modeling`, `research`, `architecture-drift-check`,
  `writing-guidelines`.

**Как задача выдаётся исполнителю.**

- Каждая задача — своя ветка от актуального локального **`develop`** (рабочая ветка проекта;
  `master` отстаёт и базой не служит), имя **`feature/<slug>`**, где
  `<slug>` — имя файла тикета без номера и расширения. Это правило записано и в `docs/standards/facts.md`,
  § Project facts, строка `Git protocol`, и в стоячем контракте `.dsh/AGENT-TASKS.md`, чтобы его не
  приходилось повторять вслух.
- Исполнитель сам делает `git fetch origin`, ветку от свежего `develop`, коммиты, push **своей**
  ветки и PR в `develop` (`gh pr create --base develop`). Слияние PR, force-push, push в
  `master`/`develop`, rebase/reset защищённых веток — только владелец. GitHub по SSH с этой машины
  доступен (ключ `~/.ssh/my_ssh`).
- Исполнитель загружает скиллы до начала работы: названные в файле задачи плюс те, что перечислены
  выше для его области. Механика — раздел «Skills» в `docs/standards/process.md`.
- Исполнитель не трогает `.scratch/`, кроме файла своего тикета; `map.md` правит только планер.
- **Стоячий контракт со всеми общими правилами — `.dsh/AGENT-TASKS.md`.** Каждый файл тикета
  начинается ссылкой на него; каталог `prompts/` убран, специифика задач живёт в самих файлах
  тикетов.

**Стоячие правила проекта.**

- **Стоячий контракт исполнителя — `.dsh/AGENT-TASKS.md`.** Там точные команды (сборка с `-m:1`,
  тесты из `backend/`, `docker compose up -d` + `pg_isready`, `dotnet ef migrations list` /
  `database update`), границы работы и критерий готовности. Исполнитель поднимает docker-контейнеры
  и накатывает миграции на **локальную** базу сам; владельцу остаются слияние PR, живая база,
  тексты сайта и деплой.
- **Критерий закрытия задачи — зелёные тесты и чистая сборка.** `dotnet build` — 0 предупреждений
  и 0 ошибок, `dotnet test MySite.slnx` — код 0 при ненулевом числе пройденных тестов. Состояние
  «тестов нет, `dotnet test` возвращает 8» осталось в истории: тикет 06 его закрыл.
- **Тесты исполнитель гоняет прямым запуском собранной сборки**
  (`dotnet tests\MySite.UnitTests\bin\Debug\net10.0\MySite.UnitTests.dll`): быстрее и даёт точные
  числа по каждому проекту. `dotnet test MySite.slnx` остаётся штатной командой владельца и CI.
- **У каждой задачи одно условие остановки** — проверяемый наблюдаемый результат, при котором
  исполнитель останавливается и не расширяет объём. Записано в шапке каждого тикета; найденное
  «заодно» идёт в отчёт, не в код.
- **Замечание ревью без решения не закрыто:** `fix` / `defer` / `reject`, дисциплина —
  `.dsh/AGENT-TASKS.md` § 12.
- **Отклонения от общих правил записываются** с датой, причиной, объёмом и условием возврата —
  раздел «Deviations from the general rules» в `WORKFLOW.md`.
- Билд чистый: `TreatWarningsAsErrors` + четыре анализатора. Анализатор не глушится — сначала
  чинится код, потом решение владельца с записью в реестр `WORKFLOW.md`.
- Версии пинуются точно и ровно в одном месте: `Directory.Packages.props` на бэкенде и
  **pnpm-каталог в `pnpm-workspace.yaml`** на фронтенде (тикет 17; правило в `CODING_STANDARDS.md`
  переписано).
- Решение, которое дорого откатить, удивляет без контекста и выбрано из реальных альтернатив,
  оформляется ADR в `docs/adr/`.
- Документы проекта ведутся на английском (`ARCHITECTURE.md`, ADR, `CONTEXT.md`), эта карта — на
  русском: она рабочий артефакт, не документация проекта.
- `.scratch/` не закрыт `.gitignore`, то есть карта уезжает в репозиторий. Так и задумано.
- **Раскладка артефактов: одна карта — одна папка.** Эта живёт в `.scratch/site-development/`
  (`map.md`, `issues/`, при необходимости `reports/` и `reviews/`). Следующая карта (админка —
  она записана в «Not yet specified») заводится **отдельной папкой** `.scratch/<slug>/`, а не
  подпапкой внутри этой: иначе `issues/` превратится в свалку из двух карт. Внутри карты
  отчёты и ревью, если появятся, лежат рядом с тикетами в `reports/` и `reviews/`.

## Decisions so far

<!-- индекс: одна строка на закрытый тикет. Открытые тикеты здесь не перечисляются — они лежат в issues/ -->

- [01 — Удалить identity-стек и перегенерировать миграцию](issues/01-remove-identity-stack.md):
  удалены 15 файлов и оба JWT-пакета, миграция перегенерирована (`20261006231005`, таблицы `users`
  больше нет), `IContentRepository` и `IAuditable` на месте; сборка 0/0, `.globalconfig` не
  тронут. Ветка `chore/remove-identity-stack`, коммит `9105f91`, не запушена.
- [02 — Записать удаление identity и привести документы в соответствие](issues/02-adr-and-glossary-after-identity-removal.md):
  новый ADR-0006 (identity-стек удалён целиком, ADR-0003 отменён, авторизация вернётся с первым
  write-сценарием админки), ADR-0001 и ADR-0003 помечены устаревшими по одной строке, починены
  `ARCHITECTURE.md`, `WORKFLOW.md`, `README.md`, `CONTEXT.md`, `docs/adr/0002`, `frontend/README.md`;
  тикет 05 поглощён. Ветка `docs/02-documents-truth-up`, коммиты `91570ed` и `b0cd124` (стоячий
  контракт и правки по проверке), не запушены. Проверено: критерий `git grep` выполнен, сборка 0/0.
- [09 — Стек фронтенда и точные версии](issues/09-frontend-stack-and-versions.md): пины `next`
  16.4.0, `react`/`react-dom` 19.3.0, **`typescript` 6.0.3** (не `latest` 7.0.2 —
  `typescript-eslint` держит `<6.1.0`), `tailwindcss` 4.3.3, `eslint` 10.12.0; `transpilePackages`
  не нужен; тёмная тема = `@custom-variant dark` + `next-themes` с `attribute="class"`.
  Доказательства: `docs/research/frontend-stack-versions.md`.
- [17 — Где пинуются версии](issues/17-where-versions-are-pinned.md): pnpm-каталог в
  `pnpm-workspace.yaml`, пакеты ссылаются `"catalog:"`; правило в `CODING_STANDARDS.md` переписано;
  версия pnpm — через `devEngines.packageManager`, пол по Node — через `engines`; ADR не нужен.
- [10 — Тест-контур и качество фронтенда](issues/10-frontend-quality-and-test-contour.md): раннер —
  **Vitest 5.0.3**, границы FSD — `eslint-plugin-boundaries` + `import/no-restricted-paths`, хуки —
  **lefthook**, ESLint 10 только flat config; `async` Server Components не тестируются ни одним
  раннером (вынесено в тикет 18), а «проверять типы только изменённых файлов» невыполнимо.
- [19 — Композиция DI по слоям](issues/19-composition-by-layer.md): `Program.cs` — только конвейер;
  `AddInfrastructure(IConfiguration)` владеет `AddDbContext`, naming convention и репозиторием;
  health checks разведены тегами `live`/`ready`; строка подключения читается из
  `ConnectionStrings:DefaultConnection` и останавливает старт, если пуста. Коммит `9d7c74a`.
- [05 — Починить устаревшие документы](issues/05-fix-stale-documents.md): закрыт **поглощением
  тикетом 02** — обе задачи правят один `ARCHITECTURE.md`, и делать это двумя заходами незачем.
- [03 — Публичный API одной страницы](issues/03-public-api-contract-for-one-page.md):
  `GET /api/v1/home` с `{ profile, projects }`, keyset-пагинация `(year DESC, id DESC)`, пустой
  профиль — `200` с `profile: null`; бизнес-логика в `ContentService`, контроллер — транспорт.
- [04 — Контент без админки](issues/04-content-loading-without-admin-panel.md): команда сидирования
  из версионированного `backend/content/site-content.json`, идемпотентная, одна транзакция
  ([ADR-0007](docs/adr/0007-content-seeding-through-a-command.md)).
- [06 — Архитектурные тесты, юнит и CI](issues/06-architecture-tests-unit-tests-ci.md):
  ArchUnitNET-правила с негативной фикстурой, юнит на локаль, интеграционные тесты через
  Testcontainers; `backend.yml`; 43 теста, `dotnet test` — код 0.
- [08 — Заглушки контента](issues/08-seed-placeholder-content.md): засеяны профиль и 4 проекта;
  Harness — намеренно без `en`, Keycloak_Learn — неопубликован; повторный прогон сходится.
- [12 — Маршруты публичной страницы](issues/12-public-route-shape.md): одна `/[lang]`, `/` → `308`
  на `/ru` без `Accept-Language`, динамический рендер, `alternates.languages`/`og:locale`,
  молчаливый fallback; переключатель — тикет 16.
- [13 — Компоненты и токены](issues/13-component-home-and-tokens.md): дизайн-система в
  `packages/ui` (только `src/index.ts` и `src/styles/globals.css`), FSD без слоя `app`, `pages` →
  `_pages`, токены и тёмная тема в CSS пакета.
- [14 — Скаффолд монорепы и гейты](issues/14-frontend-scaffold-and-gates.md): pnpm-монорепа,
  Next.js 16.4/React 19.3/TS 6.0.3/Tailwind 4.3.3, ESLint 10 + typed linting + границы FSD,
  lefthook, `frontend.yml`; `lint`/`typecheck`/`build` зелёные.
- [18 — Граница данных](issues/18-data-fetching-boundary.md): серверный первый экран, тонкая
  `getHomeContent` поверх клиента, синхронный view на пропсах, без query-библиотеки; Vitest — view
  и клиент, Playwright — серверный путь и четыре состояния.
- [11 — Сгенерированный API-клиент](issues/11-generated-api-client.md): `openapi-typescript` 7.13.0 +
  `openapi-fetch` 0.17.0; схема снимается на сборке бэкенда
  (`Microsoft.Extensions.ApiDescription.Server` 10.0.12) в закоммиченный `backend/docs/openapi.json`,
  типы — в `frontend/packages/api-client/src/generated/openapi.d.ts`; клиент — тонкая обёртка над
  `fetch`, без query-библиотеки и без сгенерированного рантайма. Ветка `feature/generated-api-client`,
  PR #19.
- [15 — Подключить сгенерированный клиент](issues/15-wire-generated-client.md): пакет
  `@mysite/api-client` с публичным API `src/index.ts` (`createApiClient`, `getHome`, `ApiError`, типы),
  `baseUrl` из `API_BASE_URL`; единственная граница данных — `_pages/home/api/get-home-content.ts`,
  импорт клиента разрешён только слою `pages`; CI двумя шагами проверяет, что схема и сгенерированные
  типы не расходятся.
- [16 — Страница целиком](issues/16-the-page-itself.md): `/[lang]` с шапкой, «Обо мне», проектами и
  контактами; четыре состояния (success / empty / partial / error) реализованы и покрыты тестами;
  приёмка `better-*` дала постоянное подчёркивание ссылок, кольцо фокуса, цели 24×24 px, `h1` 30 px и
  `65ch`; контраст 4.74:1–19.8:1. Ветка `feature/the-page-itself`, PR #22.
- [20 — Тест-контур фронтенда](issues/20-frontend-test-contour.md): Vitest 5.0.3 + RTL + MSW 3 +
  Playwright 1.63, пины в pnpm-каталоге; `vitest.config.mts`, `pnpm test` / `pnpm test:e2e`, CI гоняет
  оба; первый e2e (`home.spec.ts`) проходит без базы и API.
- [21 — Синхронизировать документы после скаффолда](issues/21-sync-docs-after-frontend-scaffold.md):
  `map.md`, `CODING_STANDARDS.md`, `.dsh/AGENT-TASKS.md`, `WORKFLOW.md` и шапки тикетов 07/11/15/16
  приведены к решениям 12/14/18, тикет 20 заведён; кода нет.

Решения, принятые при разметке карты и записанные прямо здесь:

- **Назначение** — локальный end-to-end сайт; публикация вне карты. Подтверждено владельцем.
- **Содержание первой версии** — «обо мне» + проекты + контакт-заглушка (Telegram, почта).
- **Портал (игры, статьи, туториалы) сейчас не закладывается.** Модель остаётся под «обо мне» +
  проекты; новый раздел — будущая миграция.
- **Фронтенд — полная pnpm-монорепа** по `CODING_STANDARDS.md`: `apps/web`,
  `packages/{ui,api-client,shared,eslint-config,tsconfig}`. Это не отклонение от правил, а
  следование им.
- **Дизайн** — минимальная типографика и токены; референсы владельца приходят этапом полировки.
- **Тесты** — начинаем с архитектурных фитнес-функций и юнита на правило локали.
- **CI** — GitHub Actions: `.github/workflows/backend.yml` (restore → build → test) и
  `.github/workflows/frontend.yml` (install → lint → typecheck → build; тесты добавит тикет 20).
- **Identity-стек удаляется целиком** (тикет 01 выполнен). Это отмена части ADR-0003 и требует
  нового ADR (тикет 02).

## Not yet specified

Туман: вопросы видны, но ещё не сформулированы так, чтобы стать тикетом.

- **Визуальный язык.** Референсы владельца: палитра, шкала типографики, тёмная тема как продукт,
  а не как базовая заготовка Tailwind.
- **Портал.** Статьи, туториалы, бест-практисы, игры: что первое, нужна ли общая модель
  «материала» с markdown, есть ли у материалов даты, теги и слаги.
- **Контактная форма.** `CONTEXT.md` уже определяет посетителя через форму: хранение сообщений,
  антиспам, куда приходит уведомление. Заглушка-ссылки её не заменяет навсегда.
- **Админка.** Экраны, модель контента, вход — отдельная карта после этой.
- **Публикация.** Домен, где живут Next.js, API и PostgreSQL, HTTPS, стоимость, CI/CD.
- **Английская версия как настоящая.** Кто переводит, что видит посетитель на месте отсутствующего
  перевода (правило fallback записано в ADR-0005, но не проверено на живых данных).
- **Аналитика.** Нужна ли вообще и в каком виде.

## Out of scope

Сознательно за пределами этой карты. Не graduates: вернуться можно только новой картой.

- Публикация, домен, хостинг, деплой. Причина: решение владельца «пока всё локально».
- Контактная форма с сохранением сообщений. Причина: заглушка из ссылок достаточна для локальной
  версии, форма — отдельная фича с таблицей и антиспамом.
- Админка. Причина: отдельная карта после публичной части.
- Статьи, игры, портал. Причина: владелец выбрал «рост не закладываем».
- Языки сверх `ru` и `en`.
