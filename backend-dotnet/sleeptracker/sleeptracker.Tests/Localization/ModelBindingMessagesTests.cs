// Messages du binder MVC (valeur non convertible ou manquante) : traduits dans les trois langues de l'interface.
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Localization;

namespace sleeptracker.Tests.Localization;

public class ModelBindingMessagesTests
{
    private static DefaultModelBindingMessageProvider Messages()
    {
        var factory = new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance);
        var messages = new DefaultModelBindingMessageProvider();
        ModelBindingMessages.Localize(messages, factory.Create(typeof(SharedResource)));
        return messages;
    }

    private static T InCulture<T>(string culture, Func<T> action)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try { return action(); }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Theory]
    [InlineData("fr", "La valeur « abc » n’est pas valide.")]
    [InlineData("en", "The value 'abc' is not valid.")]
    [InlineData("es", "El valor «abc» no es válido.")]
    public void Valeur_non_convertible_est_traduite_sans_nom_technique_du_champ(string culture, string expected)
    {
        var messages = Messages();

        Assert.Equal(expected, InCulture(culture, () => messages.AttemptedValueIsInvalidAccessor("abc", "SleepOnsetMinutes")));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("es")]
    public void Tous_les_messages_du_binder_sont_traduits(string culture)
    {
        var messages = Messages();

        var texts = InCulture(culture, () => new[]
        {
            messages.ValueIsInvalidAccessor("abc"),
            messages.UnknownValueIsInvalidAccessor("StressLevel"),
            messages.ValueMustNotBeNullAccessor("abc"),
            messages.ValueMustBeANumberAccessor("StressLevel")
        });

        Assert.DoesNotContain(ModelBindingMessages.InvalidValue.Replace("{0}", "abc"), texts);
        Assert.DoesNotContain(ModelBindingMessages.InvalidUnknownValue, texts);
        Assert.DoesNotContain(ModelBindingMessages.RequiredValue, texts);
        Assert.DoesNotContain(ModelBindingMessages.NotANumber, texts);
    }
}
