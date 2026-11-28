// Adresse affichée sur la page des rapports : première lettre, puis le domaine (issue #35).
using sleeptracker.Services.Reports;

namespace sleeptracker.Tests.Reports;

public class EmailMaskTests
{
    [Theory]
    [InlineData("alice@exemple.com", "a•••@exemple.com")]
    [InlineData("a@exemple.com", "a•••@exemple.com")]
    [InlineData("pas-une-adresse", "•••")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Adresse_masquee(string? email, string? expected) => Assert.Equal(expected, EmailMask.Mask(email));
}
