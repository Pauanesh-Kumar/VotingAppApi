# VotingApp API

A secure, concurrency-safe voting back end built with **ASP.NET Core Minimal APIs (Application Programming Interfaces)**, **MediatR**, **FluentValidation**, **Entity Framework Core (EF Core)** and **SQL Server**.

It exposes a small REST (Representational State Transfer) API to manage **voters** and **candidates** and to **cast votes**, while guaranteeing that **one voter can vote only once** and that **vote counts stay correct under concurrent requests**.

> Companion front end: [VotingAppWeb](https://github.com/Pauanesh-Kumar/VotingAppWeb) (Angular).
> Deep-dive: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

---

## 1. Table of contents

1. [Overview](#2-overview)
2. [Tech stack](#3-tech-stack)
3. [Architecture at a glance](#4-architecture-at-a-glance)
4. [REST API reference](#5-rest-api-reference)
5. [Domain model](#6-domain-model)
6. [Project structure](#7-project-structure)
7. [Getting started (PowerShell)](#8-getting-started-powershell)
8. [Configuration](#9-configuration)
9. [Data integrity and concurrency](#10-data-integrity-and-concurrency)
10. [Logging and error handling](#11-logging-and-error-handling)
11. [Known issues and roadmap](#12-known-issues-and-roadmap)

---

## 2. Overview

| Item | Description |
|---|---|
| **Problem** | Online voting needs strict rules: no double voting, correct tallies, and safe behaviour when many people vote at the same moment. |
| **Solution** | Each use case (for example *Cast Vote*) is a self-contained **vertical slice** handled through MediatR. Integrity is enforced twice: in code (transaction + `rowversion`) and in the database (unique index on `Votes.VoterId`). |
| **Use cases** | Manage voters, manage candidates, cast a vote, read live tallies (polled by the front end). |

---

## 3. Tech stack

| Layer | Technology | Version (from `VotingApp.csproj`) | Purpose |
|---|---|---|---|
| Runtime / SDK (Software Development Kit) | .NET | `net9.0` | Hosting platform |
| Web framework | ASP.NET Core Minimal APIs | 9.x | HTTP (Hypertext Transfer Protocol) endpoints |
| Mediator / CQRS (Command Query Responsibility Segregation) | MediatR | 14.0.0 | Decouples endpoints from handlers, pipeline behaviours |
| Validation | FluentValidation (+ DI extensions) | 12.1.1 | Declarative request validation |
| ORM (Object-Relational Mapper) | Entity Framework Core + SqlServer provider | 9.0.11 | Data access and migrations |
| Database | Microsoft SQL Server | 2022 (Express used in dev) | Relational storage |
| Logging | Serilog.AspNetCore, Sinks: Console, File | 10.0.0 / 6.1.1 | Structured logs, rolling daily file |
| API docs | Swashbuckle.AspNetCore (Swagger / OpenAPI) | 9.0.5 | Interactive API documentation |
| Cross-cutting | CORS (Cross-Origin Resource Sharing), `IMemoryCache` | built-in | Browser access, reserved for caching |

---

## 4. Architecture at a glance

```mermaid
flowchart LR
    SPA["Angular SPA<br/>VotingAppWeb"] -->|"HTTPS + JSON"| EP["Minimal API endpoints<br/>/api/voters, /api/candidates, /api/votes"]
    EP -->|"mediator.Send"| PIPE["MediatR pipeline<br/>Validation then Concurrency"]
    PIPE --> H["Feature handlers<br/>vertical slices"]
    H -->|"EF Core"| DB[("SQL Server<br/>ElectionVotingDB")]
    H -.->|"ILogger"| LOG["Serilog<br/>Console + rolling file"]
```

Key ideas:

- **Vertical Slice Architecture**: one file per use case (`Command`/`Query` + optional `Validator` + `Handler`).
- **CQRS-style messaging** through MediatR: endpoints only translate HTTP to a message.
- **Pipeline behaviours** add validation and concurrency handling once, for every request.
- **Optimistic concurrency** through SQL Server `rowversion`.

Full diagrams (sequence, entity-relationship, pipeline, deployment) are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

---

## 5. REST API reference

Base URL (development): `https://localhost:7097` or `http://localhost:5020`. Swagger UI: `/swagger`.

| Method | Route | Request body | Success response |
|---|---|---|---|
| GET | `/api/voters` | none | `200` list of voters (ordered by name) |
| POST | `/api/voters` | `{ "name": "Asha" }` | `201` `{ "id": 1 }` |
| PUT | `/api/voters/{id}` | `{ "id": 1, "voterName": "Asha K" }` | `204` |
| DELETE | `/api/voters/{id}` | none | `204` |
| GET | `/api/candidates` | none | `200` list of candidates (ordered by name) |
| POST | `/api/candidates` | `{ "name": "Candidate A" }` | `201` `{ "id": 1 }` |
| PUT | `/api/candidates/{id}` | `{ "id": 1, "candidateName": "Candidate B" }` | `204` |
| DELETE | `/api/candidates/{id}` | none | `204` |
| POST | `/api/votes` | `{ "voterId": 1, "candidateId": 2 }` | `200` `{ "message": "Vote cast successfully." }` |
| GET | `/` | none | redirect to `/swagger` |
| GET | `/test` | none | health text: `API is running correctly!` |

Rules enforced by the handlers:

- `name` is required and at most 100 characters (create operations).
- A voter who **already voted** cannot vote again.
- A voter or candidate **with existing votes cannot be deleted**.
- `id` in the URL must equal `id` in the body for `PUT`, otherwise `400`.

---

## 6. Domain model

```mermaid
erDiagram
    VOTERS ||--o| VOTES : "casts at most one"
    CANDIDATES ||--o{ VOTES : "receives"
    VOTERS {
        int Id PK
        varchar100 Name UK
        bit HasVoted
        rowversion RowVersion
    }
    CANDIDATES {
        int Id PK
        varchar100 Name UK
        int VoteCount
        rowversion RowVersion
    }
    VOTES {
        int Id PK
        int VoterId UK
        int CandidateId
        datetime2 Timestamp
    }
```

> The relationships are **logical**. The initial migration does not create foreign key constraints (see [roadmap](#12-known-issues-and-roadmap)).

---

## 7. Project structure

```text
VotingAppApi/
├── VotingAppApi.slnx
└── VotingApp/
    ├── Program.cs                      # Composition root: DI, middleware, endpoints
    ├── Core/
    │   └── Entities/                   # Voter, Candidate, Vote
    ├── Feature/                        # Vertical slices (one file per use case)
    │   ├── CastVote/                   # CastVote.cs
    │   ├── ManageCandidates/           # Create / Get / Update / Delete
    │   └── ManageVoters/               # Create / Get / Update / Delete
    ├── Infrastructure/
    │   └── Data/VotingDbContext.cs     # EF Core context and model configuration
    ├── Shared/
    │   ├── Behaviours/                 # ValidationBehavior, ConcurrencyBehaviour
    │   └── Extensions/                 # EndpointExtessions.cs (route mapping)
    ├── Migrations/                     # EF Core migrations (InitialCreate)
    └── Properties/launchSettings.json  # http://localhost:5020, https://localhost:7097
```

---

## 8. Getting started (PowerShell)

### Step 1: Prerequisites

- .NET SDK matching `net9.0` (or newer if you retarget, see [roadmap](#12-known-issues-and-roadmap))
- SQL Server (Express, LocalDB or full edition)
- EF Core CLI tool

```powershell
dotnet --list-sdks
dotnet tool install --global dotnet-ef   # or: dotnet tool update --global dotnet-ef
```

### Step 2: Clone

```powershell
git clone https://github.com/Pauanesh-Kumar/VotingAppApi.git
Set-Location .\VotingAppApi
```

### Step 3: Provide the connection string safely (do not commit credentials)

```powershell
Set-Location .\VotingApp
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DatabaseConnection" "Server=localhost\SQLEXPRESS;Database=ElectionVotingDB;Trusted_Connection=True;TrustServerCertificate=True;"
```

### Step 4: Create the database

```powershell
dotnet ef database update --project .\VotingApp.csproj
```

### Step 5: Run

```powershell
dotnet run --launch-profile https
```

Open `https://localhost:7097/swagger`.

### Step 6: Quick smoke test

```powershell
Invoke-RestMethod -Method Post -Uri "https://localhost:7097/api/voters" `
  -ContentType "application/json" -Body '{"name":"Asha"}'

Invoke-RestMethod -Method Post -Uri "https://localhost:7097/api/candidates" `
  -ContentType "application/json" -Body '{"name":"Candidate A"}'

Invoke-RestMethod -Method Post -Uri "https://localhost:7097/api/votes" `
  -ContentType "application/json" -Body '{"voterId":1,"candidateId":1}'
```

---

## 9. Configuration

| Key | Where | Description |
|---|---|---|
| `ConnectionStrings:DatabaseConnection` | user-secrets or environment variable `ConnectionStrings__DatabaseConnection` | SQL Server connection string |
| `Serilog` section | `appsettings*.json` | Extra Serilog configuration (read through `ReadFrom.Configuration`) |
| `ASPNETCORE_ENVIRONMENT` | `launchSettings.json` | `Development` enables Swagger |
| CORS policy `AllowAll` | `Program.cs` | Currently any origin, method and header |

Environment variable example (PowerShell):

```powershell
$env:ConnectionStrings__DatabaseConnection = "Server=...;Database=ElectionVotingDB;..."
```

---

## 10. Data integrity and concurrency

| Mechanism | Where | Protects against |
|---|---|---|
| Unique index `IX_Votes_VoterId` | `VotingDbContext` | Double voting, enforced by the database even if code has a race |
| `rowversion` on `Voter` and `Candidate` | Entities + `IsRowVersion()` | Lost updates on `HasVoted` and `VoteCount` |
| Explicit transaction in `CastVote.Handler` | `CastVote.cs` | Partial writes (voter flag, counter and vote row commit together) |
| `ConcurrencyBehaviour` | MediatR pipeline | Logs `DbUpdateConcurrencyException` and surfaces a retry message |
| Unique index on `Name` | Voters, Candidates | Duplicate names |

---

## 11. Logging and error handling

- **Serilog** writes to the console and to `Logs/voting-<date>.txt` (rolling daily).
- Every handler logs a structured message (for example `Created new voter with ID {VoterId}`).
- A global `UseExceptionHandler` returns HTTP `500` with `{ "error": "<message>" }` and logs the exception.

---

## 12. Known issues and roadmap

The items below were found while reading the code. They are listed so they can be fixed deliberately.

### Security (fix first)

| # | Finding | Recommended action |
|---|---|---|
| 1 | `appsettings.json` and `appsettings.Development.json` contain a SQL Server connection string with the `sa` login and its password, and they are committed to Git history. | **Rotate the password now**, stop using `sa`, move secrets to user-secrets or environment variables, and clean history if the repository is public (`git filter-repo`). |
| 2 | CORS policy allows any origin. | Restrict to the front-end origin (for example `http://localhost:4200`). |
| 3 | No authentication or authorization. | Add JWT (JSON Web Token) bearer authentication and role-based policies for admin endpoints. |
| 4 | Global exception handler returns `err.Message` to callers. | Return RFC 9457 `ProblemDetails` without internal messages. |

### Correctness

| # | Finding | Recommended action |
|---|---|---|
| 5 | PUT contract mismatch: handlers expect `candidateName` / `voterName`, while the Angular client sends `name`. | Align on `name` in `UpdateCandidate.Command` and `UpdateVoter.Command`. |
| 6 | `UpdateCandidate` resets `VoteCount` to `0`; `UpdateVoter` resets `HasVoted` to `false` (leftover sample logic). | Remove these lines; renaming must not change tallies or voting status. |
| 7 | Not-found and business-rule failures throw generic exceptions, so they return `500`. | Map to `404`, `409` and `400` through a typed exception handler. |
| 8 | `ValidationException` is not mapped to `400`. | Map to `ValidationProblemDetails`. |
| 9 | No validators for `CastVote`, `UpdateVoter`, `UpdateCandidate`. | Add `AbstractValidator<T>` classes. |
| 10 | No foreign keys from `Votes` to `Voters` and `Candidates`. | Add navigation properties and FK constraints through a new migration. |
| 11 | `CastVote` checks `HasVoted` before opening the transaction and calls `SaveChangesAsync()` without the cancellation token. | Move the checks inside the transaction (or use an atomic `UPDATE ... WHERE HasVoted = 0`) and pass `ct`. |

### Modernisation

| # | Item | Notes |
|---|---|---|
| 12 | Upgrade `net9.0` to `net10.0` and C# 14 | Update `TargetFramework`, EF Core and ASP.NET packages to 10.x, then rebuild. |
| 13 | Replace placeholder `VotingApp.http` (`/weatherforecast`) | Document the real routes. |
| 14 | Add automated tests | xUnit + Testcontainers for SQL Server (concurrency tests for `CastVote`). |
| 15 | Add health checks, rate limiting and Dockerfile | `AddHealthChecks()`, `AddRateLimiter()`. |

Upgrade steps (PowerShell):

```powershell
(Get-Content .\VotingApp\VotingApp.csproj) -replace '<TargetFramework>net9.0</TargetFramework>','<TargetFramework>net10.0</TargetFramework>' |
  Set-Content .\VotingApp\VotingApp.csproj
dotnet list .\VotingApp\VotingApp.csproj package --outdated
dotnet build
```

---

## License

No license file is present yet. Add one (for example MIT) if the project is meant to be reused.
