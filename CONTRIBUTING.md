# Contributing

You need the .NET 10 SDK, Docker and, for the browser tests, Google Chrome. The [README](README.md) describes how to run the application and [docs/testing.md](docs/testing.md) the tests.

```bash
dotnet tool restore
dotnet restore Skycamp.slnx
dotnet build Skycamp.slnx
dotnet test --solution Skycamp.slnx --filter-not-trait Category=EndToEnd
dotnet test --project tests/Skycamp.EndToEndTests
dotnet format Skycamp.slnx --verify-no-changes
```

- Branch from `main` as `feature/`, `fix/`, `chore/`, `test/` or `docs/` followed by a short name.
- Builds treat warnings as errors. Suppress a rule only where it applies and say why.
- Package versions live in `Directory.Packages.props`. Commit the updated `packages.lock.json` files with any package change.
- Dependabot does not update the lock files of every project that gets a package through a reference, and the restore in CI then fails with NU1004. Run `dotnet restore Skycamp.slnx --force-evaluate` on its branch and push the lock files.
- Add an EF Core migration when the model changes:

  ```bash
  dotnet ef migrations add <Name> --project src/Skycamp.ApiService
  ```

  CI fails when the model and the last migration differ.
- When the API changes on purpose, update `src/Skycamp.ApiService/openapi/v1.json` as described in [docs/testing.md](docs/testing.md#changing-the-openapi-document).
- Record a decision that others would otherwise question in `docs/adr`, and update the documentation that a change makes wrong.
- Tests must run without secrets or cloud services.
