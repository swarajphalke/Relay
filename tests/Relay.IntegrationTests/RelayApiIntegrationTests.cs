using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Relay.Application.DTOs.Auth;
using Relay.Application.DTOs.Tickets;
using Relay.Domain.Enums;

namespace Relay.IntegrationTests;

public sealed class RelayApiIntegrationTests : IClassFixture<RelayWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RelayWebApplicationFactory _factory;

    public RelayApiIntegrationTests(RelayWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, AuthResponse Auth, string RefreshCookie)> LoginAsAsync(string email, string password = "Password123!")
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();

        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        var cookieHeader = resp.Headers.GetValues("Set-Cookie").First();
        var cookiePair = cookieHeader.Split(';')[0];

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth, cookiePair);
    }

    [Fact]
    public async Task TenantIsolation_OrgBCannotAccessOrListOrgATicket()
    {
        var (acmeClient, _, _) = await LoginAsAsync("admin@acme.demo");
        var (nsClient, _, _) = await LoginAsAsync("admin@northstar.demo");

        var createResp = await acmeClient.PostAsJsonAsync("/api/tickets", new
        {
            title = "Acme confidential network outage",
            description = "Detailed internal diagnostic trace for Acme only.",
            priority = "High"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var created = (await createResp.Content.ReadFromJsonAsync<TicketDetailDto>(JsonOptions))!;

        // Org B trying to read Org A's ticket by ID must get 404 (filtered out by Global Query Filter).
        var crossRead = await nsClient.GetAsync($"/api/tickets/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, crossRead.StatusCode);

        // Org B list must never include Org A's ticket.
        var nsList = await nsClient.GetFromJsonAsync<PagedResult<TicketListItemDto>>("/api/tickets?pageSize=100", JsonOptions);
        Assert.NotNull(nsList);
        Assert.DoesNotContain(nsList.Items, t => t.Id == created.Id);
    }

    [Fact]
    public async Task RefreshTokenRotation_RotatesCookieAndRejectsReusedToken()
    {
        var (client, _, firstCookie) = await LoginAsAsync("agent@acme.demo");

        var refreshReq1 = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshReq1.Headers.Add("Cookie", firstCookie);
        var refreshResp1 = await client.SendAsync(refreshReq1);
        Assert.Equal(HttpStatusCode.OK, refreshResp1.StatusCode);

        var secondCookie = refreshResp1.Headers.GetValues("Set-Cookie").First().Split(';')[0];
        Assert.NotEqual(firstCookie, secondCookie);

        // Replaying the already-rotated refresh cookie must trigger reuse detection (401).
        var reuseReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        reuseReq.Headers.Add("Cookie", firstCookie);
        var reuseResp = await client.SendAsync(reuseReq);
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResp.StatusCode);
    }

    [Fact]
    public async Task OptimisticConcurrency_StaleRowVersionReturns409Conflict()
    {
        var (client, _, _) = await LoginAsAsync("admin@acme.demo");

        var createResp = await client.PostAsJsonAsync("/api/tickets", new
        {
            title = "Concurrency verification ticket",
            description = "Testing RowVersion optimistic concurrency returns 409 Conflict.",
            priority = "Medium"
        });
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<TicketDetailDto>(JsonOptions))!;
        var originalRowVersion = created.RowVersion;

        // First update succeeds and advances RowVersion.
        var update1 = await client.PatchAsJsonAsync($"/api/tickets/{created.Id}", new
        {
            rowVersion = originalRowVersion,
            status = nameof(TicketStatus.InProgress)
        });
        Assert.Equal(HttpStatusCode.OK, update1.StatusCode);

        // Second update with stale RowVersion must return 409 Conflict.
        var update2 = await client.PatchAsJsonAsync($"/api/tickets/{created.Id}", new
        {
            rowVersion = originalRowVersion,
            status = nameof(TicketStatus.Waiting)
        });
        Assert.Equal(HttpStatusCode.Conflict, update2.StatusCode);
    }

    [Fact]
    public async Task CustomerRbac_CannotSeeOrPostInternalNotes()
    {
        var (agentClient, _, _) = await LoginAsAsync("agent@acme.demo");
        var (customerClient, _, _) = await LoginAsAsync("customer@acme.demo");

        var createResp = await customerClient.PostAsJsonAsync("/api/tickets", new
        {
            title = "Customer RBAC privacy check",
            description = "Ensuring internal notes remain completely hidden from customers.",
            priority = "Low"
        });
        createResp.EnsureSuccessStatusCode();
        var ticket = (await createResp.Content.ReadFromJsonAsync<TicketDetailDto>(JsonOptions))!;

        var noteResp = await agentClient.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comments", new
        {
            body = "Top secret internal engineering note.",
            isInternalNote = true
        });
        Assert.Equal(HttpStatusCode.Created, noteResp.StatusCode);

        var customerComments = await customerClient.GetFromJsonAsync<CursorPageResult<TicketCommentDto>>(
            $"/api/tickets/{ticket.Id}/comments?limit=20", JsonOptions);
        Assert.NotNull(customerComments);
        Assert.DoesNotContain(customerComments.Items, c => c.IsInternalNote);

        var forbiddenAttempt = await customerClient.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comments", new
        {
            body = "Attempting unauthorized internal note",
            isInternalNote = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAttempt.StatusCode);
    }
}
