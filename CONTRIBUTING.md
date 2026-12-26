# Contributing to Methi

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

# Once per machine: the HTTPS certificate and local secrets that the next commands need
./scripts/setup-sign-in.ps1

# Formatting
npm run format:check                                     # Fix with: npm run format

# Backend
dotnet build backend/Methi.slnx                          # Zero errors, zero warnings
dotnet test backend/Methi.slnx                           # All tests pass; needs Docker running
dotnet format backend/Methi.slnx --verify-no-changes     # No formatting issues
dotnet format e2e/Methi.E2E.csproj --verify-no-changes

# Frontend
npm --prefix frontend/methi-app run build                # Builds without errors
npm --prefix frontend/methi-app run lint                 # ESLint passes
npm --prefix frontend/methi-app test -- --watch=false --coverage   # Tests pass, at least 70% line coverage

# End-to-end and accessibility (start the stack with a raised request limit, then the frontend)
$env:RateLimit__PermitLimit = 1000000
docker compose --project-directory infra/docker up -d --build --wait
npm --prefix frontend/methi-app start                     # In a second terminal
dotnet test e2e/Methi.E2E.csproj

# GitHub Actions workflows
docker run --rm -v "${PWD}:/repo" -w /repo rhysd/actionlint:1.7.12   # No workflow errors

# API contracts
docker run --rm -v "${PWD}:/repo" -w /repo stoplight/spectral:6.17.1 lint "api/*.{openapi,asyncapi}.yml" --fail-severity=warn

# Docker
docker compose -f infra/docker/docker-compose.yml build  # All service and migration images build

# Kubernetes files
docker run --rm -v "${PWD}:/repo" -w /repo ghcr.io/yannh/kubeconform:v0.8.0 -strict -summary infra/k8s
```

The integration tests start their own containers (SQL Server and RabbitMQ for the services, Keycloak and
Redis for the gateway), so they need Docker but not the local stack. CI does not run the end-to-end tests.

After changing `infra/docker/keycloak/methi-realm.json`, run `./scripts/reset.ps1`: Keycloak imports the
realm only when it does not exist yet. Never commit `infra/docker/.env` or `infra/docker/certs/`.

CI runs these checks on every pull request. It also fails if backend line coverage, across all test
projects, is below 70%.

SonarQube Cloud also analyses each pull request, except those from Dependabot and forks, which cannot read
its token. It reports bugs, security issues, duplication and the coverage of new code.

Breaking changes to the contracts in `api/` fail a pull request unless `info.version` goes up: a new major
version, or a new minor version while the contract is still 0.x.

**No TODO items** may be merged without a linked GitHub issue number.

## Running the Full Local Stack

See [README.md](README.md) for the quick-start guide, or [scripts/setup.ps1](scripts/setup.ps1) for the automated setup script.
