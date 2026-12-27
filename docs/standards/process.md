# process.md — how work is done in this project

Process rules: engineering discipline, how skills are reached and laid out, and the git protocol.
Read it before starting any task — it governs work, not only code.

These rules came from the project's previous instructions file (`.dsh/AGENTS.md`). Where one referred
to a harness base this project no longer has, it is restated rather than quoted.

## Engineering discipline

- **The repository wins on facts.** Paths, solution and layer names, package sets, exact versions,
  commands, table names and environment limits come from the repository, never from memory or from an
  older document.
- **A missing fact is asked, not invented.** Never invent a version, a licence, a command or a
  file's contents, and never leave a placeholder that looks like a decision.
- **One meaning, one place.** A rule, a principle or a template lives in one document; a copy inside
  a project is a consumable, never the source of truth.
- **Versions are pinned exactly.** No floating ranges and no `latest`; a bump is a separate change.
- **A third-party licence stays third-party.** A vendored skill arrives with its source licence and
  is not rewritten; a divergence is written as an explicit deviation with a reason and a date.

## Skills: which ones the agent reaches on its own

- **On a task inside a skill's scope, the skill is loaded.** Read the catalog, take the one
  whose description matches the task, and follow it.
- **A user-invoked skill is reached by pointer.** In DSH, skills carrying
  `disable-model-invocation: true` never enter the catalog; the `skill` tool cannot reach them —
  an instruction that names the skill's file by path (`.agents/skills/<name>/SKILL.md`) can. An
  instruction that names a user-invoked skill by bare name alone does nothing.
- **One skill per task.** A second skill is a separate task.
- **A skill is reached by naming the tool, not by dropping a name.** `Call the Skill tool with
  "grilling"` is the convention since the 1.3 release of the vendored set; on DSH that tool is
  `skill`. A step that needs two skills is two calls, not one call carrying two names.
