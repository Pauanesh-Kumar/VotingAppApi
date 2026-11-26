# VotingApp API: Architecture Document

| Field | Value |
|---|---|
| Component | `VotingAppApi` (back end) |
| Companion | [VotingAppWeb](https://github.com/Pauanesh-Kumar/VotingAppWeb) |
| Style | Vertical Slice Architecture with Clean-Architecture-inspired folders, single deployable project |
| Document status | Describes the code as committed on the `master` branch |

**Abbreviations used** (full forms are also given at first use): API (Application Programming Interface), CQRS (Command Query Responsibility Segregation), CRUD (Create, Read, Update, Delete), DI (Dependency Injection), DTO (Data Transfer Object), EF (Entity Framework), ER (Entity-Relationship), HTTP (Hypertext Transfer Protocol), ORM (Object-Relational Mapper), SPA (Single-Page Application), SQL (Structured Query Language).

---

## 1. System context

**Definition.** The context view shows who talks to the system and which external systems it depends on.

```mermaid
flowchart TB
    User(["Voter / Administrator"])
    subgraph Browser["Browser"]
        SPA["VotingAppWeb<br/>Angular SPA"]
    end
    subgraph Server["Application server"]
        API["VotingApp API<br/>ASP.NET Core"]
        LOGS[("Logs folder<br/>voting-date.txt")]
    end
    DB[("SQL Server<br/>ElectionVotingDB")]

    User --> SPA
    SPA -->|"HTTPS + JSON<br/>CORS: AllowAll"| API
    API -->|"EF Core / TDS"| DB
    API --> LOGS
    Dev(["Developer"]) -->|"Swagger UI /swagger"| API
```

**Explanation.** The browser never talks to SQL Server. All reads and writes go through the API, which is the only place where voting rules are enforced.

---

## 2. Logical architecture

```mermaid
flowchart TB
    subgraph Presentation["Presentation (HTTP edge)"]
        EP["EndpointExtessions.cs<br/>MapVoterEndpoints / MapCandidateEndpoints / MapVoteEndpoints"]
        MW["Middleware: Serilog, ExceptionHandler, HTTPS redirect, CORS, Swagger"]
    end
    subgraph Application["Application (Feature slices)"]
        direction LR
        F1["CastVote"]
        F2["ManageVoters<br/>Create / Get / Update / Delete"]
        F3["ManageCandidates<br/>Create / Get / Update / Delete"]
    end
    subgraph Cross["Shared pipeline"]
        VB["ValidationBehavior"]
        CB["ConcurrencyBehaviour"]
    end
    subgraph Domain["Core (Domain)"]
        EN["Entities: Voter, Candidate, Vote"]
    end
    subgraph Infra["Infrastructure"]
        CTX["VotingDbContext"]
        MIG["Migrations"]
    end
    DB[("SQL Server")]

    MW --> EP --> VB --> CB --> Application
    Application --> EN
    Application --> CTX --> DB
    MIG -.-> DB
```

**Honest assessment.** The folders (`Core`, `Feature`, `Infrastructure`, `Shared`) follow Clean Architecture naming, but handlers call `VotingDbContext` directly and everything lives in one project. That is a pragmatic **Vertical Slice** design. It is *not* yet strict Clean Architecture, where the application layer would depend on abstractions and not on EF Core. A migration path is given in [section 9](#9-evolution-path-to-strict-clean-architecture).

---

## 3. Architectural concepts

Each concept follows the same order: **Definition, Problem, Task, Explanation, Solution, Use case, Code example**.

### 3.1 Vertical Slice Architecture

- **Definition.** Code is organised by feature (use case) instead of by technical layer.
- **Problem.** Layer-first folders (Controllers, Services, Repositories) scatter one use case across many files, so every change touches many places.
- **Task.** Keep every use case small, discoverable and independently changeable.
- **Explanation.** Each slice is a `static` class containing the request record, its validator and its handler.
- **Solution.** `Feature/<UseCase>/<UseCase>.cs`.
- **Use case.** Add *Cast Vote*: only `Feature/CastVote/CastVote.cs` and one route line change.
- **Code example** (from `CreateVoter.cs`):

```csharp
public static class CreateVoter
{
    public record Command(string Name) : IRequest<int>;

    public class CommandValidator : AbstractValidator<Command>
    {
        public CommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
    }

    public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Command, int>
    {
        public async Task<int> Handle(Command request, CancellationToken ct)
        {
            var voter = new Voter { Name = request.Name, HasVoted = false };
            db.Voters.Add(voter);
            await db.SaveChangesAsync(ct);
            return voter.Id;
        }
    }
}
```

### 3.2 Mediator and CQRS-style messaging (MediatR)

- **Definition.** The Mediator pattern routes a request object to exactly one handler, so the sender does not know the receiver.
- **Problem.** Endpoints that contain business logic become large and hard to test.
- **Task.** Make endpoints thin and put cross-cutting logic in one place.
- **Explanation.** Endpoints call `mediator.Send(command)`. Queries (`GetVoters.Query`, `GetCandidates.Query`) use `AsNoTracking()`; commands change state.
- **Solution.** `AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<Program>())`.
- **Use case.** Add logging or validation to *every* request without touching any handler.
- **Code example** (from `EndpointExtessions.cs`):

```csharp
group.MapPost("/", async (CreateVoter.Command command, IMediator mediator) =>
{
    var id = await mediator.Send(command);
    return Results.Created($"/api/voters/{id}", new { id });
});
```

### 3.3 Pipeline behaviours

- **Definition.** A behaviour is middleware that wraps every MediatR handler call.
- **Problem.** Validation and error translation copied into each handler violates DRY (Don't Repeat Yourself).
- **Task.** Run validators and concurrency handling automatically.
- **Explanation.** Behaviours run in **registration order**: `ValidationBehavior` is outermost, then `ConcurrencyBehaviour`, then the handler.
- **Solution.** Two open-generic registrations in `Program.cs`.
- **Use case.** A `CreateVoter` request with an empty name is rejected before the handler runs.
- **Code example:**

```csharp
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ConcurrencyBehaviour<,>));
```

```mermaid
flowchart LR
    REQ["HTTP request"] --> EP["Endpoint"] --> VB["ValidationBehavior<br/>run all IValidator of T"]
    VB -->|"failures"| VEX["throw ValidationException"]
    VB -->|"ok"| CB["ConcurrencyBehaviour<br/>try / catch DbUpdateConcurrencyException"]
    CB --> H["Handler"] --> DB[("SQL Server")]
    VEX --> EH["UseExceptionHandler<br/>500 + JSON error"]
    CB -->|"conflict"| EH
```

### 3.4 Optimistic concurrency and double-vote prevention

- **Definition.** Optimistic concurrency assumes conflicts are rare and detects them at save time with a version column instead of holding locks.
- **Problem.** Two simultaneous requests could both read `HasVoted = false` and both count a vote.
- **Task.** Guarantee exactly one vote per voter and an accurate `VoteCount`.
- **Explanation.** Defence in depth with three layers: (1) `rowversion` concurrency tokens on `Voter` and `Candidate`; (2) one transaction around the three writes; (3) a **unique index on `Votes.VoterId`** as the final database guard.
- **Solution.** See `Candidate.cs`, `Voter.cs`, `VotingDbContext.cs`, `CastVote.cs`.
- **Use case.** Two browser tabs submit the same voter at the same time. One succeeds, the other fails with a concurrency error or a unique-index violation.
- **Code example:**

```csharp
await using var transaction = await db.Database.BeginTransactionAsync(ct);
try
{
    voter.HasVoted = true;
    candidate.VoteCount++;
    db.Votes.Add(new Vote { VoterId = request.VoterId, CandidateId = request.CandidateId });
    await db.SaveChangesAsync();      // rowversion check happens here
    await transaction.CommitAsync();
}
catch { await transaction.RollbackAsync(ct); throw; }
```

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant E as POST /api/votes
    participant V as ValidationBehavior
    participant K as ConcurrencyBehaviour
    participant H as CastVote.Handler
    participant X as VotingDbContext
    participant S as SQL Server

    C->>E: voterId, candidateId
    E->>V: mediator.Send(Command)
    V->>K: next (no validator registered for CastVote)
    K->>H: next
    H->>X: FindAsync(voterId)
    X->>S: SELECT Voters
    alt voter missing or HasVoted
        H-->>C: exception, HTTP 500 (see roadmap)
    else eligible
        H->>X: FindAsync(candidateId)
        H->>S: BEGIN TRANSACTION
        H->>X: HasVoted = true, VoteCount++, add Vote
        X->>S: UPDATE Voters / Candidates WHERE RowVersion = original
        X->>S: INSERT Votes (unique VoterId)
        alt 0 rows updated or unique violation
            S-->>H: concurrency or constraint error
            H->>S: ROLLBACK
            K-->>C: retry message
        else success
            H->>S: COMMIT
            H-->>C: 200 Vote cast successfully
        end
    end
```

### 3.5 Minimal APIs with grouped routes

- **Definition.** Minimal APIs map HTTP routes to lambdas without controllers.
- **Problem.** Controller classes add ceremony for small, message-driven endpoints.
- **Task.** Keep routing compact and tag it for Swagger.
- **Explanation.** `MapGroup("/api/voters").WithTags("Voters")`, with the same pattern for candidates; the vote route is a single `MapPost`.
- **Solution.** Extension methods in `Shared/Extensions/EndpointExtessions.cs`, called from `Program.cs`.
- **Use case.** Add a results endpoint by adding one `Map*` method and one query slice.
- **Code example:**

```csharp
app.MapVoterEndpoints();
app.MapCandidateEndpoints();
app.MapVoteEndpoints();
```

---

## 4. Data architecture

```mermaid
erDiagram
    VOTERS ||--o| VOTES : "casts at most one"
    CANDIDATES ||--o{ VOTES : "receives"
    VOTERS {
        int Id PK
        varchar100 Name UK
        bit HasVoted "default 0"
        rowversion RowVersion "concurrency token"
    }
    CANDIDATES {
        int Id PK
        varchar100 Name UK
        int VoteCount "default 0"
        rowversion RowVersion "concurrency token"
    }
    VOTES {
        int Id PK
        int VoterId UK "one vote per voter"
        int CandidateId "indexed"
        datetime2 Timestamp "default GETUTCDATE()"
    }
```

| Index | Table | Type | Purpose |
|---|---|---|---|
| `IX_Voter_Name` | Voters | Unique | No duplicate voter names |
| `IX_Candidate_Name` | Candidates | Unique | No duplicate candidate names |
| `IX_Votes_VoterId` | Votes | Unique | **Prevents double voting** |
| `IX_Votes_CandidateId` | Votes | Non-unique | Fast tally per candidate |
| `IX_Votes_Timestamp` | Votes | Non-unique | Time-range reporting |

Notes:

- `Name` columns are `varchar(100)`, so non-ASCII (Unicode) names such as Devanagari text would not be stored correctly. Prefer `nvarchar(100)` if multilingual names are needed.
- No foreign key constraints exist in `InitialCreate`; referential integrity is enforced only in code.
- `VotingDbContext` declares the `Votes` indexes twice (inside `Entity<Vote>(...)` and again outside). EF merges them, but the duplicates can be removed.

---

## 5. Cross-cutting concerns

| Concern | Implementation | Observation |
|---|---|---|
| Logging | Serilog: console + `Logs/voting-.txt` rolling daily; overrides through `ReadFrom.Configuration` | Structured templates in handlers |
| Validation | FluentValidation through `ValidationBehavior` | Only `CreateVoter` and `CreateCandidate` have validators |
| Error handling | `UseExceptionHandler` returns `500` + `{ error }` | All failures are `500`; message is exposed |
| API docs | Swashbuckle, enabled in Development, UI at `/swagger` | `CustomSchemaIds` uses full type names |
| CORS | Policy `AllowAll` | Restrict in production |
| Caching | `AddMemoryCache()` registered | Not used yet |
| Configuration | `appsettings*.json` | Contains a committed credential (see README section 12) |

---

## 6. Request lifecycle (all endpoints)

1. Serilog request logging and the global exception handler wrap the pipeline.
2. HTTPS redirection and the `AllowAll` CORS policy run.
3. Routing selects a Minimal API endpoint and binds JSON into a `Command` or `Query` record.
4. `mediator.Send` enters `ValidationBehavior`, then `ConcurrencyBehaviour`.
5. The handler uses `VotingDbContext` (scoped lifetime) and writes structured logs.
6. The endpoint maps the result to `200`, `201` or `204`; unhandled exceptions become `500`.

---

## 7. Deployment view (current development setup)

```mermaid
flowchart LR
    subgraph Dev["Developer machine"]
        NG["ng serve<br/>http://localhost:4200"]
        KS["Kestrel<br/>https://localhost:7097<br/>http://localhost:5020"]
        SQL[("SQL Server instance<br/>ElectionVotingDB")]
    end
    NG -->|"REST"| KS -->|"ADO.NET / EF Core"| SQL
```

**Production recommendation** (not implemented yet):

```mermaid
flowchart LR
    U(["Users"]) --> CDN["Static hosting / CDN<br/>Angular build"]
    U --> GW["Reverse proxy / API gateway<br/>TLS, rate limiting"]
    GW --> APP["Container: VotingApp API<br/>2+ instances"]
    APP --> MSSQL[("Managed SQL Server<br/>Azure SQL")]
    APP --> KV["Secret store<br/>Key Vault"]
    APP --> OBS["Log sink<br/>Seq / Application Insights"]
```

---

## 8. Quality attributes

| Attribute | Current state | Improvement |
|---|---|---|
| Correctness | Strong DB guards; some handlers have sample logic left | Fix findings 5 to 11 in README |
| Security | Weak: no auth, open CORS, committed credential | Rotate secret, JWT, restrict CORS |
| Scalability | Stateless API, so horizontal scale works; polling front end adds read load | Add output caching, or push updates with SignalR |
| Testability | Handlers are small, but depend on `DbContext` | Integration tests with Testcontainers |
| Observability | Logs only | Add OpenTelemetry (traces, metrics), health checks |
| Maintainability | Clear slices, few files | Consistent naming (`EndpointExtessions`, `Behaviour`/`Behavior`) |

---

## 9. Evolution path to strict Clean Architecture

1. **Step 1.** Split into projects: `VotingApp.Domain`, `VotingApp.Application`, `VotingApp.Infrastructure`, `VotingApp.Api`.
2. **Step 2.** Move entities to `Domain`; give them behaviour (`voter.CastVote(candidate)`) so invariants live in the model.
3. **Step 3.** Define `IVotingDbContext` (or repositories) in `Application`; implement in `Infrastructure`.
4. **Step 4.** Keep MediatR handlers in `Application`; keep endpoints in `Api`.
5. **Step 5.** Add typed results and global `IExceptionHandler` mapping domain errors to HTTP status codes.
6. **Step 6.** Upgrade to .NET 10 and C# 14, then add architecture tests (NetArchTest) to protect the dependency rules.

```mermaid
flowchart BT
    Domain["Domain<br/>entities, rules"]
    Application["Application<br/>use cases, interfaces"] --> Domain
    Infrastructure["Infrastructure<br/>EF Core, SQL Server"] --> Application
    Api["Api<br/>Minimal APIs, DI root"] --> Application
    Api --> Infrastructure
```

---

## 10. Architecture Decision Records (summary)

| ID | Decision | Reason | Trade-off |
|---|---|---|---|
| ADR-001 | Vertical slices with MediatR | Small, isolated use cases | Slight indirection |
| ADR-002 | Minimal APIs, not controllers | Less ceremony | Fewer built-in conventions |
| ADR-003 | `rowversion` optimistic concurrency | No long locks; fits low-conflict workload | Callers must retry on conflict |
| ADR-004 | Unique index on `Votes.VoterId` | Absolute double-vote guard | Error surfaces as exception unless mapped |
| ADR-005 | SQL Server + EF Core migrations | Familiar stack, strong tooling | Provider-specific `rowversion` |
| ADR-006 | Serilog structured logging | Searchable logs | Needs a sink for production |
