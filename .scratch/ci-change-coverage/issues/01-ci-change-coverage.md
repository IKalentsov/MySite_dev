# 01 — Проверить, какие изменения запускают E2E

Type: task
Status: resolved
Priority: P1

Порядок и зависимости — [ROADMAP, № 6](../../../ROADMAP.md).

Изменение реализации API при прежней OpenAPI-схеме может обходить сквозные проверки.

## Что сделать и проверить

1. Составить матрицу PR для кода backend, миграций, seed, схемы, frontend, общих настроек, самих workflow и только Markdown. Для каждой строки указать ожидаемые проверки, в том числе Compose.
2. Обеспечить полный путь Next.js → API → PostgreSQL при изменении backend, влияющем на сайт, даже без изменения схемы. Сохранить проверки генерации и действующие обязательные задания. Учитывать фильтры событий push и pull_request отдельно.
3. Проверить матрицу на списках изменённых файлов и приложить свидетельства фактических запусков для затронутых workflow. Документировать исключения. Оптимизацию времени оставить следующему PR.

Перед реализацией прочитать [правила исполнителя](../../../.agents/AGENT-TASKS.md). В Answer указать результаты проверок и ссылку на PR.

## Answer

В `.github/workflows/frontend.yml` оба события теперь учитывают весь `backend/**`, кроме `*.md`.
Даже при прежней схеме Frontend собирает API и запускает Playwright с Next.js, API и отдельной
PostgreSQL. Включены и изменения тестов backend. Это сознательно широкий фильтр, оптимизация
времени относится к № 11. Состав заданий и проверки генерации не менялись.

[Матрица запусков и исключения](../../../WORKFLOW.md#github-actions) перенесены в WORKFLOW.md
по согласованию с владельцем. Там же обновлены сведения о Compose smoke и версии pnpm.

### Проверки

- Локально через Node.js прочитал три YAML (js-yaml) и применил шаблоны paths по порядку
  (picomatch с dot=true, исключения для каждого файла отдельно). 19 списков файлов из матрицы
  × два события × три ветки (develop, master, feature/test). До правки `79/114 passed`,
  после `114/114 passed`. Дополнительно каждый из 281 путей `git ls-files backend frontend`
  по отдельности для тех же событий и веток — `1686/1686 passed`.
- В backend команда `dotnet build MySite.slnx -m:1` дала `Предупреждений: 0`, `Ошибок: 0`.
  Для `dotnet test MySite.slnx` получено `итог: 215`, `сбой: 0`, `успешно: 215`,
  `пропущено: 0`. Обе команды завершились с кодом 0.
- В корне `docker compose ps` показала для api, postgres и web `Up 52 minutes (healthy)`.
  Ответ `docker compose exec -T postgres pg_isready -U postgres -d MySite` —
  `/var/run/postgresql:5432 - accepting connections`.
- [Frontend в PR № 52](https://github.com/IKalentsov/MySite_dev/actions/runs/52637638422)
  — `✓ Lint, typecheck, build, E2E in 2m21s`. В diff только frontend.yml и Markdown, поэтому Backend и Compose не запускались.
  Изменение одного файла API и push в защищённые ветки проверены на списках файлов.

Ветка `feature/ci-change-coverage` от `4f51bee`, коммит `400a4ac`,
[PR № 52](https://github.com/IKalentsov/MySite_dev/pull/52). Изменены фильтры в frontend.yml,
раздел GitHub Actions в WORKFLOW.md и этот тикет. Новых и удалённых файлов нет.
