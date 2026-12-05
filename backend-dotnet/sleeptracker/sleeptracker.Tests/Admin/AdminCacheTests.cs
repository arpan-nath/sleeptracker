using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;
namespace sleeptracker.Tests.Admin;

public sealed class AdminCacheTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/Users")]
    [InlineData("/Admin/Audit")]
    [InlineData("/Admin/Articles")]
    [InlineData("/Admin/Equipment")]
    [InlineData("/Admin/WriterApplications")]
    public async Task Pages_admin_interdisent_le_stockage_en_cache(string path)
    {
        var actor = await TestAccounts.CreateAsync(factory, "SuperAdmin");
        using var client = await TestAccounts.LoginAsync(factory, actor);
        using var response = await client.GetAsync(path);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.True(response.Headers.CacheControl?.NoCache);
    }
}
