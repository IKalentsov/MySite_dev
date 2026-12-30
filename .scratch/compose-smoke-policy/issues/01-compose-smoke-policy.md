# 01 — Перенести Compose smoke на этап подготовки к публикации

Type: task
Status: resolved
Priority: P1
Blocked by: [№ 11 — измерить и сократить время проверок PR](../../test-pipeline-speed/issues/01-test-pipeline-speed.md)

[ROADMAP, № 11.1](../../../ROADMAP.md) · [Правила исполнителя](../../../.agents/AGENT-TASKS.md)

## Зачем

При частых изменениях MVP каждый PR в develop ждёт повторной сборки Docker-образов.
В [контрольном запуске № 11](https://github.com/IKalentsov/MySite_dev/actions/runs/52715413201)
Compose smoke занял 17 мин 15 с, из них 13 мин 20 с ушло на загрузку 22,2 МБ системных пакетов.
Владелец принимает риск обнаружить ошибку упаковки позже, при подготовке к публикации.

## Принятая модель

| Этап | Что проверяем |
|---|---|
| Локальная работа | Сборки и тесты по затронутой части проекта. При изменении упаковки можно отдельно запустить изолированный Compose smoke. |
| PR из feature/* в develop | Сохраняем действующие фильтры Backend и Frontend. Compose smoke не запускается автоматически и не блокирует слияние. |
| PR в master, обычно из develop | После законченного объёма работы проверяем весь набор Backend, Frontend и Compose smoke до слияния независимо от списка файлов. |
| Ручной запуск | Можно отдельно проверить Compose smoke на выбранной ветке без открытия PR в master. |

Обычный Playwright использует изолированный PostgreSQL и запускает API и Next.js на хосте.
Compose дополнительно проверяет публикацию .NET в Release, сборку Next.js standalone,
запуск образов, миграции, связь сервисов и сохранность изменений и сессии после пересоздания контейнеров.
Для MVP достаточно двух долгоживущих веток. Master обозначает проверенное состояние для предпрода.
Ветки релизов, теги, публикация образов и автоматический деплой в эту задачу не входят.

## Критерии приёмки

- [ ] На PR в develop Compose smoke отсутствует и при открытии, и после новых коммитов, включая изменения Dockerfile и Compose. Проверить, что правила защиты ветки не оставляют PR в ожидании отсутствующей проверки.
- [ ] Сохранены сборки, архитектурные, модульные и интеграционные тесты, lint, typecheck, Vitest, оба порога покрытия 70%, проверки OpenAPI и клиента, Playwright с реальной БД и админкой. Изменение API без изменения схемы по-прежнему запускает E2E. Сохранены текущие проверки push и отмена устаревших запусков.
- [ ] Для PR в master весь набор обязателен, включая проверку упаковки на свежих образах. Ошибка Compose препятствует слиянию. Проверить обязательные проверки обеих веток. Если требуется изменение настроек GitHub владельцем, указать точные действия и отдельно подтвердить их результат.
- [ ] Сохранён локальный запуск изолированного сценария. Добавлен ручной запуск в GitHub Actions. Учесть, что workflow_dispatch станет доступен после попадания workflow в ветку по умолчанию master. Не требовать предварительного слияния в master для обычной разработки.
- [ ] В отчёте показать матрицу событий для backend, frontend, Dockerfile, Compose и Markdown, результаты проверок и ссылки на фактические запуски. Разделить проверенное на PR в develop и то, что можно подтвердить только при первом PR в master или после его слияния. Обновить описание CI для разработчиков и агентов с учётом границ исполнителя.

Перенос проверки на другой этап меняет состав CI. Измерять эффект отдельно от ускорения тех же проверок в № 11.

## Answer

В [PR № 59](https://github.com/IKalentsov/MySite_dev/pull/59) убрал автоматический Compose smoke из PR в develop. В master отдельный Publication вызывает три существующих workflow на одном коммите. Каждый выполняется независимо. Итоговый Publication checks требует успеха всех трёх. Ручной Compose smoke вызывает тот же изолированный сценарий с `up --build`.

### Матрица

PR учитывает весь diff при открытии и обновлении. Для нескольких путей берётся объединение строк. «Все» означает Backend, Frontend и Compose smoke с итоговым Publication checks.

| Изменение | PR в develop | PR в master | Push в develop или master |
|---|---|---|---|
| Backend, включая API без изменения схемы и backend/Dockerfile | Backend, Frontend | Все | Backend, Frontend |
| Frontend, включая frontend/Dockerfile | Frontend | Все | Frontend |
| compose.yaml, .env.example | — | Все | — |
| Markdown в любом каталоге | — | Все | — |
| .github/workflows/backend.yml | Backend | Все | Backend |
| .github/workflows/frontend.yml | Frontend | Все | Frontend |
| .github/workflows/compose.yml или publication.yml | — | Все | — |

Локально разобрал YAML через js-yaml и проверил фильтры для 12 путей × 4 события через Node matchesGlob. Сравнил jobs и push с develop, различий нет. Сохранены отмена устаревших запусков, оба порога покрытия 70%, OpenAPI, клиент и E2E с админкой. Для Bash-шага Publication checks подставил все варианты success, failure, skipped, cancelled по трём зависимостям и выполнил через bash -e. Результат — `64 combinations passed`.

### Проверки

При открытии PR в develop на c6aa82f прошли [Backend](https://github.com/IKalentsov/MySite_dev/actions/runs/52725065978) и [Frontend](https://github.com/IKalentsov/MySite_dev/actions/runs/52725065930). От создания запусков до завершения последнего прошло 2 мин 10 с. Compose отсутствует. Обновления видны в [проверках PR](https://github.com/IKalentsov/MySite_dev/pull/59/checks).
В № 11 контрольный [Compose](https://github.com/IKalentsov/MySite_dev/actions/runs/52715413201) занял 17 мин 15 с. Теперь в develop на это задание ушло 0 минут. Изменился состав CI, ускорение сборки образов из этого не следует.

Локальные команды завершились с кодом 0. Выдержки из вывода

```text
docker compose ps
backend-postgres-1   postgres:18.6-alpine   "docker-entrypoint.s…"   postgres   11 hours ago   Up 3 seconds (healthy)   127.0.0.1:5433->5432/tcp
docker compose exec -T postgres pg_isready -U postgres -d MySite
/var/run/postgresql:5432 - accepting connections

# backend/
dotnet build MySite.slnx -m:1
    Предупреждений: 0
    Ошибок: 0
dotnet test MySite.slnx
  итог: 215
  сбой: 0
  успешно: 215
  пропущено: 0

# frontend/
pnpm lint && pnpm typecheck && pnpm build && pnpm test
 Test Files  13 passed (13)
      Tests  65 passed (65)
  14 passed (9.1s)

# корень
node frontend/apps/web/e2e/compose.mjs
Isolated Compose project smoke-7abdecf5-54cf-4d02-9d6b-62963cac31a7
 Volume smoke-7abdecf5-54cf-4d02-9d6b-62963cac31a7_postgres-data Removed
```

Ветка `feature/compose-smoke-policy`. Коммит c6aa82f добавил .github/workflows/publication.yml и изменил backend.yml, frontend.yml, compose.yml в том же каталоге и этот тикет. Следующий коммит обновляет ARCHITECTURE.md и отчёт. Удалений нет. В WORKFLOW.md раздел GitHub Actions ещё описывает прежние фильтры. По §10 его синхронизирует планер с [CI triggers](../../../ARCHITECTURE.md#ci-triggers). У этого тикета нет отдельного map.md.

### Что подтвердить при публикации

GitHub API для обеих веток вернул `required_status_checks: null`, `enforce_admins.enabled: true`. В действующих rulesets обязательных проверок тоже нет. В develop ожидания Compose не будет. В master ошибка пока не блокирует слияние. Настройки защиты не менял.

1. В первом PR в master до слияния проверить три запуска в Publication и дождаться появления Publication checks.
2. Владельцу открыть [Settings → Branches](https://github.com/IKalentsov/MySite_dev/settings/branches) → правило master → Edit → Require status checks to pass before merging. Выбрать Publication checks от GitHub Actions и сохранить. Для develop это требование не добавлять.
3. Подтвердить отдельно через `gh api repos/IKalentsov/MySite_dev/branches/master/protection/required_status_checks --jq '.contexts'` наличие Publication checks и через `gh pr checks <номер-PR-в-master> --required` его обязательность. При ошибке Compose итоговая проверка должна упасть и слияние должно быть заблокировано.
4. После слияния в master проверить Actions → Compose smoke → Run workflow → выбрать ветку → Run workflow. До этого ручной запуск в GitHub и защиту master данным PR подтвердить нельзя. Разработка в develop от них не зависит.
