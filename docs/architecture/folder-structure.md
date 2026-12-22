# Methy Platform — Folder Structure

> The repository layout **as it is today** (Phase 1 scaffold). The approved design it is moving
> towards is in [target-architecture.md](target-architecture.md). That design replaces the
> Restaurant service with Catalog, renames Order to Ordering and removes the User service.

```
methy-app/                               ← repository root
├── .editorconfig
├── .env.example
├── .gitattributes
├── .gitignore
├── .lintstagedrc.js                     ← lint-staged config
├── .nvmrc
├── .prettierrc                          ← formatting rules
├── .prettierignore
├── commitlint.config.js                 ← conventional commit rules
├── CLAUDE.md                            ← project rules for Claude Code
├── CONTRIBUTING.md
├── global.json                          ← .NET SDK version
├── LICENSE                              ← MIT
├── package.json                         ← husky, lint-staged, commitlint (devDeps)
├── README.md
│
├── .claude/skills/                      ← Spec Kit skills for Claude Code
├── .specify/                            ← Spec Kit constitution, templates, scripts
├── .husky/
│   ├── pre-commit                       ← npx lint-staged
│   └── commit-msg                       ← npx commitlint --edit $1
├── .vscode/                             ← extensions, settings, launch and task configs
│
├── .github/
│   ├── CODEOWNERS
│   ├── PULL_REQUEST_TEMPLATE.md         ← PR checklist
│   ├── copilot-instructions.md
│   ├── dependabot.yml                   ← dependency updates
│   ├── ISSUE_TEMPLATE/                  ← bug report, feature request
│   ├── agents/                          ← Spec Kit agents for Copilot
│   ├── prompts/                         ← Spec Kit prompts for Copilot
│   └── workflows/
│       ├── build.yml                    ← build, test and lint
│       ├── docker.yml                   ← Docker image builds
│       └── deploy.yml                   ← deployment (placeholder)
│
├── api/                                 ← contract-first OpenAPI stubs, one per service
│
├── backend/                             ← .NET 10 solution
│   ├── .dockerignore                    ← used by every image build (context is backend/)
│   ├── Methy.slnx
│   ├── Directory.Build.props
│   ├── Directory.Packages.props
│   │
│   ├── src/
│   │   ├── Methy.Gateway/               ← API Gateway (port 5000)
│   │   │   ├── Methy.Gateway.csproj
│   │   │   ├── Methy.Gateway.http
│   │   │   ├── Program.cs
│   │   │   ├── Dockerfile
│   │   │   ├── Properties/launchSettings.json
│   │   │   ├── appsettings.json
│   │   │   └── appsettings.Development.json
│   │   ├── Methy.Services.User/         ← port 5001 (same structure as Gateway)
│   │   ├── Methy.Services.Restaurant/   ← port 5002
│   │   ├── Methy.Services.Order/        ← port 5003
│   │   ├── Methy.Services.Payment/      ← port 5004
│   │   ├── Methy.Services.Notification/ ← port 5005
│   │   ├── Methy.Services.Delivery/     ← port 5006
│   │   └── Methy.Shared/                ← class library for technical code (no Dockerfile)
│   │
│   └── tests/                           ← one test project per project in src/
│       └── Methy.<name>.Tests/
│
├── e2e/                                 ← Playwright E2E tests in C# (not part of Methy.slnx)
│   ├── Methy.E2E.csproj
│   ├── Tests/                           ← one file per user journey
│   └── PageObjects/                     ← page object models
│
├── frontend/                            ← Angular 21 + Material Design 3
│   └── methy-app/
│       ├── angular.json
│       ├── eslint.config.js
│       ├── package.json
│       ├── tsconfig.json
│       ├── public/
│       └── src/
│           ├── main.ts
│           ├── index.html
│           ├── styles.scss
│           ├── styles/_theme.scss       ← M3 custom theme
│           ├── environments/
│           └── app/
│               ├── app.ts               ← root component (app.html, app.scss)
│               ├── app.config.ts        ← providers (standalone-first)
│               ├── app.routes.ts        ← lazy-loaded feature routes
│               ├── core/                ← guards and interceptors
│               ├── shared/              ← standalone shared components
│               └── features/
│                   ├── restaurants/
│                   ├── orders/
│                   ├── delivery/
│                   ├── admin/
│                   └── profile/
│
├── infra/
│   ├── docker/
│   │   ├── docker-compose.yml           ← all services; observability is a profile
│   │   ├── docker-compose.override.yml  ← dev overrides
│   │   ├── rabbitmq/definitions.json
│   │   └── sql/init.sql                 ← creates the methy database
│   ├── k8s/                             ← namespace, deployments, services, ingress
│   └── observability/                   ← Prometheus, Grafana and Jaeger config
│
├── postman/                             ← API collections and local environment
│
├── scripts/                             ← dev automation (PowerShell)
│   ├── setup.ps1                        ← first-time environment setup
│   ├── seed-db.ps1                      ← sample data (placeholder)
│   └── reset.ps1                        ← remove containers and data, then restart
│
├── docs/
│   ├── README.md
│   ├── product-vision.md
│   ├── architecture/                    ← target design, ADRs, flows/, this file
│   ├── guides/                          ← setup and contribution guides
│   └── prompts/                         ← prompts used in Spec Kit planning
│
└── specs/                               ← Spec Kit feature specifications
    └── 001-folder-structure-scaffolding/
```

## Port Assignments

| Service               | Port  |
| --------------------- | ----- |
| Angular Dev Server    | 4200  |
| API Gateway           | 5000  |
| User Service          | 5001  |
| Restaurant Service    | 5002  |
| Order Service         | 5003  |
| Payment Service       | 5004  |
| Notification Service  | 5005  |
| Delivery Service      | 5006  |
| SQL Server            | 1433  |
| RabbitMQ (AMQP)       | 5672  |
| RabbitMQ (Management) | 15672 |
| Prometheus            | 9090  |
| Grafana               | 3000  |
| Jaeger UI             | 16686 |

## Quick Commands

```powershell
# Build all backend projects
cd backend && dotnet build Methy.slnx

# Run all backend tests
cd backend && dotnet test Methy.slnx

# Build the E2E tests
dotnet build e2e/Methy.E2E.csproj

# Start core infrastructure (SQL Server, RabbitMQ, services)
cd infra/docker && docker compose up -d

# Start with the observability stack
cd infra/docker && docker compose --profile observability up -d

# Start the Angular dev server
cd frontend/methy-app && npm start
```
