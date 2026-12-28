using System.Text.Json;

namespace ProjectFlow.Api.Infrastructure;

/// <summary>One entry of superadmins.json — edited on GitHub, applied at the next API start.</summary>
public sealed class SuperAdminEntry
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string? FullName { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>
/// Reads the super admin list from superadmins.json (local file) or, when SuperAdmins:Url is set,
/// from the raw GitHub URL of that file — so editing the file on GitHub and restarting the API is enough.
/// </summary>
public sealed class SuperAdminDirectory(
    IHostEnvironment environment,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<SuperAdminDirectory> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string FilePath
    {
        get
        {
            var configured = configuration["SuperAdmins:File"] ?? "superadmins.json";
            return Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath, configured);
        }
    }

    public async Task<IReadOnlyList<SuperAdminEntry>> ReadAsync(CancellationToken ct = default)
    {
        var url = configuration["SuperAdmins:Url"];
        if (!string.IsNullOrWhiteSpace(url))
        {
            try
            {
                var client = httpClientFactory.CreateClient("superadmins");
                client.Timeout = TimeSpan.FromSeconds(10);
                var json = await client.GetStringAsync(url, ct);
                var fromUrl = Parse(json);
                logger.LogInformation("superadmins.json loaded from {Url} ({Count} entries).", url, fromUrl.Count);
                return fromUrl;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not fetch superadmins from {Url}; falling back to the local file.", url);
            }
        }

        try
        {
            if (!File.Exists(FilePath))
            {
                logger.LogWarning("superadmins.json not found at {Path}.", FilePath);
                return [];
            }
            return Parse(await File.ReadAllTextAsync(FilePath, ct));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not read {Path}.", FilePath);
            return [];
        }
    }

    private static IReadOnlyList<SuperAdminEntry> Parse(string json)
    {
        var document = JsonSerializer.Deserialize<SuperAdminFile>(json, JsonOptions);
        return (document?.SuperAdmins ?? [])
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Username) && !string.IsNullOrWhiteSpace(entry.Password))
            .ToList();
    }

    private sealed class SuperAdminFile
    {
        public List<SuperAdminEntry>? SuperAdmins { get; set; }
    }
}
