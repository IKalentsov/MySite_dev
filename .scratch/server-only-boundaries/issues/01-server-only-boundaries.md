# 01 — Защитить серверные импорты Next.js

Type: task
Status: resolved
Priority: P1

Порядок и зависимости — [ROADMAP, № 5](../../../ROADMAP.md).

Сейчас ограничение импорта API-клиента по слоям не предотвращает попадание серверного модуля в клиентскую сборку.

## Что сделать и проверить

1. Проверить граф импортов от _pages/home/api/get-home-content.ts, административных загрузчиков, API и session. Пометить серверные точки входа через server-only. Оставить типы, преобразования для форм и разрешённые ссылки на Server Actions доступными своим потребителям.
2. Проверить штатную production-сборку и Vitest. На временной отрицательной фикстуре подтвердить отказ сборки при импорте серверного загрузчика из клиентского компонента. Удалить намеренно сломанный импорт, оставить воспроизводимую проверку.
3. Прогнать публичный и административный сценарии. Обновить раздел Known problems в ARCHITECTURE.md после подтверждения защиты.

Перед реализацией прочитать [правила исполнителя](../../../.agents/AGENT-TASKS.md). В Answer указать результаты проверок и ссылку на PR.

## Answer

Встроенный маркер Next.js `server-only` защищает загрузчик главной страницы, загрузчики админки, её API и модуль сессии. Импорты типов стираются при компиляции, преобразование формы остаётся в model, а ссылки на действия проходят через модуль с "use server". Для тестов загрузчика Vitest разрешает маркер в пустой модуль Next.js.

Проверки из `frontend/` (выдержки из вывода):

- `pnpm --filter @mysite/web exec node --test e2e/server-only.test.mjs` — до изменения `✓ Compiled successfully in 835ms`, тест упал с `0 !== 1`. После изменения `✔ Next rejects a home loader imported by a Client Component`, `ℹ pass 1`. Проверка запускается отдельно перед обычной сборкой и удаляет временный маршрут.
- `pnpm lint` — `$ eslint .`, код 0.
- `pnpm typecheck` — `apps/web typecheck: Done`, код 0.
- `pnpm build` — `✓ Compiled successfully in 900ms`, код 0.
- `pnpm test` — `Tests  48 passed (48)`, `14 passed (11.0s)` (10 публичных и 4 административных сценария).

Из `backend/`:

- `dotnet build MySite.slnx -m:1` — `Предупреждений: 0`, `Ошибок: 0`.
- `dotnet test MySite.slnx` — `успешно: 215`, `сбой: 0`, `пропущено: 0`.

Ветка `feature/server-only-boundaries`, коммит `a4d3482`, [PR № 51](https://github.com/IKalentsov/MySite_dev/pull/51).
Изменены `ARCHITECTURE.md` и файлы в `frontend/apps/web/` — `src/_pages/home/api/get-home-content.ts`, `src/_pages/admin/api/{admin-api,loaders,session}.ts`, `vitest.config.mts`, `e2e/server-only.test.mjs`.
Новых зависимостей нет. Ревью и слияние остаются владельцу.
