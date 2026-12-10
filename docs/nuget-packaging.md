# NuGet Packaging and Publishing (Cross-Platform)

This repository now supports cross-platform NuGet packaging and publishing with `dotnet` CLI scripts.

## Local packaging

```bash
./scripts/nuget-pack.sh
```

Output packages are written to `artifacts/nuget`.

Optional flags:

```bash
./scripts/nuget-pack.sh --package-version 0.12.1-beta
./scripts/nuget-pack.sh --dry-run
./scripts/nuget-pack.sh --fail-on-missing
```

`nuget-pack.sh` resolves package targets by discovering SDK-style `src/**/*.csproj` projects where `IsPackable=true`, and filtering by package id prefix (`Transformalize` by default).

## Local publishing

Publish to NuGet.org:

```bash
export NUGET_API_KEY="<token>"
./scripts/nuget-push.sh --source nuget --api-key-env NUGET_API_KEY
```

Publish to MyGet:

```bash
export MYGET_API_KEY="<token>"
./scripts/nuget-push.sh --source myget --api-key-env MYGET_API_KEY
```

Dry run:

```bash
./scripts/nuget-push.sh --source nuget --dry-run
```

## GitHub Actions (manual)

Workflow: `.github/workflows/nuget-publish.yml`

Required repository secrets:

- `NUGET_API_KEY` for NuGet.org publishing
- `MYGET_API_KEY` for MyGet publishing

Run the **NuGet Publish** workflow manually and select:

- whether to publish to NuGet.org
- whether to publish to MyGet

The workflow reads the package versions from the projects and always uploads generated `.nupkg` files as artifacts. Turn off both publishing options to produce artifacts for local testing.

## 2.0 preview packages

Pack the preview to its own directory and use that directory as a local NuGet source for downstream testing. All Transformalize dependencies within the preview package set should resolve to `2.0.0-preview.1`.

```bash
./scripts/nuget-pack.sh --output-dir artifacts/nuget/2.0.0-preview.1
```

See the [2.0 async migration guide](async-streaming-migration.md) for the API changes.

## Keep preview packages separate

```bash
./scripts/nuget-pack.sh --output-dir artifacts/nuget/2.0.0-preview.1 &&
  ./scripts/nuget-push.sh --package-dir artifacts/nuget/2.0.0-preview.1 \
    --source nuget --api-key-env NUGET_API_KEY
```

## 1.5.0 streaming release

The 1.5.0 streaming release aligned package versions across providers and Autofac wrappers. See the [historical migration guide](async-streaming-migration.md#historical-150-migration-guide) for the opt-in API used in 1.5.x.

To keep this release separate from older local packages:

```bash
./scripts/nuget-pack.sh --output-dir artifacts/nuget/1.5.0
./scripts/nuget-push.sh --package-dir artifacts/nuget/1.5.0 --source nuget --api-key-env NUGET_API_KEY --dry-run
```

Remove `--dry-run` when ready to publish.
