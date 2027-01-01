# Relay — Multi-Tenant Helpdesk & SLA Management Platform

Relay is a production-style, multi-tenant B2B helpdesk and SLA management workspace inspired by **Linear, Plain, and Stripe Dashboard**. Everything runs locally for **free with zero paid cloud subscriptions and no Docker required**.

## Key Capabilities

- **Strict Multi-Tenancy:** Every tenant-scoped entity implements `ITenantEntity` and is isolated via fail-closed EF Core Global Query Filters resolved from the authenticated user's JWT `org_id` claim.
- **Role-Based Access Control (RBAC):** `Admin`, `Agent`, and `Customer`. Customers see only their own tickets and never receive `IsInternalNote` comments (enforced in both REST queries and SignalR room segmentation).
- **Optimistic Concurrency (`RowVersion`):** Conflicting updates/claims return HTTP `409 Conflict` with an inline reload prompt in the UI.
- **Real-Time Collaboration (SignalR `/hubs/tickets`):** Authenticated live queue updates, ticket thread messages, presence indicators, typing status, and instant SLA breach alerts.
- **Background SLA Engine (Hangfire + SQL Server):** Recurring 1-minute job flags overdue tickets, records immutable `AuditLog` entries, queues dev email outbox notifications, invalidates the dashboard cache, and broadcasts SignalR alerts.
- **Distributed Caching Abstraction:** Uses `IDistributedCache` defaulting to `AddDistributedMemoryCache()` locally; setting `Caching:RedisConnectionString` switches automatically to Redis (e.g., Upstash).
- **Local Attachments (`App_Data/uploads`):** Extension/MIME allowlist, 5 MB max limit, path traversal defense, and authorized tenant-checked download streams.
- **Auth Security:** Short-lived JWT (15 min) + SHA-256-hashed 64-byte refresh tokens in `HttpOnly` cookies with rotation and full token-family reuse detection.
- **Observability & Hardening:** Serilog structured logging, RFC 7807 `ProblemDetails` global exception handler, Swagger/OpenAPI with Bearer JWT, built-in Rate Limiter, and `/health` check.

---

## Architecture Diagram

```mermaid
flowchart LR
    Client["React + Vite + TypeScript<br/>(TanStack Query, Axios, SignalR)"]
    Api["Relay.Api<br/>(Controllers, SignalR Hub,<br/>Rate Limiter, ProblemDetails)"]
    App["Relay.Application<br/>(Services, FluentValidation,<br/>DTOs, Abstractions)"]
    Domain["Relay.Domain<br/>(Entities, Status Rules,<br/>SLA Calculator)"]
    Infra["Relay.Infrastructure<br/>(EF Core, Hangfire, Cache,<br/>Local Files, Email Outbox)"]
    Sql["SQL Server Express / LocalDB<br/>(App Tables + Hangfire Tables)"]
    Disk["Local Disk<br/>(App_Data/uploads)"]
    Redis["Optional Redis<br/>(Upstash / StackExchange)"]

    Client -->|"REST + JWT + HttpOnly Cookie"| Api
    Client <-->|"WebSocket /hubs/tickets"| Api
    Api --> App
    App --> Domain
    Infra --> App
    Infra --> Domain
    Api --> Infra
    Infra --> Sql
    Infra --> Disk
    Infra -.->|"Optional config"| Redis
```

## Entity-Relationship Diagram

```mermaid
erDiagram
    ORGANIZATIONS ||--o{ USERS : has
    ORGANIZATIONS ||--o{ SLA_POLICIES : defines
    ORGANIZATIONS ||--o{ TICKETS : owns
    ORGANIZATIONS ||--o{ EMAIL_OUTBOX_MESSAGES : sends
    USERS ||--o{ REFRESH_TOKENS : holds
    USERS ||--o{ TICKETS : requests
    USERS ||--o{ TICKETS : assigned_to
    TICKETS ||--o{ TICKET_COMMENTS : contains
    TICKETS ||--o{ TICKET_ATTACHMENTS : stores
    TICKETS ||--o{ AUDIT_LOGS : tracks
    USERS ||--o{ TICKET_COMMENTS : authors
    USERS ||--o{ TICKET_ATTACHMENTS : uploads
    USERS ||--o{ AUDIT_LOGS : performs
```

---

## Tech Stack

