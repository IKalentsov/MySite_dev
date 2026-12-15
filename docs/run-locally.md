# Запуск проекта локально

Личная шпаргалка владельца: остальные документы проекта ведутся на английском, этот файл — по-русски
по просьбе владельца. [`WORKFLOW.md`](../WORKFLOW.md) — справочник команд и критерий готовности;
здесь порядок действий, карта файлов и лечение ошибок, которые реально случаются.

Проверено на этой машине: Visual Studio 2026 18.10.3, .NET SDK 11.0.101, Docker Desktop 29.7.2,
Node 24.18.0, pnpm 12. Visual Studio 2022 17.13 и новее тоже открывают `MySite.slnx`, более старая
версия — нет.

Все команды ниже выполняются из `backend/`, если не сказано иное.

## Коротко

```powershell
# 1. Docker Desktop запущен, дальше — из backend/
docker compose up -d

# 2. схема — первый запуск или после новой миграции
dotnet ef database update -p src/MySite.Infrastructure.Postgres -s src/MySite.Web

# 3. тексты — первый запуск или после правки content/site-content.json
dotnet run --project src/MySite.Web -- seed --file ../../content/site-content.json
```

4. Visual Studio: открыть `backend/MySite.slnx`, назначить стартовым проектом `MySite.Web`,
   выбрать профиль запуска `http`, нажать F5. API слушает `http://localhost:5054` и открывает
   Scalar.
5. Терминал в `frontend/`: `pnpm dev` (первый раз после клона — `pnpm install --frozen-lockfile`).
   Открыть `http://localhost:3000` — он перенаправит на `/ru`.

Шаги 1–3 — разовая настройка; 4–5 — ежедневный цикл.

## Что где работает

| Что | Чем запускается | Адрес |
|---|---|---|
| PostgreSQL 18.6 | `docker compose up -d`, контейнер `mysite_postgres` | `localhost:5433` |
| API `MySite.Web` | F5 в Visual Studio или `dotnet run --project src/MySite.Web` | `http://localhost:5054`; Scalar на `/scalar/v1`, OpenAPI на `/openapi/v1.json` |
| Страница (Next.js) | `pnpm dev` из `frontend/` | `http://localhost:3000` → `/ru` |
| Миграции и сид | разовые команды из `backend/` | — |

Visual Studio страницу не запускает: Next.js живёт на Node, ему нужен терминал — встроенный в VS
подойдёт.

## Первый запуск на свежем клоне

Два файла намеренно не лежат в git, и без них стек не поднимется:

1. `backend/.env` — скопировать `backend/.env.example` и задать пароль. Compose читает его; без
   файла пароль для PostgreSQL не задан, и контейнер не стартует.
2. `backend/src/MySite.Web/appsettings.Development.json` — строка подключения, порт `5433`, пароль
   тот же, что в `.env`. В `appsettings.json` строка пустая намеренно, и API останавливается на
   старте, пока она пустая.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=5433;Database=MySite;User Id=postgres;Password=admin;"
  }
}
```

Оба файла на этой машине уже есть — шаг для нового чекаута. Команды также рассчитывают на
глобальный инструмент `dotnet-ef` (если его нет: `dotnet tool install --global dotnet-ef`); локально
здесь после перехода на .NET 11 остаётся 10.0.9: он работает с проектом и лишь предупреждает, что
старше runtime. В CI отдельно закреплён `dotnet-ef` 11.0.1; обновлять локальный глобальный
инструмент или нет — решение владельца.

Дальше — строго по порядку:

1. **Запустить Docker Desktop** и дождаться, пока движок поднимется. У контейнера
   `restart: always`, поэтому он возвращается вместе с движком.
2. **Поднять базу** — `docker compose up -d`, затем `docker compose ps`:
   `mysite_postgres … Up … 0.0.0.0:5433->5432/tcp`.
3. **Накатить схему** —
   `dotnet ef database update -p src/MySite.Infrastructure.Postgres -s src/MySite.Web`.
   `No migrations were applied. The database is already up to date.` — нормальный ответ, ничего
   применять не нужно.
4. **Залить тексты** —
   `dotnet run --project src/MySite.Web -- seed --file ../../content/site-content.json`.
   Команда печатает путь, который прочитала, затем `Profile: …` и `Projects: …`; код 0 — засеяно,
   1 — некорректные входные данные, 2 — ошибка базы. Шаги 3 и 4 собирают проекты, поэтому
   выполняются до F5. Если API уже запущен, добавь сиду `--no-build`: сборка не сможет перезаписать
   DLL, которую держит отладчик.
5. **Запустить API** — открыть `backend/MySite.slnx`, правой кнопкой по `MySite.Web` → *Set as
   Startup Project* («Сделать стартовым проектом»), в выпадающем списке профилей выбрать `http`,
   нажать F5. Профиль выставляет `ASPNETCORE_ENVIRONMENT=Development` и открывает Scalar. IIS
   Express не выбирать: он слушает другой порт, а страница продолжает ходить на `5054`.
6. **Запустить страницу** — в `frontend/`: `pnpm install --frozen-lockfile` один раз, затем
   `pnpm dev`. Открыть `http://localhost:3000`.