- **A skill never calls a user-invoked skill.** Nothing but the person who types `/name` can
  reach one, so the vendored text routes that case to the human ("tell the user to run
  `/setup-matt-pocock-skills`"). A project may still reach one by pointer, as the bullet above
  says — but that is this base's DSH-specific deviation, not something a skill may do.

The per-repo configuration the setup skill wrote — where issues live, the triage label strings,
where the domain docs are — lives in `docs/agents/`. Skills that need it read those files; the
`## Agent skills` block in `AGENTS.md` is the pointer, not a copy.

DSH reads exactly one level (`.agents/skills/<name>/SKILL.md`) and loads a skill in two steps: the
`description` (with `whenToUse` when the skill has one) enters the session catalog, and only the
skill a task actually needs is read in full.

| Frontmatter | Effect |
|---|---|
| neither key | The model sees the skill in the catalog and may invoke it on its own |
| `disable-model-invocation: true` | The skill is absent from the catalog and from the `skill` tool; a person opens it with `/name` |

The flag is upstream frontmatter and is not edited here.

**Vocabulary of the source.** A vendored skill is not edited, so it speaks the vocabulary of the
tool it was written for: "the Skill tool" is DSH's `skill` tool, `/clear` and `/compact` are
context commands of the host, `/name` is a user-invoked skill. Read them as host concepts, not as
literals.

## Skill layout

- **Flat and exactly one level deep:** `skills/<name>/SKILL.md`, never
  `skills/<group>/<name>/...`. DSH reads exactly one level and would not find a nested layout.
- **No skill directory contains an `AGENTS.md`:** DSH reads that file as directory instructions
  and loads it into every session, duplicating `SKILL.md`. When upstream ships an expanded guide
  under that name, it is renamed `GUIDE.md` on copy and the reference inside `SKILL.md` follows it;
  the departure is recorded in the journal in `WORKFLOW.md`.
- Frontmatter `name` and `description` are present, both kebab-case; a colon inside `description` or
  `whenToUse` is allowed only inside quotes — an unquoted `USE WHEN:` breaks the frontmatter and the
  provider skips the file without a word. The catalog shows the `name` field, so a directory may
  differ from it when the directory name comes from upstream.
- A skill's resources live inside its own directory and are linked relatively.
- A vendored skill is never edited, frontmatter included; the provenance of the set is recorded in
  the header of `SKILLS.md`.

## Git protocol

- **Ветка — первым действием, до первой правки.** Одна задача — одна ветка от **`develop`** (это
  рабочая ветка проекта; `master` отстаёт и в работу не берётся). **Имя ветки: `feature/<slug>`, где
  `<slug>` — имя файла задачи без номера и без расширения.** Пример: задача
  `issues/06-architecture-tests-unit-tests-ci.md` → ветка `feature/architecture-tests-unit-tests-ci`.
  Проверить, от чего ветвишься: `git log --oneline -1 develop` — в истории должна быть видна работа
  по этому проекту, включая этот контракт. Если её не видно, ты смотришь на устаревшую ветку —
  остановись и скажи об этом.
- Права на git: **читать — свободно** (`git status`, `git diff`, `git log`, `git show`, `git blame`),
  **писать — только в свою ветку** (`git checkout -b`, `git add` файлов своей задачи, `git commit`,
  `git push -u origin feature/<slug>`, `gh pr create --base develop`).
  Всё остальное — владельца: `merge`, `rebase`, `reset`, `checkout` чужих веток, теги, любой пуш в
  `master`/`develop`, закрытие и слияние pull request.
- Никаких других имён веток (никаких `chore/`, `docs/`, `fix/`, никаких тикет-номеров в имени) —
  шаблон один, чтобы владельцу было видно, что это ветка задачи.
- **Коммить** в эту ветку. Сообщения — как в истории репозитория: по-русски, с префиксом.
- **Пуш своей ветки и pull request — твоя работа.** Когда задача сделана, пушишь **свою** ветку
  (`git push -u origin feature/<slug>`) и открываешь pull request в `develop`
  (`gh pr create --base develop`). Голова PR — твоя ветка, база — `develop`.
- **Чего не делаешь никогда:** `git push` в `master` или `develop`, `--force`, `git merge` в
  защищённые ветки, `rebase`/`reset` чужих веток, закрытие и слияние своего PR. Слияние —
  единственное действие, которое закрывает задачу, и оно остаётся за владельцем.
- **Задача не считается выполненной, пока PR не влит.** «Готово» в отчёте означает «PR открыт и
  ждёт мержа», а не «работа закончена». Отчитаться, не открыв PR, — это незакрытая задача.
- **Прямой пуш в `master` и `develop` запрещён вообще — и владельцу тоже.** Изменения попадают в
  эти две ветки только через pull request. Это политика проекта, а не отсутствие прав: «быстро
  запушу, доступ же есть» не бывает, и такая попытка считается нарушением контракта, а не помощью.
- **Перед новой веткой — обязательная сверка базы.** Порядок без вариантов: `git fetch origin` →
  `git switch develop` → `git merge --ff-only origin/develop` → `git rev-parse develop origin/develop`
  (хеши обязаны совпасть) → только теперь `git switch -c feature/<slug>`. Пока хеши не совпали,
  ветку не создавать. Ветка от устаревшего локального `develop` — это PR, который тянет чужие или
  уже влитые изменения; на этом мы уже попадались. Хеши не сводятся fast-forward — остановись и
  скажи: расхождение разбирает владелец, а не ты.
- **Чего не делаешь с защищёнными ветками:** `git push` в `develop`/`master`, `--force`, `merge`,
  `rebase`, `reset`. Даже когда «просто хотел подтянуть» — свежесть берётся из `origin/develop`, а не
  переписыванием ветки.
- Чужие ветки не трогать. Коммить только файлы своей задачи; чужие незакоммиченные изменения не
  добавлять.
- Каталог `.scratch/` тебе не принадлежит. Исключение — файл **своей** задачи: в начале работы
  ставишь в шапке `Status: claimed`, в конце дописываешь `## Answer` и ставишь `Status: resolved`.
  Больше ничего. `map.md` не редактируй: строку в «Decisions so far» дописывает планер.