- **Backend (`.NET 9` Clean Architecture):** ASP.NET Core Web API, Entity Framework Core 9 + SQL Server, SignalR, Hangfire (SQL Server storage), `IDistributedCache`, FluentValidation, Serilog, Swagger/OpenAPI, BCrypt.
- **Frontend:** React 19, Vite, TypeScript (strict mode, no `any`), Tailwind CSS v4, TanStack Query, Axios (with queued 401 silent JWT refresh interceptor), React Router, `@microsoft/signalr`, Lucide React, Recharts, React Hook Form + Zod, Sonner.
- **Testing & CI:** xUnit unit tests, `WebApplicationFactory` integration tests against SQL Server, GitHub Actions CI (no Docker required).

---

## Local Run Steps (No Docker Required)

### Prerequisites
- .NET 9 SDK
- Node.js 20+
- SQL Server Express (`.\SQLEXPRESS`) or SQL Server LocalDB (`(localdb)\MSSQLLocalDB`)

### 1. Start the Backend API
In Development mode, the API automatically applies EF Core migrations, creates Hangfire tables, and seeds 2 organizations, 8 users, 48 tickets, 81 comments, and 130 audit logs.

```powershell
cd C:\Users\Admin\OneDrive\Desktop\relay
dotnet run --project src/Relay.Api --urls http://localhost:5099
```

- API Health: `http://localhost:5099/health`
- Swagger UI: `http://localhost:5099/swagger`
- Hangfire Dashboard (Development): `http://localhost:5099/hangfire`

*(To use LocalDB instead of Express, update `ConnectionStrings:DefaultConnection` in `src/Relay.Api/appsettings.Development.json` to `Server=(localdb)\\MSSQLLocalDB;Database=RelayDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True`.)*

### 2. Start the Frontend Client
```powershell
cd C:\Users\Admin\OneDrive\Desktop\relay\client
npm install
npm run dev
```

Open `http://localhost:5173`. Vite proxies `/api` and `/hubs` straight to `http://localhost:5099`.

### 3. Run Tests
```powershell
cd C:\Users\Admin\OneDrive\Desktop\relay
dotnet test Relay.sln
```

---

## Seeded Demo Accounts

All demo accounts use password: **`Password123!`** (also available as one-click buttons on the login screen):

| Organization | Role | Email |
| --- | --- | --- |
| **Acme Cloud** (`DF-1001`–`DF-1030`) | Admin | `admin@acme.demo` |
| **Acme Cloud** | Agent | `agent@acme.demo` |
| **Acme Cloud** | Customer | `customer@acme.demo` |
| **Northstar Logistics** (`NS-1001`–`NS-1018`) | Admin | `admin@northstar.demo` |
| **Northstar Logistics** | Agent | `agent@northstar.demo` |
| **Northstar Logistics** | Customer | `customer@northstar.demo` |

---

## Engineering Decisions

1. **Fail-Closed Multi-Tenancy:** `RelayDbContext` binds EF Core Global Query Filters to the scoped `ITenantProvider.OrganizationId`. If no tenant claim is present, queries return **zero rows** rather than leaking cross-tenant records. Only explicit `IgnoreQueryFilters()` paths (auth login, refresh token rotation, dev seeding, and the Hangfire SLA monitor) cross tenant boundaries.
2. **Optimistic Concurrency with `RowVersion`:** Ticket edits validate both the client-supplied Base64 `RowVersion` token before saving and EF Core's SQL Server `DbUpdateConcurrencyException` on simultaneous commits, returning RFC 7807 `409 Conflict` so two agents never silently overwrite each other.
3. **WebSocket Internal Note Privacy:** SignalR uses separate room groups: `ticket:{id}` for public replies/updates and `ticket:{id}:staff` exclusively for internal notes. Customers never join `:staff` rooms and therefore cannot receive internal notes even over raw WebSockets.
4. **Refresh Token Rotation & Reuse Detection:** Refresh tokens are stored strictly as SHA-256 hashes in SQL Server and delivered via `HttpOnly; SameSite=Lax; Path=/api/auth` cookies. Presenting an already-revoked token revokes the entire `TokenFamilyId` to contain replay attacks.
5. **Zero-Cost Local Adapters:** Caching (`ICacheService` → `IDistributedCache`), file storage (`IFileStorageService` → local disk), email (`IEmailService` → SQL outbox / optional SMTP), and jobs (Hangfire on the same SQL Server DB) are cleanly abstracted so deploying with Redis or SMTP later requires only environment variable changes.
