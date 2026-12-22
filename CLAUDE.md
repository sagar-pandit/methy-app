# Methy

Learning project: .NET 10 microservices backend, Angular frontend. Project rules:

@.specify/memory/constitution.md

If the constitution's versions or tools disagree with the project files (`package.json`, `*.csproj`), the project files are current.

## Build

```sh
dotnet build backend/Methy.slnx
dotnet build e2e/Methy.E2E.csproj   # not part of Methy.slnx, build it separately
cd frontend/methy-app && npm run build
```

## Spec Kit

New features go through these skills, in order:

`/speckit-specify` → `/speckit-clarify` → `/speckit-plan` → `/speckit-tasks` → `/speckit-analyze` → `/speckit-implement`

Specs live in `specs/<number>-<name>/`. `.specify/feature.json` points to the active one.
