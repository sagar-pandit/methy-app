# Contributing to Methy

Thank you for contributing! This guide covers everything you need to get started.

## Branch Naming

| Type          | Pattern                 | Example                     |
| ------------- | ----------------------- | --------------------------- |
| Feature       | `feature/<description>` | `feature/002-user-auth`     |
| Bug fix       | `fix/<description>`     | `fix/health-check-timeout`  |
| Documentation | `docs/<description>`    | `docs/update-api-stubs`     |
| Chore         | `chore/<description>`   | `chore/update-dependencies` |

## Commit Messages

This repo enforces [Conventional Commits](https://www.conventionalcommits.org/) via Husky + commitlint.

**Format**: `<type>(<scope>): <description>`

| Type       | When to use                             |
| ---------- | --------------------------------------- |
| `feat`     | New feature or capability               |
| `fix`      | Bug fix                                 |
| `docs`     | Documentation only                      |
| `chore`    | Tooling, dependencies, config           |
| `refactor` | Code change that isn't a fix or feature |
| `test`     | Adding or updating tests                |
| `ci`       | CI/CD workflow changes                  |

**Examples**:

```
feat(catalog-service): add restaurant search endpoint
fix(docker): correct SQL Server health check command
docs(readme): add troubleshooting section for port conflicts
chore(deps): update @angular/material to 19.2.0
```

## Pull Request Workflow

1. Create a feature branch from `main` (the pre-commit hook blocks commits to `main` itself)
2. Implement your change with atomic commits
3. Ensure all quality gates pass locally (see below)
4. Open a PR — the template will guide you through the checklist
5. Request review from at least one other contributor
6. Squash-merge after approval

## Code Quality Gates

Before opening a PR, all of the following must pass:

```powershell
# Run every command from the repository root

# Formatting
npm run format:check                                     # Fix with: npm run format

# Backend
dotnet build backend/Methy.slnx                          # Zero errors, zero warnings
dotnet test backend/Methy.slnx                           # All tests pass; needs Docker running
dotnet format backend/Methy.slnx --verify-no-changes     # No formatting issues
dotnet format e2e/Methy.E2E.csproj --verify-no-changes

# Frontend
npm --prefix frontend/methy-app run build                # Builds without errors
npm --prefix frontend/methy-app run lint                 # ESLint passes
npm --prefix frontend/methy-app test -- --watch=false --coverage   # Tests pass, at least 70% line coverage

# Accessibility (start the frontend first: npm --prefix frontend/methy-app start)
dotnet test e2e/Methy.E2E.csproj --filter "FullyQualifiedName~AccessibilityTests"

# GitHub Actions workflows
docker run --rm -v "${PWD}:/repo" -w /repo rhysd/actionlint:1.7.12   # No workflow errors

# API contracts
docker run --rm -v "${PWD}:/repo" -w /repo stoplight/spectral:6.17.1 lint "api/*.{openapi,asyncapi}.yml" --fail-severity=warn

# Docker
docker compose -f infra/docker/docker-compose.yml build  # All service and migration images build

# Kubernetes files
docker run --rm -v "${PWD}:/repo" -w /repo ghcr.io/yannh/kubeconform:v0.8.0 -strict -summary infra/k8s
```

The Catalog integration tests start their own SQL Server container, so they need Docker but not the local
stack.

CI runs these checks on every pull request. It also fails if backend line coverage, across all test
projects, is below 70%.

SonarQube Cloud also analyses each pull request, except those from Dependabot and forks, which cannot read
its token. It reports bugs, security issues, duplication and the coverage of new code.

Breaking changes to the contracts in `api/` fail a pull request unless `info.version` goes up: a new major
version, or a new minor version while the contract is still 0.x.

**No TODO items** may be merged without a linked GitHub issue number.

## Running the Full Local Stack

See [README.md](README.md) for the quick-start guide, or [scripts/setup.ps1](scripts/setup.ps1) for the automated setup script.
