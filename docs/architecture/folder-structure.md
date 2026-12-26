# Methi Platform — Folder Structure

> The repository layout **as it is today** (scaffold, plus browsing restaurants, signing in, and placing and
> paying for an order). The approved design it is moving towards is in
> [target-architecture.md](target-architecture.md).

```
methi-app/                               ← repository root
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
│   ├── pre-commit                       ← blocks commits to main, then npx lint-staged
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
│       ├── build.yml                    ← formatting, build, tests, coverage, lint and workflow checks
│       ├── docker.yml                   ← Docker image builds
│       ├── sonar.yml                    ← SonarQube Cloud analysis
│       ├── api-breaking-changes.yml     ← breaking changes need a new contract version
│       └── zap.yml                      ← weekly security scan of the gateway
│
├── api/                                 ← contract-first OpenAPI files, one per service, and AsyncAPI
│
├── backend/                             ← .NET 10 solution
│   ├── .dockerignore                    ← used by every image build (context is backend/)
│   ├── Methi.slnx
│   ├── Directory.Build.props
│   ├── Directory.Packages.props
│   ├── coverage.runsettings             ← leaves generated code out of coverage
│   ├── dotnet-tools.json                ← EF Core, ReportGenerator and the SonarQube scanner
│   │
│   ├── src/
│   │   ├── Methi.Gateway/               ← API Gateway (HTTPS port 5001; 5000 redirects)
│   │   │   ├── Methi.Gateway.csproj
│   │   │   ├── Program.cs
│   │   │   ├── Auth/                    ← sign-in, sessions, tokens and CSRF protection
│   │   │   ├── Dockerfile
│   │   │   ├── Properties/launchSettings.json
│   │   │   ├── appsettings.json
│   │   │   └── appsettings.Development.json
│   │   ├── Methi.Services.Catalog/      ← port 5002
│   │   │   ├── Data/                    ← DbContext, table setup and migrations
│   │   │   ├── Restaurants/             ← entities, opening rule and endpoints
│   │   │   ├── Administration/          ← the administrator's changes
│   │   │   └── Publishing/              ← sends the whole catalog again
│   │   ├── Methi.Services.Ordering/     ← port 5003
│   │   │   ├── Baskets/  Orders/        ← endpoints, checkout, handlers and time limits
│   │   │   ├── MenuCopy/                ← Ordering's copy of menus and prices
│   │   │   ├── Customers/               ← who may order
│   │   │   └── Data/                    ← DbContext and migrations
│   │   ├── Methi.Services.Payment/      ← port 5004
│   │   │   ├── Payments/  Provider/     ← holds and releases money; the pretend provider
│   │   │   └── Data/                    ← DbContext and migrations
│   │   ├── Methi.Services.Notification/ ← port 5005
│   │   ├── Methi.Services.Delivery/     ← port 5006
│   │   ├── Methi.Messaging/             ← messages, outbox, inbox, retries and dead letters
│   │   └── Methi.Shared/                ← class library for technical code (no Dockerfile)
│   │
│   └── tests/
│       ├── Methi.<name>.Tests/                       ← unit tests, without Docker
│       ├── Methi.Gateway.IntegrationTests/           ← uses real Keycloak and Redis containers
│       ├── Methi.<name>.IntegrationTests/            ← use real SQL Server and RabbitMQ containers
│       └── Methi.Saga.IntegrationTests/              ← Ordering and Payment together, with failures
│
├── e2e/                                 ← Playwright E2E tests in C# (not part of Methi.slnx)
│   ├── Methi.E2E.csproj
│   ├── Tests/                           ← one file per user journey
│   └── PageObjects/                     ← page object models
│
├── frontend/                            ← Angular 22 + Material Design 3
│   └── methi-app/
│       ├── angular.json
│       ├── eslint.config.js
│       ├── package.json
│       ├── proxy.conf.json              ← the dev server sends /api to the gateway
│       ├── tsconfig.json
│       ├── public/
│       └── src/
│           ├── main.ts
│           ├── index.html
│           ├── styles.scss
│           ├── styles/_theme.scss       ← M3 custom theme
│           └── app/
│               ├── app.ts               ← root component (app.html, app.scss)
│               ├── app.config.ts        ← providers (standalone-first)
│               ├── app.routes.ts        ← lazy-loaded feature routes
│               ├── core/                ← session, guards and interceptors
│               ├── shared/              ← standalone shared components
│               │   ├── header/          ← navigation and sign-in actions
│               │   ├── no-access/       ← page for a role the user does not have
│               │   ├── sign-in-problem/ ← page when signing in fails
│               │   └── request-status/  ← loading and error states, single retry
│               └── features/
│                   ├── restaurants/     ← list and restaurant pages
│                   ├── basket/          ← basket page and "Add to basket"
│                   ├── checkout/        ← delivery details and placing the order
│                   ├── orders/          ← the customer's orders
│                   ├── delivery/
│                   ├── admin/
│                   └── profile/
│
├── infra/
│   ├── docker/
│   │   ├── docker-compose.yml           ← all services; observability is a profile
│   │   ├── docker-compose.override.yml  ← dev overrides
│   │   ├── rabbitmq/definitions.json
│   │   ├── keycloak/methi-realm.json    ← realm, client, roles and sample accounts
│   │   ├── certs/                       ← this machine's certificate (not in Git)
│   │   └── sql/                         ← creates the databases, and the Catalog sample data
│   ├── k8s/                             ← namespace, deployments, services, ingress
│   └── observability/                   ← Prometheus, Grafana and Jaeger config
│
├── load/                                ← k6 load tests
│
├── postman/                             ← API collections and local environment
│
├── scripts/                             ← dev automation (PowerShell)
│   ├── setup.ps1                        ← first-time environment setup
│   ├── setup-sign-in.ps1                ← HTTPS certificate and local secrets
│   ├── seed-db.ps1                      ← loads the sample restaurants
│   └── reset.ps1                        ← remove containers and data, then restart
│
├── docs/
│   ├── README.md
│   ├── product-vision.md
│   ├── architecture/                    ← target design, ADRs, flows/, this file
│   └── prompts/                         ← prompts used in Spec Kit planning
│
└── specs/                               ← Spec Kit feature specifications
    ├── 001-folder-structure-scaffolding/
    ├── 002-browse-restaurants/
    ├── 003-sign-in/
    └── 004-place-and-pay-order/
```

## Port Assignments

| Service               | Port  |
| --------------------- | ----- |
| Angular Dev Server    | 4200  |
| API Gateway (HTTPS)   | 5001  |
| Redirect to HTTPS     | 5000  |
| Keycloak (HTTPS)      | 8443  |
| Catalog Service       | 5002  |
| Ordering Service      | 5003  |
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
cd backend && dotnet build Methi.slnx

# Run all backend tests
cd backend && dotnet test Methi.slnx

# Build the E2E tests
dotnet build e2e/Methi.E2E.csproj

# Once per machine: the HTTPS certificate and local secrets
./scripts/setup-sign-in.ps1

# Start core infrastructure (SQL Server, RabbitMQ, Keycloak, Redis, services)
cd infra/docker && docker compose up -d

# Start with the observability stack
cd infra/docker && docker compose --profile observability up -d

# Start the Angular dev server
cd frontend/methi-app && npm start
```