## Ежедневный цикл

1. Docker Desktop запущен — контейнер уже работает.
2. F5 в Visual Studio.
3. `pnpm dev` в `frontend/`.

Миграция и сид не нужны, если не менялась схема или `backend/content/site-content.json`.

## Что где лежит

| Путь | Что это |
|---|---|
| `backend/MySite.slnx` | решение для Visual Studio (XML-формат решения, не `.sln`) |
| `backend/src/MySite.Web` | стартовый проект: контроллеры, конвейер, профили запуска |
| `backend/src/MySite.Web/Content.http` | запрос на каждый эндпоинт и на обе проверки здоровья |
| `backend/src/MySite.Web/appsettings.Development.json` | строка подключения; не в git |
| `backend/docker-compose.yml`, `backend/.env` | контейнер PostgreSQL и его учётные данные |
| `backend/content/site-content.json` | тексты для сида; сейчас намеренные заглушки |
| `backend/tests` | юнит-, архитектурные и интеграционные тесты; интеграционным нужен Docker |
| `frontend/` | pnpm-монорепа; `pnpm dev` запускает страницу |
| `frontend/apps/web/src` | страница: `app/[lang]`, `_pages/home`, widgets, entities, shared |
| `docs/product.md` | что уже работает, что отложено и какие направления следующие |

## Остановка и сброс

- Shift+F5 останавливает API; Ctrl+C — `pnpm dev`.
- `docker compose stop` — останавливает PostgreSQL, контейнер и данные остаются.
- `docker compose down` — убирает контейнер и сеть; именованный том `postgres-data` остаётся,
  значит, данные тоже.
- `docker compose down -v` — удаляет том. Следующий запуск снова требует миграцию и сид:
  `up -d` → `database update` → `seed` → F5.

## Если что-то пошло не так

| Симптом | Вероятная причина | Что делать |
|---|---|---|
| API падает на старте с сообщением про пустой `ConnectionStrings:DefaultConnection` | нет `appsettings.Development.json` | создать его с портом `5433` |
| `docker compose up` ругается на пароль | нет `backend/.env` или его пароль не совпадает с паролем, с которым создан том | скопировать `.env.example`; если том уже создан с другим паролем — `down -v` и начать заново |
| Страница показывает состояние ошибки с кнопкой повтора | API или база лежат | открыть `http://localhost:5054/health/ready`; поднять контейнер и API |
| Браузер открылся на порту `9137` | выбран профиль IIS Express | выбрать `http` на панели инструментов |
| `dotnet ef` не может подключиться | контейнер не поднят или строка смотрит на `5432` | `docker compose ps`; приложение должно ходить на `5433` — `5432` занят нативной службой PostgreSQL, и Windows сначала достучится до неё |
| Сид говорит, что файл не найден | не та рабочая папка | запускать из `backend/`; путь считается от рабочей папки процесса, а не от папки проекта |
| Сборка падает с «файл занят» при сиде или `dotnet ef` | API запущен и держит DLL | остановить API или сидить с `--no-build` |
| Правка в бэкенде не видна на странице | API всё ещё работает со старой сборкой | пересобрать и нажать F5; страница рендерится на сервере по каждому запросу и ничего не кеширует |

## Что страница показывает сейчас

Контент — намеренные заглушки. Наполнение реальными текстами владельца отложено (решение
15.12.2026), страница продолжает работать на заглушках. Что уже работает, что отложено и какие
направления следующие — в [docs/product.md](product.md). Визуальный дизайн — пока минимальная
типографика, которая ждёт референсов владельца.
