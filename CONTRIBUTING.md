# Contributing

Thanks for taking the time to contribute.

## Scope

- This repository is the `issue-worktree` tool: git worktrees for tasks stored in the `Issues/` layout.
- Keep one change per pull request; describe the behavior and the test that proves it.
- Add or update tests for behavior changes. A bug fix comes with a test that fails before it.
- Do not include internal task numbers, private paths, or credentials.
- Update `CHANGELOG.md` for user-visible changes.

## Development

Requirements: .NET 10 SDK and `git`.

```bash
dotnet build IssueWorktree.slnx -c Release
dotnet test --project tests/IssueWorktree.Tests/IssueWorktree.Tests.csproj -c Release
```

If your machine defines the `PLATFORM` environment variable, clear it before building.

Packaging:

```bash
dotnet pack src/IssueWorktree/IssueWorktree.csproj -c Release -o nupkg
```

## Pull requests

- Keep changes focused; do not mix refactoring with behavior changes.
- Explain why the change is needed and how it was verified.
- Public text is English; `README.ru.md` is the Russian translation.

## License

By contributing, you agree that your contributions are licensed under the MIT License.
