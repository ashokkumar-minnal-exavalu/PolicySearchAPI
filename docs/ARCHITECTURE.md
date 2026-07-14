# Architecture — code ↔ diagram map

This document maps the code in `src/PolicySearchApi/` to the boxes in the
`API & Business Services Architecture` diagram (`arch_dia.png`). Only the
**synchronous interactive read path** is implemented in this starter; the async
background path and infrastructure-as-code are intentionally out of scope.

## The read path, in code

The diagram's numbered read steps are implemented in
`Services/PolicySearchService.GetPolicyAsync` (the worked example):

```
Caller
  │  (APIM validates JWT, rate-limit, CORS — outside this code)
  ▼
Functions/*                     ← HTTP layer: validate input, map result to HTTP status
  ▼
Services/PolicySearchService      ← orchestrates the cascade
  ├─ ① IPolicyCache   (Redis)   → hot read
  ├─ ② IOdsReadStore  (Azure SQL, via resilience pipeline) → on cache miss
  └─ ③ IDuckCreekClient (SoR)   → on ODS miss, then warm the cache
```

## Diagram box → code

| Diagram box | Code |
|-------------|------|
| **Compute (Func/ACA)** | The whole Functions app; entry point `Program.cs`. |
| match-type query routing | `Models/PolicySearchRequest.MatchType`; used by `IOdsReadStore.SearchAsync`. |
| cache → ODS → core routing | `Services/PolicySearchService` (cascade). |
| parallel fan-out + merge | `Services/PolicySearchService.GetPolicySummaryAsync` (`Task.WhenAll`). |
| timeout · retry · breaker | `Common/OdsResiliencePipeline.cs` (ODS) + `AddStandardResilienceHandler` (Duck Creek). |
| **Azure Cache (Redis)** ① | `Infrastructure/Cache/IPolicyCache.cs` → `RedisPolicyCache.cs`. |
| **ODS read store** ② (Azure SQL) | `Infrastructure/Ods/IOdsReadStore.cs` → `SqlOdsReadStore.cs`. |
| **Duck Creek** ③ (system-of-record) | `Infrastructure/DuckCreek/IDuckCreekClient.cs` → `DuckCreekClient.cs`. |
| Policy Attach (optional-coverage source) | Modelled as `Models/OptionalCoverage.cs`; served via the coverage endpoints. |
| Managed Identities · no stored creds | `DefaultAzureCredential` in `DuckCreekTokenHandler.cs` and `SqlOdsReadStore` (AAD auth). |
| Azure Key Vault · secrets & certs | `Program.cs` → `AddAzureKeyVault(...)`. |
| Azure Monitor + App Insights | `Program.cs` → `AddApplicationInsightsTelemetryWorkerService()`. |
| Observability / correlation | `Common/CorrelationMiddleware.cs` (`x-correlation-id`). |
| Internal VNet mode · no public IP | Endpoints use `AuthorizationLevel.Anonymous`; APIM/VNet front the app (deploy-time). |

## Endpoint → business area (from `endpoints.png`)

| Method | Route | Business area | Function |
|--------|-------|---------------|----------|
| GET | `/api/v1/policies/search` | Policy Search | `PolicySearchFunctions.Search` |
| GET | `/api/v1/policies/{policyId}` | Policy Search | `PolicySearchFunctions.GetById` |
| GET | `/api/v1/policies/{policyId}/summary` | Policy Search | `PolicySearchFunctions.GetSummary` |
| GET | `/api/v1/policies/{policyId}/optional-coverage` | Optional Coverage | `OptionalCoverageFunctions.GetOptionalCoverage` |
| GET | `/api/v1/policies/{policyId}/coverages` | Optional Coverage | `OptionalCoverageFunctions.GetCoverages` |
| GET | `/api/v1/reference/{domain}` | Reference Data | `ReferenceDataFunctions.GetReferenceData` |

## Deliberately out of scope (shown on the diagram, not built here)

- **Asynchronous background path** — CDC → ADF micro-batch / Event Grid / Service Bus,
  async workers (ODS upsert, cache invalidation, OneInc payment, Phase II write-back).
- **Edge/gateway tier** — Front Door, App Gateway, APIM policies (configured in Azure).
- **Infrastructure-as-code** — Bicep/Terraform for the Azure resources.

These are natural follow-up workstreams once the read API is in place.
