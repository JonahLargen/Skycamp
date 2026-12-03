# Contributing

You need the .NET 10 SDK and Docker. The README covers local configuration.

```bash
dotnet tool restore
dotnet restore Skycamp.slnx
dotnet build Skycamp.slnx
dotnet test --solution Skycamp.slnx
dotnet format Skycamp.slnx --verify-no-changes
```

- Branch from `main` as `feature/`, `fix/`, `chore/`, `test/` or `docs/` followed by a short name.
- Builds treat warnings as errors. Suppress a rule only where it applies and say why.
- Package versions live in `Directory.Packages.props`. Commit the updated `packages.lock.json` files with any package change.
- Add an EF Core migration when the model changes:

  ```bash
  dotnet ef migrations add <Name> --project src/Skycamp.ApiService
  ```

  CI fails when the model and the last migration differ.
- Tests must run without secrets or cloud services.
