[![issue-worktree layout: tasks, worktrees, git branches and one Serena MCP Proxy for every task tree](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/layout.svg)](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/layout.svg)

# issue-worktree

**Git worktrees for issue tasks: start, sync, merge, accept, close.**

[![nuget](https://img.shields.io/nuget/v/IssueWorktree)](https://www.nuget.org/packages/IssueWorktree)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](https://github.com/usikpavel/issue-worktree/blob/v0.1.2/LICENSE)
[![issues-mcp](https://img.shields.io/badge/issues--mcp-0.1.4-blueviolet)](https://github.com/usikpavel/issues-mcp)

**English** | [Русский](https://github.com/usikpavel/issue-worktree/blob/v0.1.2/README.ru.md)

A .NET tool for a solo developer working with git worktrees and markdown task files in `Issues/`.
It keeps the task workspace in order: one task, one worktree, one branch. It creates the worktree,
moves the task file, builds the tree, merges the base in, merges the task back, removes the tree
and tells you what is going on. There is no external service.

> **Status: 0.1.2.** Commands and output fields may change before 1.0.

> **Used by [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness). Uses [issues-mcp](https://github.com/usikpavel/issues-mcp) (`Issues.Core`) to find task files by number.**

## What is issue-worktree?

issue-worktree manages the worktree of a task: starts it, syncs it with the base branch, merges and
closes it.

With one branch and one folder, git is enough. Worktrees start to slip when tasks live in markdown
files and an AI agent works in a separate folder:

- the worktree lives outside the repository, and `git worktree list` does not say which task it is;
- the task file has to move from `Backlog` to `In Progress` with a commit, and back to `Review` later;
- the base branch moves on, and the task branch silently falls behind;
- the language server (Serena and Roslyn) reads a tree that was never built and reports false errors;
- the tree has to be removed in the right order: stop the language server, remove the tree, delete
  the branch, and only if the branch is merged.

issue-worktree wraps these steps into a few commands with stable exit codes, so a person or an agent
does not need to remember the order.

## Key Features

- **Start a task in one step.** `issue-worktree start 42` creates the branch `issue/42-<slug>` from
  the base, adds the worktree in the shared root, moves the task file to `Issues/In Progress` with a
  commit, and builds the tree before the language server reads it.
- **Fresh base on demand.** `issue-worktree sync 42` merges the base into the task branch (a merge,
  not a rebase) and rebuilds the tree. A dirty tree or an unfinished merge is refused, never forced.
- **Merge and close after review.** `issue-worktree accept 42` merges the branch into the base with
  `--no-ff`, removes the worktree, deletes the merged branch and, with `--done`, moves the task file
  to `Issues/Done`.
- **The language decides about the build.** .NET, Java, Rust and Go trees are built; Python and
  TypeScript trees are not. `worktree.projects` in `.solodotnetharness/harness.json` overrides the
  guess per directory, and two languages in one directory are refused instead of guessed.
- **A report you can script.** `issue-worktree status --json` lists every worktree: branch, ahead and
  behind, changes, `Temp/` size, the Serena instance and warnings (a tree holding the branch of
  another task, unmerged `issue/*` branches, trees behind the base).

[![Same task, two ways: by hand and with issue-worktree](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/before-after.svg)](https://raw.githubusercontent.com/usikpavel/issue-worktree/main/assets/before-after.svg)

## Examples

```bash
issue-worktree start 42 --slug issue-viewer   # branch, worktree, task file, build
issue-worktree path 42                        # the root for Serena calls
# ... work and commits that reference (#42) ...
issue-worktree sync 42                        # merge the base into the task branch, rebuild
issue-worktree accept 42 --done               # merge into the base, remove the tree, file to Done
```

## When not to use it

- **Your repository has no `Issues/` queues.** `start` and `accept --done` look for task files by
  number; without them `start` refuses with exit code 3.
- **You do not use worktrees.** The tool only manages `git worktree` trees; in a single folder plain
  git is enough.
- **You need a full worktree manager for any repository.** There is no generic `create` without a
  task number and no branch-per-feature manager for teams. The tool is tied to the `Issues/` layout.
- **You expect macOS support.** CI covers Windows and Linux; macOS is not tested yet.

## Requirements

- .NET 10 SDK or runtime.
- `git` on `PATH`.
- A git repository with the `Issues/` layout: queues (`Backlog`, `In Progress`, `Review`, `Done`, …)
  and task files named by number. The folders and file names are described in
  [issues-mcp → Repository layout](https://github.com/usikpavel/issues-mcp#repository-layout);
  issue-worktree reads them through the `Issues.Core` library from the same repository.
  A base branch: `--base`, otherwise `baseBranch` from `.solodotnetharness/harness.json`, otherwise
  `BaseBranch` from appsettings (`dev` by default). The repository root is found by `.git`, or passed
  with `--repo` or the `WORKTREE_REPO` environment variable.
- Optional: `serena-mcp-proxy` on `PATH` for the Serena instance part of `status`, `close` and
  `prune`. Without it `status` reports `serena: unavailable` and `close` only warns.
- Optional: `Tools/dotnet-build/run.cmd` in the tree (Solo .NET Harness). When it exists, .NET trees
  are built through it; otherwise the tool runs `dotnet build <solution from harness.json>`.

## Installation

### dnx (one-off)

```bash
dnx IssueWorktree@0.1.2 --yes -- --version
```

### Global tool

```bash
dotnet tool install -g IssueWorktree --version 0.1.2
issue-worktree --version
```

### Local tool manifest

```bash
dotnet new tool-manifest
dotnet tool install IssueWorktree --version 0.1.2
dotnet tool restore
dotnet tool run issue-worktree --version
```

## Configuration

### Repository root

The root is chosen in this order:

1. `--repo <path>`;
2. the `WORKTREE_REPO` environment variable (a launcher inside a tree sets it);
3. the current directory and upward to `.git`;
4. the directory of the executable.

A global tool lives in `%USERPROFILE%\.dotnet\tools`, where no repository root exists, so the
directory of the executable is the last resort only.

### Local settings

`appsettings.json` in the package holds the template: an empty `WorktreesRoot` and `BaseBranch=dev`.
Machine-specific settings live outside the versioned package store:

- Windows: `%LOCALAPPDATA%\issue-worktree\appsettings.Local.json`;
- Linux: `$XDG_CONFIG_HOME/issue-worktree/appsettings.Local.json` or `~/.config/issue-worktree/appsettings.Local.json`.

```json
{
  "WorktreesRoot": "D:/work/my-project worktrees",
  "BaseBranch": "dev"
}
```

The local file overrides only non-empty fields. The order is `--worktrees-root` →
`appsettings.Local.json` → `appsettings.json` → the default `.<repository> worktrees` next to the
repository. `ISSUE_WORKTREE_LOCAL_DIR` overrides the directory of the local file.

For the base branch the order is `--base` → `baseBranch` in `.solodotnetharness/harness.json` →
`BaseBranch` in appsettings → `dev`.

### Languages and `worktree.projects`

`start` and `sync` detect the language of the tree and decide whether the build is needed:

| Language | Markers | Build before Serena | Default command |
|---|---|---|---|
| .NET | `*.slnx`, `*.sln`, `*.csproj` | yes | `Tools/dotnet-build/run.cmd build` when the file exists in the tree; otherwise `dotnet build <solution from harness.json>` |
| Java / Kotlin | `pom.xml`, `build.gradle`, `build.gradle.kts` | yes | `mvn -q -DskipTests compile` / `./gradlew classes` |
| Rust | `Cargo.toml` | yes (dependencies) | `cargo check` |
| Go | `go.mod` | yes (dependencies) | `go build ./...` |
| Python | `pyproject.toml`, `requirements.txt`, `setup.py` | no | — |
| TypeScript / JavaScript | `package.json` | no | — |
| unknown | — | no | — |

The order is fixed:

1. a directory described in `worktree.projects` of `.solodotnetharness/harness.json` takes the
   language and the command from there, auto-detection is not used for it;
2. otherwise language markers are looked up in the tree root and in the solution directory from
   `harness.json`, skipping `Tools/`, `Temp/`, `.git/`, `node_modules/`, `bin/`, `obj/`;
3. two different languages in one directory (or in the two scanned directories) are not guessed:
   the tool refuses with a hint to describe the directory in `worktree.projects`;
4. nothing found means `language=unknown` and `build=not-needed`.

```json
"worktree": {
  "projects": [
    { "path": "Source Code", "language": "dotnet" },
    { "path": "web", "language": "typescript", "build": "npm run build" }
  ]
}
```

- `path` is a directory from the repository root; `language` is one of `dotnet`, `java`, `rust`,
  `go`, `python`, `typescript`;
- `build` is an optional command that overrides the default; `"build": ""` means "do not build";
- without `harness.json` only auto-detection works.

The chosen values are printed as `language=...` and `build=...`, and appear in `--json` as
`language` and `buildCommand`.

### Build statuses

| Status | When | Warning |
|---|---|---|
| `build=ok` | exit code 0 | no |
| `build=partial-com` | only `MSB4803` errors (COM projects build only in Visual Studio) | no |
| `build=failed` | the build failed, exit code 5 | no (this is an error) |
| `build=not-needed` | the language does not need a build | no |
| `build=skipped` | the build is needed but there is no command or `--no-build` was passed | yes: `the tree is not built - Serena may report false errors` |

A warning is printed as a `warning=...` line and appears in `--json` in `warnings`.

## Commands

| Command | When |
|---|---|
| `status [<NNN>]` | any time; read-only inventory of worktrees and Serena instances |
| `path <NNN>` | before Serena calls: the worktree path and the `root` value |
| `prune [--dry-run]` | cleanup of dead registrations and dead Serena instances |
| `start <NNN> [--slug <slug>] [--branch <name>] [--no-build]` | took a task |
| `sync [<NNN>] [--path <dir>] [--abort] [--no-build]` | before work and before merge |
| `merge <NNN> [--allow-behind] [--dry-run]` | the task branch is ready to merge |
| `accept <NNN> [--keep-worktree] [--discard-temp] [--dry-run] [--done]` | after review: merge + close |
| `close <NNN> [--force] [--discard-temp] [--keep-branch] [--dry-run]` | the task is closed |
| `clean-temp <NNN> [--older-than <days>] [--dry-run]` | old files in the `Temp` of a tree |

Common options: `--repo <path>`, `--base <branch>` (`-b`, default: `baseBranch` from `harness.json`,
then appsettings, then `dev`), `--worktrees-root <path>`,
`--json`, `--log <file>`, `--log-level <level>`.

### One task, one tree, one branch

`git worktree list` shows one checked-out branch per tree. The tool follows the convention
`<root>\NNN-<slug>` and `issue/NNN-<slug>`. When the number in the directory and in the branch
differ, `merge`, `close` and `sync <NNN>` refuse with exit code 2, and `status` prints a warning.

### `status`

Prints every worktree: state, branch, `ahead`/`behind` against the base, changes, the last commit,
the size of `Temp/` and the Serena instance.

| State | Meaning |
|---|---|
| `default` | the main tree of the repository |
| `can-close` | the branch is merged, no own changes |
| `merged-dirty` | merged, but there are changes or `Temp/` |
| `in-work` | there are commits outside the base |
| `detached` | no branch checked out |
| `missing` | the path is registered, the directory is gone → `prune` |
| `locked` | the tree is locked by git |
| `foreign` | the tree is outside the configured root |

`--json` prints the same report: `repoRoot`, `baseBranch`, `worktreesRoot`, `defaultPath`,
`worktrees[]`, `serenaInstances[]`, `orphanSerena[]`, `serenaAvailable`, `serenaError`, `warnings[]`.

### `path <NNN>`

```text
path=<worktrees-root>\42-issue-viewer
branch=issue/42-issue-viewer
root=<worktrees-root>\42-issue-viewer
state=in-work
```

`root` is the value to pass to Serena calls. A subtask number (`42.2`) belongs to the tree of
task `42`. No tree — exit code 3.

### `start <NNN>`

1. finds the task file in `Backlog`, `Immediately`, `Delayed` or `In Progress`;
2. takes the slug from `--slug`, or transliterates the title (up to 40 characters);
3. creates the branch `issue/<NNN>-<slug>` from the base and the tree `<root>\<NNN>-<slug>`;
4. moves the task file to `Issues/In Progress/` and commits `NNN: task taken into work (#NNN)`;
   an empty task folder left in the old queue is removed;
5. detects the language, builds the tree before the first Serena call (`--no-build` skips it).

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

A repeated run reuses the existing tree. The task file must be committed to the base before the tree
is created; otherwise `start` refuses with exit code 2 and leaves nothing behind.

### `sync [<NNN>]`

Merges the base into the task branch with a regular merge (not a rebase) and builds the tree. The
merge runs with `-c merge.directoryRenames=false`: an emptied queue (`Review` → `Done`) is not taken
for a renamed directory, and the task file stays in its queue.

- a dirty tree, an unfinished merge or a conflict — exit code 2, nothing is forced;
- the tree holds the branch of another task — exit code 2;
- the base is already merged — `merge=already-up-to-date`, exit code 0;
- `--abort` aborts an unfinished merge;
- `--no-build` skips the build.

### `merge <NNN>`

Merges the task branch into the base from the main tree, always `--no-ff`. The main tree must be on
the base and clean, the task tree clean, and the branch must not be behind the base (override with
`--allow-behind`). `--dry-run` checks only. A conflict is left for a manual resolution.

### `close <NNN>`

Stops the Serena instance of the root, removes the tree, deletes the merged branch, prunes the
registration. An unmerged branch or uncommitted changes are refused (exit code 2) unless `--force`;
files in `Temp/` are refused unless `--discard-temp`; `--keep-branch` keeps the branch; `--dry-run`
shows the plan. Serena not stopped — exit code 6; proxy not found — a warning and closing continues.

### `accept <NNN>`

`merge` + `close` in one command. `--keep-worktree` stops after the merge, `--discard-temp` is
passed to `close`, `--dry-run` runs the merge checks. `--done` also moves the task file from
`Issues/Review` to `Issues/Done` in the main tree and commits it; the output gets `done=Issues/Done/…`.
If the file is temporarily held open (Windows `Permission denied`), the move is retried for about a
second; if it still fails after the merge and close, the command exits with code 1 and prints the
manual `issues move <NNN> --tree default --to Done`. An empty task folder left in `Issues/Review` is
removed.
`--done` cannot be combined with `--dry-run` or `--keep-worktree` (exit code 1).

### `clean-temp <NNN>`

Removes files older than `--older-than <days>` (default 7) from the `Temp` of the found tree. Only
the `Temp` directory of that tree is touched. `status` warns when the `Temp` of a tree is larger
than 100 MB.

### `prune`

Runs `git worktree prune` for registrations of manually removed trees and `serena-mcp-proxy prune`
for instances of dead roots. `--dry-run` shows what would be removed. Exit code 0 — done or nothing
to do; 6 — the proxy is not available or failed.

## Exit codes

| Code | Meaning |
|---|---|
| `0` | done |
| `1` | bad arguments or configuration |
| `2` | a precondition failed (also a conflict or several languages) |
| `3` | task or worktree not found |
| `4` | git failure |
| `5` | the build failed |
| `6` | Serena was not stopped |

## Update and uninstall

```bash
dotnet tool update -g IssueWorktree
dotnet tool uninstall -g IssueWorktree
```

## Build from source

```bash
dotnet build IssueWorktree.slnx -c Release
dotnet test --project tests/IssueWorktree.Tests/IssueWorktree.Tests.csproj -c Release
dotnet pack src/IssueWorktree/IssueWorktree.csproj -c Release -o nupkg
```

If your machine defines the `PLATFORM` environment variable, clear it before building.

## License

MIT. See [LICENSE](https://github.com/usikpavel/issue-worktree/blob/v0.1.2/LICENSE).
