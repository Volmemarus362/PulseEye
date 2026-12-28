## Summary

<!-- What does this PR change, and why? Link the issue if one exists: Fixes #123 -->

## Type of change

- [ ] Bug fix
- [ ] New feature
- [ ] Documentation / repository metadata
- [ ] Build / CI / packaging
- [ ] Refactoring (no intended behavior change)

## How it was tested

- [ ] `dotnet build .\PulseEye.csproj -c Release -r win-x64`
- [ ] `dotnet run --project .\tests\UpdaterTests\UpdaterTests.csproj -c Release -- --offline`
- [ ] `dotnet run --project .\tests\FeatureTests\FeatureTests.csproj -c Release`
- [ ] Documentation / YAML checked (links, screenshots render in GitHub preview)
- [ ] Manual checks (describe below; include screenshots for UI changes)

<!-- Notes, environment, hardware (CPU/GPU/Windows), anything not covered by the checklists -->

## Checklist

- [ ] I read [CONTRIBUTING.md](../CONTRIBUTING.md) and [SECURITY.md](../SECURITY.md).
- [ ] User-visible strings are localized for all 10 languages; placeholders match.
- [ ] Behavior and user-facing setup changes are reflected in README.md, README.en.md and README.zh.md.
- [ ] No build artifacts (`publish/`, `dist/`, `bin/`, `obj/`, `.uitest/`) or unrelated reformatting.
- [ ] I did not bump the version, edit published releases/tags or edit `RELEASE_NOTES.md` for an already released version (maintainer release PRs excepted).
