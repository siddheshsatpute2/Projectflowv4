using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace ProjectFlow.Tests;

public sealed class AuthAndTenantTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public AuthAndTenantTests(ApiFactory factory) => _factory = factory;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<(string AdminEmail, string AdminPassword, Guid CompanyId)> CreateCompanyAsync(HttpClient superAdmin, string name, string code)
    {
        var adminEmail = $"admin-{code.ToLowerInvariant()}@test.local";
        var response = await superAdmin.PostAsJsonAsync("/api/companies", new
        {
            name, code, adminEmail, adminPassword = "Company#123", adminFullName = $"{name} Admin"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (adminEmail, "Company#123", body.GetProperty("company").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/customers");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.SuperAdminEmail, password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Super_admin_can_login_and_read_me()
    {
        var client = _factory.CreateClient();
        var token = await LoginAsync(client, ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        var body = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("SuperAdmin", body.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Employee_without_permission_gets_403_on_delete()
    {
        var client = _factory.CreateClient();
        var superToken = await LoginAsync(client, ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        var (adminEmail, adminPassword, _) = await CreateCompanyAsync(client, "Perm Co", "PERMCO");
        var adminToken = await LoginAsync(client, adminEmail, adminPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var createCustomer = await client.PostAsJsonAsync("/api/customers", new { code = "C1", name = "First Customer" });
        Assert.Equal(HttpStatusCode.Created, createCustomer.StatusCode);
        var customer = await createCustomer.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = customer.GetProperty("id").GetGuid();

        // An employee has Customers.View but not Customers.Delete.
        var userResponse = await client.PostAsJsonAsync("/api/users", new
        {
            email = "employee-perm@test.local", password = "Employee#123", fullName = "Employee One", role = "Employee"
        });
        Assert.Equal(HttpStatusCode.OK, userResponse.StatusCode);

        var employeeToken = await LoginAsync(client, "employee-perm@test.local", "Employee#123");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);

        var view = await client.GetAsync("/api/customers");
        Assert.Equal(HttpStatusCode.OK, view.StatusCode);

        var delete = await client.DeleteAsync($"/api/customers/{customerId}");
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Company_cannot_read_another_companys_customer()
    {
        var client = _factory.CreateClient();
        var superToken = await LoginAsync(client, ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        var (emailA, passwordA, _) = await CreateCompanyAsync(client, "Alpha Industries", "ALPHA");
        var (emailB, passwordB, _) = await CreateCompanyAsync(client, "Beta Works", "BETA");

        // Company A creates a customer.
        var tokenA = await LoginAsync(client, emailA, passwordA);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        var created = await client.PostAsJsonAsync("/api/customers", new { code = "A-001", name = "Alpha Customer" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var customerId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Company B cannot list it and cannot read it by id (IDOR).
        var tokenB = await LoginAsync(client, emailB, passwordB);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);

        var list = await client.GetFromJsonAsync<JsonElement>("/api/customers");
        Assert.Equal(0, list.GetProperty("total").GetInt32());

        var byId = await client.GetAsync($"/api/customers/{customerId}");
        Assert.Equal(HttpStatusCode.NotFound, byId.StatusCode);

        var update = await client.PutAsJsonAsync($"/api/customers/{customerId}", new { code = "HACK", name = "Hijacked" });
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);

        var delete = await client.DeleteAsync($"/api/customers/{customerId}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Super_admin_can_suspend_a_company_and_its_users_cannot_log_in()
    {
        var client = _factory.CreateClient();
        var superToken = await LoginAsync(client, ApiFactory.SuperAdminEmail, ApiFactory.SuperAdminPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        var (adminEmail, adminPassword, companyId) = await CreateCompanyAsync(client, "Suspend Co", "SUSP");

        var suspend = await client.PostAsJsonAsync($"/api/companies/{companyId}/suspend", new { reason = "Non payment" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = adminEmail, password = adminPassword });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);

        var reactivate = await client.PostAsync($"/api/companies/{companyId}/activate", null);
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);

        var loginAgain = await client.PostAsJsonAsync("/api/auth/login", new { email = adminEmail, password = adminPassword });
        Assert.Equal(HttpStatusCode.OK, loginAgain.StatusCode);
    }
}
