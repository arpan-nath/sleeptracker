using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;
using sleeptracker.Tests.Support;
using UglyToad.PdfPig;

namespace sleeptracker.Tests.Admin;

public sealed class ManualWriterApplicationsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed class EnvironmentStub(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; }=name;
        public string ApplicationName { get; set; }="Tests";
        public string ContentRootPath { get; set; }="";
        public IFileProvider ContentRootFileProvider { get; set; }=new NullFileProvider();
    }

    [Fact]
    public async Task Jeu_varie_reexecutable_sans_ecraser_les_decisions()
    {
        await TestAccounts.CreateAsync(factory,"SuperAdmin");
        await TestAccounts.CreateAsync(factory,"Redacteur");
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users=scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        using var services=new ServiceCollection().AddSingleton<IHostEnvironment>(new EnvironmentStub("Development"))
            .AddSingleton(db).AddSingleton(users).AddSingleton(TimeProvider.System).BuildServiceProvider();
        await ManualWriterApplications.SeedAsync(services);
        var applications=await db.WriterApplications.Where(a=>a.UserId.StartsWith("manual-writers85-")).OrderBy(a=>a.UserId).ToListAsync();
        Assert.Equal(60,applications.Count);
        Assert.Equal(24,applications.Count(a=>a.Status==WriterApplicationStatus.Pending));
        Assert.Equal(24,applications.Count(a=>a.Status==WriterApplicationStatus.Rejected));
        Assert.Equal(12,applications.Count(a=>a.Status==WriterApplicationStatus.Accepted));
        Assert.True(applications.Select(a=>a.SubmittedAt.Date).Distinct().Count()>20);
        foreach(var application in applications)
        {
            var user=await users.FindByIdAsync(application.UserId);
            Assert.Equal(application.Status==WriterApplicationStatus.Accepted,await users.IsInRoleAsync(user!,"Redacteur"));
            Assert.True(user!.CreatedAt<application.SubmittedAt);
            if(application.Status==WriterApplicationStatus.Pending)
            {
                Assert.Null(application.DecidedAt);
                using var pdf=PdfDocument.Open(application.CvContent!);
                Assert.Contains("CV FICTIF",pdf.GetPage(1).Text);
            }
            else
            {
                Assert.Null(application.CvContent);
                Assert.True(application.DecidedAt>application.SubmittedAt);
                Assert.True(application.DecidedAt<DateTime.UtcNow);
            }
        }
        var originalDate=applications[0].SubmittedAt;
        applications[0].Motivation="Modification manuelle à conserver";
        await db.SaveChangesAsync();
        await ManualWriterApplications.SeedAsync(services);
        Assert.Equal(60,await db.WriterApplications.CountAsync(a=>a.UserId.StartsWith("manual-writers85-")));
        var preserved=await db.WriterApplications.SingleAsync(a=>a.UserId=="manual-writers85-001");
        Assert.Equal(originalDate,preserved.SubmittedAt);
        Assert.Equal("Modification manuelle à conserver",preserved.Motivation);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Interdit_hors_developpement(string environment)
    {
        using var services=new ServiceCollection().AddSingleton<IHostEnvironment>(new EnvironmentStub(environment)).BuildServiceProvider();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>ManualWriterApplications.SeedAsync(services));
    }
}
