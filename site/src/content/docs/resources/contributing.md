---
title: "Contributing"
---

PolyInstall welcomes focused issues, documentation improvements, tests, and implementation changes that keep the manifest contract, generated schema, CLI behaviour, and runtime behaviour aligned.

## Report an issue

Open a GitHub issue with the PolyInstall version, host OS, target OS, manifest excerpt, command output, and the smallest payload structure that reproduces the problem.

## Open a pull request

Create a branch from `master`, keep the change focused, add tests for behavioural changes, and update docs, examples, or schema files when the manifest surface changes.

## Contributor workflow

```bash
git clone https://github.com/bolorundurowb/PolyInstall.git
cd PolyInstall

dotnet restore src/PolyInstall.slnx
dotnet build src/PolyInstall.slnx -c Release --no-restore
dotnet test src/PolyInstall.slnx -c Release --no-build --verbosity normal

# Stubs for a local smoke test (repeat per RID you target)
dotnet publish src/PolyInstall.Runtime/PolyInstall.Runtime.csproj -c Release -r linux-x64 -o stubs/linux-x64
dotnet publish src/PolyInstall.Runtime.Silent/PolyInstall.Runtime.Silent.csproj -c Release -r linux-x64 -o stubs/linux-x64

dotnet run --project src/PolyInstall.Cli/PolyInstall.Cli.csproj -- validate examples/polyinstall.sample.yaml --base examples
dotnet run --project src/PolyInstall.Cli/PolyInstall.Cli.csproj -- build examples/polyinstall.sample.yaml --base examples --stubs stubs
```

**When changing manifest models** Regenerate `schema/v1.json` with `dotnet run --project src/PolyInstall.SchemaGen/PolyInstall.SchemaGen.csproj` and commit the schema update with the related code. Copy the regenerated file to this site's `schema/v1.json` as well, because that is the URL manifests reference.

**House style** Docs, diagnostics, UI copy, and commit messages use Nigerian English (British spelling: _behaviour_, _colour_, _cancelled_). Keep `PolyInstall.Core` dependency-free, keep platform checks behind the platform abstraction layer, and report the stub size impact of any change that touches the runtime. See [AGENTS.md](https://github.com/bolorundurowb/PolyInstall/blob/master/AGENTS.md) and [CONTRIBUTING.md](https://github.com/bolorundurowb/PolyInstall/blob/master/CONTRIBUTING.md).
