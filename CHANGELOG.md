# Changelog

## 0.1.0 - 2026-12-21

- First public release: the `issue-worktree` CLI for task worktrees (`status`, `path`, `prune`,
  `start`, `sync`, `merge`, `accept`, `close`, `clean-temp`).
- Language profiles and `worktree.projects` in `.solodotnetharness/harness.json`; build statuses
  `ok`, `partial-com`, `failed`, `not-needed`, `skipped` with a warning.
- Repository root by `--repo`, `WORKTREE_REPO`, the current directory upward to `.git`, and the
  executable directory; local settings outside the package in `%LOCALAPPDATA%\issue-worktree`.
- Windows and Linux support; CI on both systems.
