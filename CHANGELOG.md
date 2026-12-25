# Changelog

## 0.1.3 - 2026-12-25

- `start` and `accept --done` remove empty task folders left after the last task file is moved out of
  `Issues/<queue>/<NNN>/` (all queues of the tree); requires `Issues.Core` 0.1.4.

## 0.1.2 - 2026-12-23

- Base branch is configurable with `baseBranch` in `.solodotnetharness/harness.json`
  (`--base` wins, then `harness.json`, then appsettings, then `dev`).

## 0.1.1 - 2026-12-23

- `accept --done` retries the task file move for about a second when the file is temporarily locked
  (Windows `Permission denied`); if the move still fails after merge and close, the error exits with
  code 1 and prints the exact `issues move <NNN> --tree default --to Done` command.

## 0.1.0 - 2026-12-21

- First public release: the `issue-worktree` CLI for task worktrees (`status`, `path`, `prune`,
  `start`, `sync`, `merge`, `accept`, `close`, `clean-temp`).
- Language profiles and `worktree.projects` in `.solodotnetharness/harness.json`; build statuses
  `ok`, `partial-com`, `failed`, `not-needed`, `skipped` with a warning.
- Repository root by `--repo`, `WORKTREE_REPO`, the current directory upward to `.git`, and the
  executable directory; local settings outside the package in `%LOCALAPPDATA%\issue-worktree`.
- Windows and Linux support; CI on both systems.
