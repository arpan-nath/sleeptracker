// Tests d'architecture (NetArchTest) : les contrôleurs et les ViewModels passent par les services, jamais par le DbContext ;
// le calculateur du Score de Sommeil reste un calcul pur, sans EF Core ; MailKit reste derrière IEmailSender.
using System.Reflection;
using NetArchTest.Rules;
using sleeptracker.Controllers;
using sleeptracker.Data;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Tests.Architecture;

public class ArchitectureTests
{
    private static readonly Assembly App = typeof(TrackingController).Assembly;

    [Theory]
    [InlineData("sleeptracker.Controllers")]        // Controllers/ (dont Controllers/Mvc/)
    [InlineData("sleeptracker.Models.ViewModels")]  // ViewModels/ (namespace conservé)
    public void Controleurs_et_ViewModels_ne_dependent_pas_du_DbContext(string ns)
    {
        var types = Types.InAssembly(App).That().ResideInNamespace(ns);
        // Garde-fou : un namespace renommé ne doit pas rendre le test vide, donc toujours vert.
        Assert.NotEmpty(types.GetTypes());

        var result = types.ShouldNot().HaveDependencyOn(typeof(ApplicationDbContext).FullName).GetResult();

        Assert.True(result.IsSuccessful, Echecs(result));
    }

    [Fact]
    public void SleepScoreCalculator_ne_depend_pas_d_EF_Core()
    {
        var types = Types.InAssembly(App).That().HaveName(nameof(SleepScoreCalculator));
        Assert.Single(types.GetTypes());

        var result = types.ShouldNot().HaveDependencyOn("Microsoft.EntityFrameworkCore").GetResult();

        Assert.True(result.IsSuccessful, Echecs(result));
    }

    [Theory]
    [InlineData("MailKit")]
    [InlineData("MimeKit")]
    public void Seul_le_service_de_courriel_depend_de_MailKit(string library)
    {
        // Les autres couches passent par IEmailSender : changer de librairie ne touche que Services/Email.
        var result = Types.InAssembly(App).That().DoNotResideInNamespace("sleeptracker.Services.Email")
            .ShouldNot().HaveDependencyOn(library).GetResult();

        Assert.True(result.IsSuccessful, Echecs(result));
    }

    [Fact]
    public void Seul_le_moteur_PDF_des_rapports_depend_de_QuestPDF()
    {
        // Les rapports passent par IReportPdfRenderer : changer de moteur PDF ne touche que Services/Reports/Pdf.
        var result = Types.InAssembly(App).That().DoNotResideInNamespace("sleeptracker.Services.Reports.Pdf")
            .ShouldNot().HaveDependencyOn("QuestPDF").GetResult();

        Assert.True(result.IsSuccessful, Echecs(result));
    }

    private static string Echecs(TestResult result) =>
        "Types en infraction : " + string.Join(", ", result.FailingTypeNames ?? []);
}
