using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ServiceHub.Api.Data;
using ServiceHub.Api.Tests.Infrastructure;

namespace ServiceHub.Api.Tests;

/// <summary>Its own database with Seed:DemoData on, so the demo rows never leak into the shared test database.</summary>
public class DemoApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Seed:DemoData", "true");
    }
}

public class DemoDataTests(DemoApiFactory factory) : IClassFixture<DemoApiFactory>
{
    [Fact]
    public async Task Demo_seeder_creates_working_accounts_and_published_businesses_once()
    {
        var anon = factory.Anonymous();
        var list = await anon.GetJson("/api/public/businesses?pageSize=20");
        Assert.Equal(6, list["total"]!.GetValue<int>());

        // Every account listed in the README logs in with the shared password and lands in the right workspace.
        (string Phone, string Workspace, string? Role)[] expected =
        [
            ("01900000001", "customer", null),
            ("01900000010", "business", "business_owner"),
            ("01900000011", "business", "business_manager"),
            ("01900000012", "business", "business_staff"),
            ("01900000013", "business", "page_moderator"),
            ("01900000014", "business", "business_analyst"),
            ("01900000020", "administration", "admin"),
            ("01900000021", "moderation", "system_moderator"),
            ("01900000022", "inspection", "inspector"),
            ("01900000024", "administration", "support_agent"),
            ("01900000025", "administration", "platform_analyst"),
        ];
        foreach (var (phone, workspace, role) in expected)
        {
            var api = await factory.LoginAsync(phone, DemoSeeder.Password);
            var workspaces = (await api.GetJson("/api/me/workspaces")).AsArray();
            Assert.Contains(workspaces, w => w.Str("type") == workspace && (role is null || w.Str("roleKey") == role));
        }

        // Running the seeder again changes nothing.
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(new SeedOptions { DemoData = true, SampleZones = true });
        list = await anon.GetJson("/api/public/businesses?pageSize=20");
        Assert.Equal(6, list["total"]!.GetValue<int>());
    }
}
