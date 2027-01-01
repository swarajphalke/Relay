using Relay.Application.Abstractions;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Relay.Infrastructure.Persistence.Seed;

public sealed class RelayDbSeeder
{
    public const string DemoPassword = "Password123!";

    private readonly RelayDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<RelayDbSeeder> _logger;

    public RelayDbSeeder(
        RelayDbContext db,
        IPasswordHasher passwordHasher,
        IDateTimeProvider clock,
        ILogger<RelayDbSeeder> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _clock = clock;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await _db.Organizations.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            _logger.LogInformation("Relay seed data already present; skipping.");
            return;
        }

        _logger.LogInformation("Seeding Relay development data...");
        var now = _clock.UtcNow;
        var passwordHash = _passwordHasher.Hash(DemoPassword);

        // ------------------------------------------------------------------
        // Organizations
        // ------------------------------------------------------------------
        var acme = new Organization
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Name = "Acme Cloud",
            Slug = "acme-cloud",
            TicketPrefix = "DF",
            NextTicketSequence = 1031,
            IsActive = true,
            CreatedAtUtc = now.AddDays(-90)
        };

        var northstar = new Organization
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Name = "Northstar Logistics",
            Slug = "northstar-logistics",
            TicketPrefix = "NS",
            NextTicketSequence = 1019,
            IsActive = true,
            CreatedAtUtc = now.AddDays(-75)
        };

        _db.Organizations.AddRange(acme, northstar);

        // ------------------------------------------------------------------
        // Users
        // ------------------------------------------------------------------
        var acmeAdmin = CreateUser("11111111-0000-0000-0000-000000000001", acme.Id, "admin@acme.demo", "Ananya Deshmukh", UserRole.Admin, "VP of Support", passwordHash, now.AddDays(-90));
        var acmeAgent1 = CreateUser("11111111-0000-0000-0000-000000000002", acme.Id, "agent@acme.demo", "Rohan Kulkarni", UserRole.Agent, "Senior Support Engineer", passwordHash, now.AddDays(-85));
        var acmeAgent2 = CreateUser("11111111-0000-0000-0000-000000000003", acme.Id, "priya@acme.demo", "Priya Nair", UserRole.Agent, "Technical Support Engineer", passwordHash, now.AddDays(-80));
        var acmeCustomer1 = CreateUser("11111111-0000-0000-0000-000000000004", acme.Id, "customer@acme.demo", "Arjun Mehta", UserRole.Customer, "Platform Lead", passwordHash, now.AddDays(-70));
        var acmeCustomer2 = CreateUser("11111111-0000-0000-0000-000000000005", acme.Id, "elena@acme.demo", "Sneha Iyer", UserRole.Customer, "Operations Manager", passwordHash, now.AddDays(-60));

        var nsAdmin = CreateUser("22222222-0000-0000-0000-000000000001", northstar.Id, "admin@northstar.demo", "Kavita Sharma", UserRole.Admin, "Director of Service Ops", passwordHash, now.AddDays(-75));
        var nsAgent = CreateUser("22222222-0000-0000-0000-000000000002", northstar.Id, "agent@northstar.demo", "Vikram Joshi", UserRole.Agent, "Dispatch Systems Specialist", passwordHash, now.AddDays(-70));
        var nsCustomer = CreateUser("22222222-0000-0000-0000-000000000003", northstar.Id, "customer@northstar.demo", "Siddharth Rao", UserRole.Customer, "Fleet Coordinator", passwordHash, now.AddDays(-65));

        _db.Users.AddRange(acmeAdmin, acmeAgent1, acmeAgent2, acmeCustomer1, acmeCustomer2, nsAdmin, nsAgent, nsCustomer);

        // ------------------------------------------------------------------
        // SLA Policies (per org)
        // ------------------------------------------------------------------
        var acmePolicies = BuildPolicies(acme.Id, now.AddDays(-90));
        var nsPolicies = BuildPolicies(northstar.Id, now.AddDays(-75));
        _db.SlaPolicies.AddRange(acmePolicies.Values);
        _db.SlaPolicies.AddRange(nsPolicies.Values);

        var tickets = new List<Ticket>();
        var comments = new List<TicketComment>();
        var audits = new List<AuditLog>();
        var outbox = new List<EmailOutboxMessage>();

        // ------------------------------------------------------------------
        // Acme Cloud Tickets (30 tickets across all statuses/priorities/SLA states)
        // ------------------------------------------------------------------
        var acmeSpecs = new TicketSeedSpec[]
        {
            // Breached / Urgent / Active
            new(1001, "Production SSO SAML assertions failing for EU region", "Users authenticating via Okta in eu-central-1 receive HTTP 403 after the certificate rollover at 06:15 UTC. Roughly 140 engineers are blocked from accessing billing dashboards.", TicketStatus.InProgress, TicketPriority.Critical, acmeCustomer1, acmeAgent1, -195, null, false, true, SlaScenario.Breached),
            new(1002, "Webhook delivery queue stalled for invoice.paid events", "Our ERP stopped receiving invoice.paid webhooks starting about 90 minutes ago. Retry logs show repeated 504 gateway timeouts from the dispatch worker.", TicketStatus.Open, TicketPriority.Critical, acmeCustomer2, null, -55, null, false, true, SlaScenario.Breached),
            new(1003, "API rate limiter returning 429 below contracted burst tier", "Our Enterprise workspace is contracted for 5,000 req/min burst, yet throttling triggers right around 1,200 req/min during nightly ETL sync.", TicketStatus.InProgress, TicketPriority.High, acmeCustomer1, acmeAgent2, -130, -90, false, true, SlaScenario.Breached),
            new(1004, "CSV export truncates records past 10,000 rows", "Downloading the monthly usage ledger stops at row 10,000 without any warning banner or continuation token.", TicketStatus.Waiting, TicketPriority.High, acmeCustomer2, acmeAgent1, -540, -510, false, true, SlaScenario.Breached),

            // At-Risk (due within 30 minutes)
            new(1005, "Custom domain TLS renewal stuck in pending state", "We updated the DNS TXT challenge 4 hours ago for portal.acme-client.io, and propagation checks pass externally, but certificate provisioning still reads Pending.", TicketStatus.Open, TicketPriority.Critical, acmeCustomer1, acmeAgent1, -8, null, false, false, SlaScenario.AtRiskFirstResponse),
            new(1006, "Audit log filter drops events matching UTC midnight boundary", "Querying audit events from 2026-12-30T00:00Z to 2026-12-31T00:00Z omits entries written during the first 60 seconds of the day.", TicketStatus.Open, TicketPriority.High, acmeCustomer2, null, -28, null, false, false, SlaScenario.AtRiskFirstResponse),
            new(1007, "Slack escalation alerts duplicated across #ops-oncall", "Each high-priority alert posts twice with identical correlation IDs since Tuesday's webhook schema migration.", TicketStatus.InProgress, TicketPriority.High, acmeCustomer1, acmeAgent2, -460, -430, false, false, SlaScenario.AtRiskResolution),

            // On-Track (Active)
            new(1008, "Role permission matrix missing read-only billing viewer", "Finance auditors need access to downloadable invoices and tax summaries without permission to edit payment methods or rotate API keys.", TicketStatus.Open, TicketPriority.Medium, acmeCustomer2, null, -20, null, false, false, SlaScenario.OnTrack),
            new(1009, "SCIM deprovisioning leaves orphaned API tokens active", "Revoking a contractor via Azure AD removes their dashboard session, but personal access tokens remain valid until manual revocation.", TicketStatus.InProgress, TicketPriority.High, acmeCustomer1, acmeAgent1, -40, -18, false, false, SlaScenario.OnTrack),
            new(1010, "Keyboard shortcut '/' conflicts inside ticket reply editor", "Pressing forward slash while writing a file path occasionally shifts focus into the global search box on Safari 18.", TicketStatus.Open, TicketPriority.Low, acmeCustomer2, acmeAgent2, -90, null, false, false, SlaScenario.OnTrack),
            new(1011, "Add IPv6 CIDR support to workspace allowlist settings", "Our corporate VPN egress shifted to dual-stack IPv6 and the allowlist form rejects /48 prefixes.", TicketStatus.Waiting, TicketPriority.Medium, acmeCustomer1, acmeAgent2, -180, -140, false, false, SlaScenario.OnTrack),
            new(1012, "Scheduled PDF report renders dark mode table headers poorly", "Weekly executive summary attachments inherit inverted text color on the first page header row.", TicketStatus.InProgress, TicketPriority.Low, acmeCustomer2, acmeAgent1, -240, -180, false, false, SlaScenario.OnTrack),
            new(1013, "Terraform provider drift on webhook signing secret rotation", "Running terraform plan after rotating a signing secret via UI shows spurious diff on timeout_seconds.", TicketStatus.Open, TicketPriority.Medium, acmeCustomer1, null, -45, null, false, false, SlaScenario.OnTrack),
            new(1014, "Mobile inbox sidebar fails to close after route navigation", "On iOS Safari, tapping All Tickets navigates correctly behind the drawer without dismissing the backdrop.", TicketStatus.InProgress, TicketPriority.Medium, acmeCustomer2, acmeAgent1, -150, -110, false, false, SlaScenario.OnTrack),
            new(1015, "Requesting sandbox tenant clone for load testing", "Need a temporary non-production clone of our configuration (no PII) to validate Q1 traffic spikes.", TicketStatus.Waiting, TicketPriority.Low, acmeCustomer1, acmeAgent2, -320, -250, false, false, SlaScenario.OnTrack),
            new(1016, "Duplicate email notification when agent reassigns ticket", "Both the previous and next assignee receive two separate assignment emails when transferring from the inspector panel.", TicketStatus.Open, TicketPriority.Medium, acmeCustomer2, acmeAgent1, -35, null, false, false, SlaScenario.OnTrack),

            // Resolved & Closed (historical volume for dashboard charts!)
            new(1017, "OAuth callback fails when state parameter contains '+'.", "URL encoding of base64 state values dropped plus characters in the identity proxy handler.", TicketStatus.Resolved, TicketPriority.High, acmeCustomer1, acmeAgent1, -1500, -1480, true, false, SlaScenario.Met),
            new(1018, "Billing invoice PDF omits VAT registration number", "EU invoices generated before Monday lacked the updated VAT ID field in the footer block.", TicketStatus.Resolved, TicketPriority.Medium, acmeCustomer2, acmeAgent2, -2100, -2060, true, false, SlaScenario.Met),
            new(1019, "Increase webhook payload timeout option to 30 seconds", "Several enterprise sinks perform synchronous signature checks taking up to 18s during cold starts.", TicketStatus.Closed, TicketPriority.Low, acmeCustomer1, acmeAgent1, -4200, -4050, true, false, SlaScenario.Met),
            new(1020, "Intermittent 502 errors on GraphQL introspection query", "Large schema introspection payloads intermittently timed out behind the edge proxy.", TicketStatus.Resolved, TicketPriority.High, acmeCustomer1, acmeAgent2, -2800, -2775, true, false, SlaScenario.Met),
            new(1021, "Update DPA contact address for EMEA subsidiary", "Please replace the registered legal contact on file with our Dublin office.", TicketStatus.Closed, TicketPriority.Low, acmeCustomer2, acmeAdmin, -5400, -5280, true, false, SlaScenario.Met),
            new(1022, "Search indexing lag for newly created organization tags", "Tags created in settings took up to 15 minutes to appear in ticket filter dropdowns.", TicketStatus.Resolved, TicketPriority.Medium, acmeCustomer1, acmeAgent1, -3600, -3520, true, false, SlaScenario.Met),
            new(1023, "MFA recovery codes rejected after browser autofill", "Trailing whitespace pasted from 1Password caused valid recovery codes to fail checksum.", TicketStatus.Closed, TicketPriority.Medium, acmeCustomer2, acmeAgent2, -6200, -6100, true, false, SlaScenario.Met),
            new(1024, "Data retention job skipped archived attachments", "Attachments on closed tickets older than 180 days remained in active storage bucket.", TicketStatus.Resolved, TicketPriority.Low, acmeCustomer1, acmeAgent1, -7400, -7200, true, false, SlaScenario.Met),
            new(1025, "API key creation modal crashes when description exceeds 255 chars", "Missing client-side length guard surfaced a raw 500 error toast instead of field validation.", TicketStatus.Closed, TicketPriority.Medium, acmeCustomer2, acmeAgent2, -8800, -8680, true, false, SlaScenario.Met),
            new(1026, "Regional failover drill notification email formatting", "Status links inside the scheduled maintenance email pointed to staging instead of status page.", TicketStatus.Closed, TicketPriority.Low, acmeCustomer1, acmeAdmin, -10200, -10050, true, false, SlaScenario.Met),
            new(1027, "SSO group mapping ignored nested Azure AD security groups", "Users belonging to parent groups received Customer role instead of Agent role on first login.", TicketStatus.Resolved, TicketPriority.Critical, acmeCustomer1, acmeAgent1, -4600, -4590, true, false, SlaScenario.Met),
            new(1028, "Incorrect timezone offset shown on CSV export timestamps", "Exported timestamps appeared in server local time rather than explicit UTC ISO-8601 format.", TicketStatus.Closed, TicketPriority.Medium, acmeCustomer2, acmeAgent1, -11800, -11650, true, false, SlaScenario.Met),
            new(1029, "Latency spike in dashboard metrics aggregation endpoint", "P95 latency reached 3.4s for workspaces exceeding 10k resolved tickets during morning peak.", TicketStatus.Resolved, TicketPriority.High, acmeCustomer1, acmeAgent2, -9200, -9170, true, false, SlaScenario.Met),
            new(1030, "Bulk status update fails when one ticket has stale version", "Expected partial failure feedback per ticket row instead of aborting the entire selection.", TicketStatus.Closed, TicketPriority.Medium, acmeCustomer2, acmeAgent2, -13500, -13320, true, false, SlaScenario.Met),
        };

        SeedOrgTickets(acme, acmePolicies, acmeSpecs, acmeAdmin, [acmeAgent1, acmeAgent2], now, tickets, comments, audits, outbox);

        // ------------------------------------------------------------------
        // Northstar Logistics Tickets (18 tickets — proves strict isolation)
        // ------------------------------------------------------------------
        var nsSpecs = new TicketSeedSpec[]
        {
            new(1001, "EDI 214 shipment status feed stalled from Chicago hub", "Inbound carrier milestone updates from CHI-04 halted at 04:40 UTC. Dispatch boards are displaying stale ETA windows for 38 trailers.", TicketStatus.InProgress, TicketPriority.Critical, nsCustomer, nsAgent, -110, -85, false, true, SlaScenario.Breached),
            new(1002, "Barcode scanner batch upload rejecting GS1-128 labels", "Warehouse handhelds on firmware 4.2 fail checksum validation on newly printed pallet labels.", TicketStatus.Open, TicketPriority.High, nsCustomer, null, -60, null, false, true, SlaScenario.Breached),
            new(1003, "Driver mobile app offline queue fails to sync POD photos", "Proof-of-delivery images captured in rural dead zones remain pending even after LTE reconnects.", TicketStatus.Open, TicketPriority.High, nsCustomer, nsAgent, -25, null, false, false, SlaScenario.AtRiskFirstResponse),
            new(1004, "Customs manifest PDF missing HS tariff line items", "Cross-border shipments to Vancouver omit secondary commodity codes when an order has >12 SKUs.", TicketStatus.InProgress, TicketPriority.Medium, nsCustomer, nsAgent, -140, -100, false, false, SlaScenario.OnTrack),
            new(1005, "Add automated detention alert after 120 minutes at dock", "Operations team wants an automatic email trigger when trailer dwell time exceeds two hours.", TicketStatus.Open, TicketPriority.Low, nsCustomer, null, -200, null, false, false, SlaScenario.OnTrack),
            new(1006, "Cold-chain temperature sensor threshold warning false positive", "Reefer unit #RT-418 briefly spiked during loading door open cycle and triggered a critical escalation.", TicketStatus.Waiting, TicketPriority.Medium, nsCustomer, nsAgent, -310, -240, false, false, SlaScenario.OnTrack),
            new(1007, "Fleet portal SSO timeout set too short for dispatch shift", "Night-shift coordinators are prompted to re-authenticate every 30 minutes mid-route.", TicketStatus.Open, TicketPriority.Medium, nsCustomer, null, -50, null, false, false, SlaScenario.OnTrack),
            new(1008, "Bill of lading reprint returns archived shipper address", "Reprinting historical BOLs from last quarter should retain the address active on the shipping date.", TicketStatus.InProgress, TicketPriority.Low, nsCustomer, nsAgent, -480, -390, false, false, SlaScenario.OnTrack),
            new(1009, "Route optimization API returns zero-mile leg for ferry crossings", "Seattle–Bainbridge freight legs miscalculate ETA due to missing maritime segment duration.", TicketStatus.Resolved, TicketPriority.High, nsCustomer, nsAgent, -1600, -1570, true, false, SlaScenario.Met),
            new(1010, "Duplicate fuel surcharge line on weekly carrier settlement", "Settlement batch #2026-W51 applied FSC twice to dedicated Midwest lane contracts.", TicketStatus.Resolved, TicketPriority.High, nsCustomer, nsAdmin, -2400, -2365, true, false, SlaScenario.Met),
            new(1011, "Update dock scheduling hours for Dallas terminal", "Receiving dock now operates 05:00–22:00 CST including Saturday mornings.", TicketStatus.Closed, TicketPriority.Low, nsCustomer, nsAgent, -3900, -3720, true, false, SlaScenario.Met),
            new(1012, "GPS ping delay exceeding 10 minutes on Verizon ELD units", "Resolved by updating ingest polling interval on telemetry gateway.", TicketStatus.Resolved, TicketPriority.Critical, nsCustomer, nsAgent, -5100, -5090, true, false, SlaScenario.Met),
            new(1013, "Export carrier scorecard report to XLSX format", "Requested spreadsheet export alongside existing PDF executive summary.", TicketStatus.Closed, TicketPriority.Low, nsCustomer, nsAdmin, -6400, -6100, true, false, SlaScenario.Met),
            new(1014, "Incorrect pallet weight conversion for metric shipments", "Kilograms were multiplied by 2.02 instead of 2.20462 on European import manifests.", TicketStatus.Closed, TicketPriority.Medium, nsCustomer, nsAgent, -7800, -7680, true, false, SlaScenario.Met),
            new(1015, "Warehouse tablet kiosk mode resets printer pairing overnight", "Updated local Bluetooth bond persistence setting on Zebra ZD621 stations.", TicketStatus.Resolved, TicketPriority.Medium, nsCustomer, nsAgent, -9200, -9060, true, false, SlaScenario.Met),
            new(1016, "Add Hazmat placard indicator column to dispatch board", "Surface Class 3/8 indicators prominently before driver assignment.", TicketStatus.Closed, TicketPriority.Medium, nsCustomer, nsAdmin, -10800, -10500, true, false, SlaScenario.Met),
            new(1017, "SMS arrival notice failing for Canadian toll-free numbers", "Switched sender route to registered North American short code.", TicketStatus.Resolved, TicketPriority.High, nsCustomer, nsAgent, -12100, -12060, true, false, SlaScenario.Met),
            new(1018, "Audit trail export missing dock operator badge ID", "Included badge identifier field in compliance CSV download.", TicketStatus.Closed, TicketPriority.Low, nsCustomer, nsAgent, -14200, -13950, true, false, SlaScenario.Met),
        };

        SeedOrgTickets(northstar, nsPolicies, nsSpecs, nsAdmin, [nsAgent], now, tickets, comments, audits, outbox);

        _db.Tickets.AddRange(tickets);
        _db.TicketComments.AddRange(comments);
        _db.AuditLogs.AddRange(audits);
        _db.EmailOutboxMessages.AddRange(outbox);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Seeded {OrgCount} orgs, {UserCount} users, {TicketCount} tickets, {CommentCount} comments, {AuditCount} audit logs.",
            2, 8, tickets.Count, comments.Count, audits.Count);
    }

    private static void SeedOrgTickets(
        Organization org,
        Dictionary<TicketPriority, SlaPolicy> policies,
        TicketSeedSpec[] specs,
        User admin,
        User[] agents,
        DateTime now,
        List<Ticket> tickets,
        List<TicketComment> comments,
        List<AuditLog> audits,
        List<EmailOutboxMessage> outbox)
    {
        foreach (var spec in specs)
        {
            var policy = policies[spec.Priority];
            var createdAt = now.AddMinutes(spec.CreatedOffsetMinutes);
            var (frDue, resDue) = SlaCalculator.CalculateDueDates(createdAt, policy);

            // Fine-tune AtRisk due dates so they consistently sit ~12-22 minutes from now for demos.
            if (spec.Scenario == SlaScenario.AtRiskFirstResponse)
            {
                frDue = now.AddMinutes(14 + (spec.Sequence % 9));
                resDue = frDue.AddMinutes(Math.Max(120, policy.ResolutionMinutes - policy.FirstResponseMinutes));
            }
            else if (spec.Scenario == SlaScenario.AtRiskResolution)
            {
                resDue = now.AddMinutes(16 + (spec.Sequence % 10));
            }

            var firstRespondedAt = spec.FirstResponseOffsetMinutes.HasValue
                ? now.AddMinutes(spec.FirstResponseOffsetMinutes.Value)
                : (DateTime?)null;

            DateTime? resolvedAt = null;
            DateTime? closedAt = null;
            if (spec.IsResolved)
            {
                resolvedAt = createdAt.AddMinutes(Math.Min(policy.ResolutionMinutes - 15, Math.Max(35, Math.Abs(spec.CreatedOffsetMinutes) / 3)));
                if (spec.Status == TicketStatus.Closed)
                    closedAt = resolvedAt.Value.AddMinutes(90);
            }

            var ticket = new Ticket
            {
                Id = Guid.NewGuid(),
                OrganizationId = org.Id,
                TicketNumber = $"{org.TicketPrefix}-{spec.Sequence}",
                Title = spec.Title,
                Description = spec.Description,
                Status = spec.Status,
                Priority = spec.Priority,
                RequesterId = spec.Requester.Id,
                AssigneeId = spec.Assignee?.Id,
                FirstResponseDueUtc = frDue,
                ResolutionDueUtc = resDue,
                FirstRespondedAtUtc = firstRespondedAt,
                ResolvedAtUtc = resolvedAt,
                ClosedAtUtc = closedAt,
                IsSlaBreached = spec.IsBreached,
                SlaBreachedAtUtc = spec.IsBreached ? (firstRespondedAt is null && now > frDue ? frDue : resDue) : null,
                CreatedAtUtc = createdAt,
                UpdatedAtUtc = closedAt ?? resolvedAt ?? firstRespondedAt ?? createdAt
            };
            tickets.Add(ticket);

            audits.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                OrganizationId = org.Id,
                TicketId = ticket.Id,
                ActorUserId = spec.Requester.Id,
                ActorName = spec.Requester.FullName,
                Action = AuditAction.Created,
                EntityType = nameof(Ticket),
                EntityId = ticket.Id,
                NewValue = $"{ticket.Priority} · {ticket.Status}",
                Summary = $"Created ticket {ticket.TicketNumber} ({ticket.Priority})",
                CreatedAtUtc = createdAt
            });

            if (spec.Assignee is not null)
            {
                audits.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = org.Id,
                    TicketId = ticket.Id,
                    ActorUserId = admin.Id,
                    ActorName = admin.FullName,
                    Action = AuditAction.Assigned,
                    EntityType = nameof(Ticket),
                    EntityId = ticket.Id,
                    FieldName = "Assignee",
                    NewValue = spec.Assignee.FullName,
                    Summary = $"Assigned {ticket.TicketNumber} to {spec.Assignee.FullName}",
                    CreatedAtUtc = createdAt.AddMinutes(4)
                });
            }

            if (firstRespondedAt.HasValue)
            {
                var responder = spec.Assignee ?? agents[0];
                comments.Add(new TicketComment
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = org.Id,
                    TicketId = ticket.Id,
                    AuthorId = responder.Id,
                    Body = spec.IsResolved
                        ? "We identified the root cause and rolled out a targeted fix. Please verify on your end and let us know if anything looks off."
                        : "Thanks for reporting this — I've reproduced the behavior in our staging environment and started pulling detailed request logs.",
                    IsInternalNote = false,
                    CreatedAtUtc = firstRespondedAt.Value
                });

                // Internal note on active or breached tickets to showcase amber internal note UI
                if (spec.IsBreached || spec.Status == TicketStatus.InProgress || spec.Priority == TicketPriority.Critical)
                {
                    comments.Add(new TicketComment
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = org.Id,
                        TicketId = ticket.Id,
                        AuthorId = responder.Id,
                        Body = spec.IsBreached
                            ? "Escalated to on-call platform engineer. Checking connection pool metrics and upstream gateway traces before posting the next customer update."
                            : "Confirmed correlation ID in telemetry. Waiting on deployment canary to complete in us-east-1.",
                        IsInternalNote = true,
                        CreatedAtUtc = firstRespondedAt.Value.AddMinutes(6)
                    });

                    audits.Add(new AuditLog
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = org.Id,
                        TicketId = ticket.Id,
                        ActorUserId = responder.Id,
                        ActorName = responder.FullName,
                        Action = AuditAction.InternalNoteAdded,
                        EntityType = nameof(TicketComment),
                        EntityId = ticket.Id,
                        Summary = $"Added internal note on {ticket.TicketNumber}",
                        CreatedAtUtc = firstRespondedAt.Value.AddMinutes(6)
                    });
                }

                // Follow-up from requester on waiting / resolved tickets
                if (spec.Status is TicketStatus.Waiting or TicketStatus.Resolved or TicketStatus.Closed)
                {
                    comments.Add(new TicketComment
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = org.Id,
                        TicketId = ticket.Id,
                        AuthorId = spec.Requester.Id,
                        Body = spec.IsResolved
                            ? "Confirmed — everything is back to normal on our side. Appreciate the quick turnaround!"
                            : "Thanks, I'll gather the sample payload from our engineering team and attach it shortly.",
                        IsInternalNote = false,
                        CreatedAtUtc = firstRespondedAt.Value.AddMinutes(22)
                    });
                }
            }
            else if (spec.Priority is TicketPriority.Critical or TicketPriority.High)
            {
                comments.Add(new TicketComment
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = org.Id,
                    TicketId = ticket.Id,
                    AuthorId = spec.Requester.Id,
                    Body = "Adding context: this is impacting active customer workflows right now. Happy to hop on a quick call if helpful.",
                    IsInternalNote = false,
                    CreatedAtUtc = createdAt.AddMinutes(7)
                });
            }

            if (spec.IsBreached && ticket.SlaBreachedAtUtc.HasValue)
            {
                audits.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = org.Id,
                    TicketId = ticket.Id,
                    ActorUserId = null,
                    ActorName = "SLA Monitor",
                    Action = AuditAction.SlaBreached,
                    EntityType = nameof(Ticket),
                    EntityId = ticket.Id,
                    FieldName = "IsSlaBreached",
                    OldValue = "False",
                    NewValue = "True",
                    Summary = $"SLA breached on {ticket.TicketNumber}",
                    CreatedAtUtc = ticket.SlaBreachedAtUtc.Value
                });

                outbox.Add(new EmailOutboxMessage
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = org.Id,
                    ToEmail = admin.Email,
                    Subject = $"[SLA Breach] {ticket.TicketNumber}: {ticket.Title}",
                    Body = $"Ticket {ticket.TicketNumber} ({ticket.Priority}) in {org.Name} has breached its SLA target and requires immediate attention.",
                    Status = EmailOutboxStatus.Sent,
                    AttemptCount = 1,
                    SentAtUtc = ticket.SlaBreachedAtUtc.Value,
                    CorrelationType = "SlaBreach",
                    CorrelationId = ticket.Id,
                    CreatedAtUtc = ticket.SlaBreachedAtUtc.Value
                });
            }

            if (spec.IsResolved && resolvedAt.HasValue)
            {
                audits.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = org.Id,
                    TicketId = ticket.Id,
                    ActorUserId = (spec.Assignee ?? admin).Id,
                    ActorName = (spec.Assignee ?? admin).FullName,
                    Action = AuditAction.StatusChanged,
                    EntityType = nameof(Ticket),
                    EntityId = ticket.Id,
                    FieldName = "Status",
                    OldValue = TicketStatus.InProgress.ToString(),
                    NewValue = spec.Status.ToString(),
                    Summary = $"Transitioned {ticket.TicketNumber} to {spec.Status}",
                    CreatedAtUtc = resolvedAt.Value
                });
            }
        }
    }

    private static Dictionary<TicketPriority, SlaPolicy> BuildPolicies(Guid organizationId, DateTime createdAt) =>
        SlaCalculator.GetDefaultPolicies().ToDictionary(
            p => p.Priority,
            p => new SlaPolicy
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                Priority = p.Priority,
                Name = p.Name,
                FirstResponseMinutes = p.FirstResponseMinutes,
                ResolutionMinutes = p.ResolutionMinutes,
                IsActive = true,
                CreatedAtUtc = createdAt
            });

    private static User CreateUser(
        string id,
        Guid organizationId,
        string email,
        string fullName,
        UserRole role,
        string jobTitle,
        string passwordHash,
        DateTime createdAtUtc) =>
        new()
        {
            Id = Guid.Parse(id),
            OrganizationId = organizationId,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = fullName,
            Role = role,
            JobTitle = jobTitle,
            PasswordHash = passwordHash,
            IsActive = true,
            CreatedAtUtc = createdAtUtc
        };

    private enum SlaScenario
    {
        OnTrack,
        AtRiskFirstResponse,
        AtRiskResolution,
        Breached,
        Met
    }

    private sealed record TicketSeedSpec(
        int Sequence,
        string Title,
        string Description,
        TicketStatus Status,
        TicketPriority Priority,
        User Requester,
        User? Assignee,
        int CreatedOffsetMinutes,
        int? FirstResponseOffsetMinutes,
        bool IsResolved,
        bool IsBreached,
        SlaScenario Scenario);
}
