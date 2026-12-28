using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ProjectFlow.Tests;

public sealed class WorkflowTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public WorkflowTests(ApiFactory factory) => _factory = factory;

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task Approved_purchase_order_generates_a_project_with_stages_and_progress()
    {
        var client = _factory.CreateClient();

        var superToken = await LoginAsync(client, ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        var companyResponse = await client.PostAsJsonAsync("/api/companies", new
        {
            name = "Workflow Manufacturing", code = "WFLOW",
            adminEmail = "admin-wflow@test.local", adminPassword = "Company#123", adminFullName = "Workflow Admin"
        });
        Assert.Equal(HttpStatusCode.Created, companyResponse.StatusCode);

        var adminToken = await LoginAsync(client, "admin-wflow@test.local", "Company#123");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var branchResponse = await client.PostAsJsonAsync("/api/branches", new { name = "Head Office", code = "HO" });
        Assert.Equal(HttpStatusCode.Created, branchResponse.StatusCode);

        var customerResponse = await client.PostAsJsonAsync("/api/customers", new { code = "WF-001", name = "Workflow Customer" });
        Assert.Equal(HttpStatusCode.Created, customerResponse.StatusCode);
        var customerId = (await customerResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var poResponse = await client.PostAsJsonAsync("/api/purchase-orders", new
        {
            customerId, poNumber = "PO-WF-001", projectName = "Ship Spare Batch", quantity = 10,
            poDate = DateTime.UtcNow, deliveryDate = DateTime.UtcNow.AddDays(60), value = 500000
        });
        Assert.Equal(HttpStatusCode.Created, poResponse.StatusCode);
        var poId = (await poResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Draft -> submit -> approve
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchase-orders/{poId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/purchase-orders/{poId}/approve", null)).StatusCode);

        // An approved PO is locked: editing must be rejected.
        var lockedEdit = await client.PutAsJsonAsync($"/api/purchase-orders/{poId}", new
        {
            customerId, poNumber = "PO-WF-001", projectName = "Changed", quantity = 10,
            poDate = DateTime.UtcNow, value = 1
        });
        Assert.Equal(HttpStatusCode.Conflict, lockedEdit.StatusCode);

        // Generate the project from the approved PO.
        var projectResponse = await client.PostAsJsonAsync($"/api/purchase-orders/{poId}/generate-project", new { priority = "High" });
        Assert.Equal(HttpStatusCode.Created, projectResponse.StatusCode);
        var projectId = (await projectResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var project = await client.GetFromJsonAsync<JsonElement>($"/api/projects/{projectId}");
        var stages = project.GetProperty("stages").EnumerateArray().ToList();
        Assert.Equal(15, stages.Count);
        Assert.Equal("Design", stages[0].GetProperty("name").GetString());

        var stage1Id = stages[0].GetProperty("id").GetGuid();
        var stage3Id = stages[2].GetProperty("id").GetGuid();

        // Stage 3 depends on stage 2, which is not complete yet -> blocked.
        var blocked = await client.PutAsJsonAsync($"/api/projects/{projectId}/stages/{stage3Id}",
            new { status = "InProgress", progressPercent = 10, overrideDependencies = false });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        // Completing stage 1 recalculates the project's weighted progress.
        var complete = await client.PutAsJsonAsync($"/api/projects/{projectId}/stages/{stage1Id}",
            new { status = "Completed", progressPercent = 100, overrideDependencies = false });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        var after = await client.GetFromJsonAsync<JsonElement>($"/api/projects/{projectId}");
        var progress = after.GetProperty("project").GetProperty("progressPercent").GetDecimal();
        Assert.True(progress > 0, $"Expected progress > 0 but was {progress}");

        // An authorized user can override the dependency gate.
        var overridden = await client.PutAsJsonAsync($"/api/projects/{projectId}/stages/{stage3Id}",
            new { status = "InProgress", progressPercent = 10, overrideDependencies = true });
        Assert.Equal(HttpStatusCode.OK, overridden.StatusCode);
    }
}
