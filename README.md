# Moisson Montréal: donation receipts

[![CI](https://github.com/hack4impact/moisson-project/actions/workflows/ci.yml/badge.svg)](https://github.com/hack4impact/moisson-project/actions/workflows/ci.yml)

Windows application that values the food donations of Moisson Montréal and issues their official tax receipts. Donations come from Business Central or are typed by hand, are valued with a price grid, approved twice, then issued as a PDF.

**Start here:** [handover](docs/handover.md) for the structure, all the documentation and what is left to decide.

**Documentation website:** https://hack4impact.github.io/moisson-project/

## Run it locally

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download). Docker is needed for the database and the integration tests.

To see the app with made-up data, without the API or an account:

```bash
dotnet run --project src/MoissonMontreal.Desktop -- --demo
```

To run everything:

```bash
docker compose up -d                              # PostgreSQL
dotnet run --project src/MoissonMontreal.Api -- migrate --FirstAdminEmail=<your work email>
dotnet run --project src/MoissonMontreal.Api      # http://localhost:5297
dotnet run --project src/MoissonMontreal.Desktop  # sign in with a Moisson Montréal account
```

## Tests

```bash
dotnet test                                       # all tests, Docker must be running
dotnet test --filter "Category!=Integration"      # unit tests only, without Docker
```

Integration tests start their own PostgreSQL 17 container. The CI runs every test on each pull request.

## Code documentation

Each class and method is described by XML comments in the code. `dotnet build` writes them to `MoissonMontreal.Core.xml`, `MoissonMontreal.Api.xml` and `MoissonMontreal.Desktop.xml`, in the `bin` folder of each project, and warns when a public member has no description.

[DocFX](https://dotnet.github.io/docfx/) turns these comments and the pages of `docs` into the [documentation website](https://hack4impact.github.io/moisson-project/), which GitHub Actions publishes again at each push to `main`. To see it on `http://localhost:8080` before a push:

```powershell
./docfx/build.ps1 -Serve
```

## Delivery

| Subject | Page |
| --- | --- |
| Set up the database and install the application | [docs/hosting/deployment.md](docs/hosting/deployment.md) |
| Back up and restore the database | [docs/hosting/backup-restore.md](docs/hosting/backup-restore.md) |
| Build and sign the Windows installer | [docs/deployment/installer.md](docs/deployment/installer.md) |
| Product requirements (French) | [product-requirements.pdf](docs/product/product-requirements.pdf) |
| Guides for the employees (French) | [Utilisation](docs/guides/guide-utilisation.md), [Administration](docs/guides/guide-administration.md) |
