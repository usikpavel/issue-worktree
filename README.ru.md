[![Схема issue-worktree: задачи, деревья, ветки git и один Serena MCP Proxy для всех деревьев задач](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/layout.svg)](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/layout.svg)

# issue-worktree

**Рабочие деревья git для задач: начать, влить свежий, слить, принять, закрыть.**

[![nuget](https://img.shields.io/nuget/v/IssueWorktree)](https://www.nuget.org/packages/IssueWorktree)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](https://github.com/usikpavel/issue-worktree/blob/v0.1.3/LICENSE)
[![issues-mcp](https://img.shields.io/badge/issues--mcp-0.1.5-blueviolet)](https://github.com/usikpavel/issues-mcp)

[English](https://github.com/usikpavel/issue-worktree/blob/v0.1.3/README.md) | **Русский**

.NET-инструмент для одного разработчика, который работает с рабочими деревьями git и файлами задач
в `Issues/`. Он держит рабочее место задачи в порядке: одна задача — одно дерево и одна ветка.
Создаёт дерево, переносит файл задачи, собирает дерево, вливает базу, вливает задачу обратно,
снимает дерево и рассказывает, что происходит. Внешнего сервиса нет.

> **Статус: 0.1.3.** Команды и поля вывода могут меняться до 1.0.

> **Используется в [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness). Использует [issues-mcp](https://github.com/usikpavel/issues-mcp) (`Issues.Core`), чтобы находить файлы задач по номеру.**

## Что такое issue-worktree?

`issue-worktree` управляет рабочим деревом задачи: начать, влить свежую базу, принять и закрыть.

С одной веткой и одной папкой git хватает. Рабочие деревья начинают подводить, когда задачи лежат
в markdown-файлах, а агент работает в отдельной папке:

- дерево лежит вне репозитория, и `git worktree list` не говорит, какая это задача;
- файл задачи нужно перенести из `Backlog` в `In Progress` с коммитом, а потом в `Review`;
- база ушла вперёд, а ветка задачи тихо отстала;
- языковой сервер (Serena и Roslyn) читает несобранное дерево и отдаёт ложные ошибки;
- дерево нужно снять в правильном порядке: погасить языковой сервер, снять дерево, удалить ветку —
  и только если ветка влита.

issue-worktree собирает эти шаги в несколько команд со стабильными кодами возврата, чтобы человеку
или агенту не нужно было помнить порядок.

## Ключевые возможности

- **Начать задачу одним шагом.** `issue-worktree start 42` создаёт ветку `issue/42-<slug>` от базы,
  добавляет дерево в общий корень, переносит файл задачи в `Issues/In Progress` с коммитом и
  собирает дерево до того, как в него заглянет языковой сервер.
- **Свежая база по команде.** `issue-worktree sync 42` вливает базу в ветку задачи (merge, не
  rebase) и пересобирает дерево. Грязное дерево или незавершённый merge отклоняются, ничего не
  форсируется.
- **Слить и закрыть после ревью.** `issue-worktree accept 42` вливает ветку в базу через `--no-ff`,
  снимает дерево, удаляет влитую ветку, а с `--done` переносит файл задачи в `Issues/Done`.
- **Язык решает, нужна ли сборка.** Деревья .NET, Java, Rust и Go собираются; Python и TypeScript —
  нет. `worktree.projects` в `.solodotnetharness/harness.json` переопределяет выбор для каталога,
  а два языка в одном каталоге — отказ, а не угадывание.
- **Отчёт, который можно разобрать скриптом.** `issue-worktree status --json` перечисляет все
  деревья: ветка, ahead и behind, правки, размер `Temp/`, инстанс Serena и предупреждения (дерево
  с веткой другой задачи, невлитые ветки `issue/*`, деревья, отставшие от базы).

[![Одна задача двумя способами: руками и через issue-worktree](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/before-after.svg)](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/before-after.svg)

## Примеры

```bash
issue-worktree start 42 --slug issue-viewer   # ветка, дерево, файл задачи, сборка
issue-worktree path 42                        # root для вызовов Serena
# ... работа и коммиты с (#42) ...
issue-worktree sync 42                        # влить базу в ветку задачи и пересобрать
issue-worktree accept 42 --done               # влить в базу, снять дерево, файл в Done
```

## Когда не подходит

- **В репозитории нет очередей `Issues/`.** `start` и `accept --done` ищут файлы задач по номеру;
  без них `start` откажет с кодом 3.
- **Вы не пользуетесь рабочими деревьями.** Инструмент управляет только деревьями `git worktree`;
  в одной папке хватает обычного git.
- **Нужен универсальный менеджер деревьев для любого репозитория.** Нет общего `create` без номера
  задачи и менеджера «ветка на фичу» для команд. Инструмент завязан на раскладку `Issues/`.
- **Ждёте поддержку macOS.** CI проверяет Windows и Linux; macOS не проверяется.

## Требования

- .NET 10 SDK или runtime.
- `git` в `PATH`.
- Git-репозиторий с раскладкой `Issues/`: очереди (`Backlog`, `In Progress`, `Review`, `Done`, …) и
  файлы задач с номером в имени. Папки и имена файлов описаны в
  [issues-mcp → Структура репозитория](https://github.com/usikpavel/issues-mcp/blob/main/README.ru.md#структура-репозитория);
  `issue-worktree` читает их через библиотеку `Issues.Core` из того же репозитория. Базовая ветка —
  `--base`, иначе `baseBranch` из `.solodotnetharness/harness.json`, иначе `BaseBranch` из appsettings
  (`dev` по умолчанию). Корень репозитория ищется по `.git`, либо задаётся `--repo` или переменной
  окружения `WORKTREE_REPO`.
- Необязательно: `serena-mcp-proxy` в `PATH` для части про инстансы Serena в `status`, `close` и
  `prune`. Без него `status` печатает `serena: unavailable`, а `close` только предупреждает.
- Необязательно: `Tools/dotnet-build/run.cmd` в дереве (Solo .NET Harness). Если файл есть,
  деревья .NET собираются через него; иначе инструмент запускает `dotnet build <решение из harness.json>`.

## Установка

### dnx (один запуск)

```bash
dnx IssueWorktree@0.1.3 --yes -- --version
```

### Глобальный инструмент

```bash
dotnet tool install -g IssueWorktree --version 0.1.3
issue-worktree --version
```

### Локальный манифест инструментов

```bash
dotnet new tool-manifest
dotnet tool install IssueWorktree --version 0.1.3
dotnet tool restore
dotnet tool run issue-worktree --version
```

## Настройка

### Корень репозитория

Корень выбирается так:

1. `--repo <путь>`;
2. переменная окружения `WORKTREE_REPO` (её ставит обёртка внутри дерева);
3. текущий каталог вверх до `.git`;
4. каталог исполняемого файла.

Глобальный инструмент живёт в `%USERPROFILE%\.dotnet\tools`, где корня репозитория нет, поэтому
каталог исполняемого файла — только последний вариант.

### Локальные настройки

`appsettings.json` в пакете хранит шаблон: пустой `WorktreesRoot` и `BaseBranch=dev`.
Машино-специфичные настройки лежат вне версионного каталога пакета:

- Windows: `%LOCALAPPDATA%\issue-worktree\appsettings.Local.json`;
- Linux: `$XDG_CONFIG_HOME/issue-worktree/appsettings.Local.json` или `~/.config/issue-worktree/appsettings.Local.json`.

```json
{
  "WorktreesRoot": "D:/work/my-project worktrees",
  "BaseBranch": "dev"
}
```

Локальный файл переопределяет только непустые поля. Порядок: `--worktrees-root` →
`appsettings.Local.json` → `appsettings.json` → значение по умолчанию `.<репозиторий> worktrees`
рядом с репозиторием. `ISSUE_WORKTREE_LOCAL_DIR` переопределяет каталог локального файла.

Для базовой ветки порядок: `--base` → `baseBranch` в `.solodotnetharness/harness.json` →
`BaseBranch` в appsettings → `dev`.

### Языки и `worktree.projects`

`start` и `sync` определяют язык дерева и решают, нужна ли сборка:

| Язык | Маркеры | Сборка до Serena | Команда по умолчанию |
|---|---|---|---|
| .NET | `*.slnx`, `*.sln`, `*.csproj` | да | `Tools/dotnet-build/run.cmd build`, если файл есть в дереве; иначе `dotnet build <решение из harness.json>` |
| Java / Kotlin | `pom.xml`, `build.gradle`, `build.gradle.kts` | да | `mvn -q -DskipTests compile` / `./gradlew classes` |
| Rust | `Cargo.toml` | да (зависимости) | `cargo check` |
| Go | `go.mod` | да (зависимости) | `go build ./...` |
| Python | `pyproject.toml`, `requirements.txt`, `setup.py` | нет | — |
| TypeScript / JavaScript | `package.json` | нет | — |
| неизвестный | — | нет | — |

Порядок выбора один:

1. каталог описан в `worktree.projects` файла `.solodotnetharness/harness.json` — язык и команда
   берутся оттуда, автоопределение для него не используется;
2. иначе маркеры языка ищутся в корне дерева и в каталоге решения из `harness.json`; служебные
   каталоги пропускаются: `Tools/`, `Temp/`, `.git/`, `node_modules/`, `bin/`, `obj/`;
3. два разных языка в одном каталоге (или в двух просмотренных каталогах) не угадываются:
   инструмент отказывает с подсказкой описать каталог в `worktree.projects`;
4. ничего не нашлось — `language=unknown` и `build=not-needed`.

```json
"worktree": {
  "projects": [
    { "path": "Source Code", "language": "dotnet" },
    { "path": "web", "language": "typescript", "build": "npm run build" }
  ]
}
```

- `path` — каталог от корня репозитория; `language` — один из `dotnet`, `java`, `rust`, `go`,
  `python`, `typescript`;
- `build` — необязательная команда, переопределяет команду по умолчанию; `"build": ""` — «не
  собирать»;
- без `harness.json` работает только автоопределение.

Выбранное печатается строками `language=...` и `build=...`, в `--json` — полями `language` и
`buildCommand`.

### Статусы сборки

| Статус | Когда | Предупреждение |
|---|---|---|
| `build=ok` | код возврата 0 | нет |
| `build=partial-com` | только ошибки `MSB4803` (COM-проекты собираются только в Visual Studio) | нет |
| `build=failed` | сборка упала, код возврата 5 | нет (это ошибка) |
| `build=not-needed` | язык не требует сборки | нет |
| `build=skipped` | сборка нужна, но команды нет или передан `--no-build` | да: `the tree is not built - Serena may report false errors` |

Предупреждение печатается строкой `warning=...` и попадает в `--json` полем `warnings`.

## Команды

| Команда | Когда |
|---|---|
| `status [<NNN>]` | в любой момент; только чтение — деревья и инстансы Serena |
| `path <NNN>` | перед вызовами Serena: путь дерева и значение `root` |
| `prune [--dry-run]` | уборка мёртвых записей и мёртвых инстансов Serena |
| `start <NNN> [--slug <slug>] [--branch <имя>] [--no-build]` | взял задачу |
| `sync [<NNN>] [--path <каталог>] [--abort] [--no-build]` | перед работой и перед мержем |
| `merge <NNN> [--allow-behind] [--dry-run]` | ветка задачи готова к вливанию |
| `accept <NNN> [--keep-worktree] [--discard-temp] [--dry-run] [--done]` | после ревью: merge + close |
| `close <NNN> [--force] [--discard-temp] [--keep-branch] [--dry-run]` | задача закрыта |
| `clean-temp <NNN> [--older-than <дни>] [--dry-run]` | старые файлы в `Temp` дерева |

Общие ключи: `--repo <путь>`, `--base <ветка>` (`-b`, по умолчанию — `baseBranch` из `harness.json`,
затем appsettings, затем `dev`), `--worktrees-root <путь>`, `--json`, `--log <файл>`, `--log-level <уровень>`.

### Одна задача — одно дерево и одна ветка

`git worktree list` показывает по одной выгруженной ветке на дерево. Инструмент держится
соглашения `<корень>\NNN-<slug>` и `issue/NNN-<slug>`. Если номер в каталоге и в ветке расходятся,
`merge`, `close` и `sync <NNN>` отказывают с кодом 2, а `status` печатает предупреждение.

### `status`

Печатает по каждому дереву состояние, ветку, `ahead`/`behind` относительно базы, число правок,
последний коммит, размер `Temp/` и инстанс Serena.

| Состояние | Смысл |
|---|---|
| `default` | основное дерево репозитория |
| `can-close` | ветка влита, своих правок нет |
| `merged-dirty` | ветка влита, но есть правки или `Temp/` |
| `in-work` | есть коммиты вне базы |
| `detached` | ветка не выгружена |
| `missing` | путь зарегистрирован, каталога нет → `prune` |
| `locked` | дерево заблокировано git |
| `foreign` | дерево вне настроенного корня |

`--json` печатает тот же отчёт: `repoRoot`, `baseBranch`, `worktreesRoot`, `defaultPath`,
`worktrees[]`, `serenaInstances[]`, `orphanSerena[]`, `serenaAvailable`, `serenaError`, `warnings[]`.

### `path <NNN>`

```text
path=<корень деревьев>\42-issue-viewer
branch=issue/42-issue-viewer
root=<корень деревьев>\42-issue-viewer
state=in-work
```

`root` — то, что передаётся аргументом `root` в вызовы Serena. Номер подзадачи (`42.2`) относится
к дереву задачи `42`. Дерева нет — код 3.

### `start <NNN>`

1. находит файл задачи в `Backlog`, `Immediately`, `Delayed` или `In Progress`;
2. берёт слаг из `--slug` или транслитерирует заголовок (до 40 символов);
3. создаёт ветку `issue/<NNN>-<slug>` от базы и дерево `<корень>\<NNN>-<slug>`;
4. переносит файл задачи в `Issues/In Progress/` и коммитит `NNN: task taken into work (#NNN)`;
   опустевший каталог задачи в старой очереди удаляется;
5. определяет язык и собирает дерево до первого вызова Serena (`--no-build` пропускает сборку).

```text
path=…\42-issue-viewer
branch=issue/42-issue-viewer
root=…\42-issue-viewer
issue=Issues/In Progress/42. Feat - viewer.md
status=created
language=dotnet
build=ok
build-command=…
serena=after build, use root="…\42-issue-viewer"
```

Повторный запуск переиспользует существующее дерево. Файл задачи должен быть закоммичен в базу до
создания дерева; иначе `start` откажет с кодом 2 и ничего не оставит.

### `sync [<NNN>]`

Вливает базу в ветку задачи обычным merge (не rebase) и собирает дерево. Merge идёт с
`-c merge.directoryRenames=false`: опустевшую очередь (`Review` → `Done`) git не принимает за
переименованный каталог, и файл задачи остаётся в своей очереди.

- грязное дерево, незавершённый merge или конфликт — код 2, ничего не форсируется;
- дерево держит ветку другой задачи — код 2;
- база уже влита — `merge=already-up-to-date`, код 0;
- `--abort` отменяет незавершённый merge;
- `--no-build` пропускает сборку.

### `merge <NNN>`

Вливает ветку задачи в базу из основного дерева, всегда `--no-ff`. Основное дерево должно быть на
базе и чистым, дерево задачи чистым, а ветка не должна отставать от базы (обход —
`--allow-behind`). `--dry-run` только проверяет. Конфликт остаётся для ручного решения.

### `close <NNN>`

Гасит инстанс Serena корня, снимает дерево, удаляет влитую ветку, убирает запись. Невлитая ветка
или незакоммиченные правки отклоняются (код 2), осознанно — `--force`; файлы в `Temp/` —
`--discard-temp`; `--keep-branch` оставляет ветку; `--dry-run` показывает план. Serena не
погасилась — код 6; прокси не найден — предупреждение и снятие продолжается.

### `accept <NNN>`

`merge` + `close` одной командой. `--keep-worktree` останавливается после merge, `--discard-temp`
передаётся в `close`, `--dry-run` выполняет проверки merge. `--done` вдобавок переносит файл
задачи из `Issues/Review` в `Issues/Done` в основном дереве и коммитит его; в выводе появляется
`done=Issues/Done/…`. Если файл временно занят (Windows: `Permission denied`), перенос повторяется
около секунды; если после merge и снятия дерева перенос всё же не удался, команда выходит с кодом 1
и печатает команду для ручного завершения: `issues move <NNN> --tree default --to Done`. Опустевший
каталог задачи в `Issues/Review` удаляется.
С `--dry-run` и `--keep-worktree` несовместим (код 1).

### `clean-temp <NNN>`

Удаляет из `Temp` найденного дерева файлы старше `--older-than <дни>` (по умолчанию 7). Трогается
только каталог `Temp` этого дерева. `status` предупреждает, когда `Temp` дерева больше 100 МБ.

### `prune`

Запускает `git worktree prune` для записей о снятых вручную деревьях и `serena-mcp-proxy prune` для
инстансов мёртвых корней. `--dry-run` показывает, что будет убрано. Код 0 — убрано или делать
нечего; 6 — прокси недоступен или завершился с ошибкой.

## Коды возврата

| Код | Значение |
|---|---|
| `0` | выполнено |
| `1` | неверные аргументы или конфигурация |
| `2` | предусловие не выполнено (а также конфликт или несколько языков) |
| `3` | задача или рабочее дерево не найдены |
| `4` | сбой git |
| `5` | сборка упала |
| `6` | не удалось погасить Serena |

## Обновление и удаление

```bash
dotnet tool update -g IssueWorktree
dotnet tool uninstall -g IssueWorktree
```

## Сборка из исходников

```bash
dotnet build IssueWorktree.slnx -c Release
dotnet test --project tests/IssueWorktree.Tests/IssueWorktree.Tests.csproj -c Release
dotnet pack src/IssueWorktree/IssueWorktree.csproj -c Release -o nupkg
```

Если на машине задана переменная окружения `PLATFORM`, очистите её перед сборкой.

## Лицензия

MIT. См. [LICENSE](https://github.com/usikpavel/issue-worktree/blob/v0.1.3/LICENSE).
