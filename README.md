# Policy Read API — C# / Azure Functions Starter

A **starter pack** implementing the synchronous read path from the
`API & Business Services Architecture` diagram. It is written to be **read and
learned from** by a team new to C#, and to be **near-complete** so turning it into
the real thing means filling in clearly marked blanks — not re-architecting.

- **Language:** C# 12 · **Runtime:** .NET 8 · **Host:** Azure Functions (isolated worker)
- **What it does:** serves the 6 read endpoints, reading through a
  **Redis → Azure SQL (ODS) → Duck Creek (system-of-record)** cascade.
- **Runs on day one:** with `UseMockData=true` it serves built-in sample data — no
  Azure resources required.

---

## 1. Install the tools (one time)

| Tool | Why | Get it |
|------|-----|--------|
| **.NET 8 SDK** | Compiles & runs C# | https://dotnet.microsoft.com/download/dotnet/8.0 |
| **Azure Functions Core Tools v4** | Runs Functions locally (`func`) | `npm i -g azure-functions-core-tools@4 --unsafe-perm true` or the MSI installer |
| **An editor** | Visual Studio 2022, or VS Code + the C# Dev Kit extension | |

Check your install:

```powershell
dotnet --version   # expect 8.x
func --version     # expect 4.x
```

---

## 2. Run it locally (mock data)

```powershell
# from the repo root
copy src\PolicySearchApi\local.settings.json.sample src\PolicySearchApi\local.settings.json
dotnet build PolicySearchApi.sln
cd src\PolicySearchApi
func start
```

`local.settings.json` ships with `UseMockData=true`, so the app starts with no
external dependencies. The host prints the local URLs on startup.

### Try the endpoints

```powershell
# 1. Search (needs at least one criterion)
curl "http://localhost:7071/api/v1/policies/search?policyNumber=POL-1001"

# 2. Get one policy (cache miss → ODS → warms cache; run twice to see the cache hit in logs)
curl "http://localhost:7071/api/v1/policies/POL-1001"

# 3. Aggregated summary (parallel fan-out + merge)
curl "http://localhost:7071/api/v1/policies/POL-1001/summary"

# 4. Optional coverage
curl "http://localhost:7071/api/v1/policies/POL-1001/optional-coverage"

# 5. Coverages
curl "http://localhost:7071/api/v1/policies/POL-1001/coverages"

# 6. Reference data
curl "http://localhost:7071/api/v1/reference/states"

# Cascade demo — POL-9001 exists ONLY in the mock system-of-record (Duck Creek),
# so this request falls all the way through cache → ODS → SoR:
curl "http://localhost:7071/api/v1/policies/POL-9001"

# Not found → RFC 7807 problem+json with 404
curl -i "http://localhost:7071/api/v1/policies/DOES-NOT-EXIST"
```

Every response includes an `x-correlation-id` header for tracing.

---

## 3. How the code is organised

```
src/PolicySearchApi/
  Program.cs            ← startup: config, DI, mock-vs-real switch, middleware
  Functions/            ← the 6 HTTP endpoints (thin: validate → call service → map to HTTP)
  Services/             ← business logic: the cache→ODS→SoR cascade, fan-out/merge
  Infrastructure/
    Cache/              ← IPolicyCache + RedisPolicyCache (real)
    Ods/                ← IOdsReadStore + SqlOdsReadStore (real)
    DuckCreek/          ← IDuckCreekClient + DuckCreekClient (real) + token handler
    Mock/               ← in-memory implementations used when UseMockData=true
    Configuration/      ← strongly-typed settings classes
  Models/               ← the data shapes returned over HTTP (records)
  Common/               ← correlation middleware, resilience pipeline, exceptions
```

See [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) for how each folder maps to a box
on the architecture diagram.

**The best files to read first**, in order:
1. `Program.cs` — how everything is wired.
2. `Functions/PolicySearchFunctions.cs` — how an HTTP endpoint looks.
3. `Services/PolicySearchService.GetPolicyAsync` — the fully-worked cache→ODS→SoR cascade.

---

## 4. C# concepts used in this project (quick primer)

| Concept | Where to see it | One-liner |
|---------|-----------------|-----------|
| **record** | `Models/Policy.cs` | Immutable data holder with value equality — great for DTOs. |
| **interface** | `Infrastructure/**/I*.cs` | A contract; multiple classes implement it (real + mock). |
| **dependency injection** | `Program.cs`, every constructor | Register a service once; the runtime supplies it where needed. |
| **async / await / Task** | every `*Async` method | Non-blocking I/O — the thread is freed while we wait on the network. |
| **nullable reference types** | `Policy?` vs `Policy` | `?` means "can be null"; the compiler warns if you forget to check. |
| **generics** | `IPolicyCache.GetAsync<T>` | One method that works for any type `T`. |
| **LINQ** | `InMemoryOdsReadStore.SearchAsync` | SQL-like filtering/shaping of in-memory collections. |
| **pattern matching / switch expression** | `PolicySearchRequest.MatchType` | Concise branching that returns a value. |
| **options pattern** | `Infrastructure/Configuration` | Bind config sections to typed classes. |
| **middleware** | `Common/CorrelationMiddleware.cs` | Code that runs before/after every request. |
| **IResult** | the Functions | Represents an HTTP response (`Results.Ok`, `Results.Problem`). |

Official docs: <https://learn.microsoft.com/dotnet/csharp/> ·
Functions isolated worker: <https://learn.microsoft.com/azure/azure-functions/dotnet-isolated-process-guide>

---

## 5. "Going live" checklist (mock → real)

Everything structural is already built. To use real dependencies you only fill the
marked `// TODO(team):` blanks — search the solution for `TODO(team)`.

1. **Config** — in Azure App Settings (or Key Vault), set:
   - `UseMockData=false`
   - `KeyVaultUri`, `Redis:ConnectionString`, `Ods:ConnectionString`,
     `DuckCreek:BaseUrl`, `DuckCreek:Scope`.
2. **ODS queries** — `Infrastructure/Ods/SqlOdsReadStore.cs`: `GetPolicyAsync` is done
   as the worked example; fill the SQL text + row mapping in the other four methods.
3. **Duck Creek calls** — `Infrastructure/DuckCreek/DuckCreekClient.cs`: `GetPolicyAsync`
   is the worked example; fill the request paths + mapping in the other two methods.
4. **Redis** — `Infrastructure/Cache/RedisPolicyCache.cs` works as-is; optionally wire
   Managed-Identity auth (`Program.cs → RegisterRealDataClients`, marked TODO).
5. **Identity/RBAC in Azure** — grant the Function's Managed Identity: Redis data role,
   Azure SQL AAD user, Key Vault *Secrets User*, and the Duck Creek app-registration scope.
6. **Deploy** — publish to a Function App on a **Flex Consumption** (or EP1 Premium) plan
   with VNet integration and private endpoints (no public IP), fronted by APIM.

> None of these steps require changing the endpoints, services, DI, resilience, or
> error handling — those are complete.

---

## 6. Troubleshooting

- **`func` not found** → install Azure Functions Core Tools v4 (section 1).
- **Build errors about packages** → run `dotnet restore PolicySearchApi.sln` (needs internet
  the first time to download NuGet packages).
- **`NotImplementedException` at runtime** → you are running with `UseMockData=false` and
  hit a method whose real implementation is still a TODO. Switch back to `true` or fill it in.
