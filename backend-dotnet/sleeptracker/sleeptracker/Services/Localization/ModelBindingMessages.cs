// Services/Localization/ModelBindingMessages.cs — messages du binder MVC (valeur non convertible, ex. « abc » dans un
// nombre, ou valeur obligatoire manquante), localisés comme les DataAnnotations. Sans cela, MVC les écrit en anglais
// (« The value 'abc' is not valid for SleepOnsetMinutes. ») quelle que soit la culture.
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Localization;

namespace sleeptracker.Services.Localization;

public static class ModelBindingMessages
{
    // Clés de SharedResource.{fr,en,es}.resx. Le message ne reprend pas le nom technique du champ : il est affiché
    // sous le champ concerné (aria-describedby).
    public const string InvalidValue = "The value '{0}' is not valid.";
    public const string InvalidUnknownValue = "The value is not valid.";
    public const string RequiredValue = "A value is required.";
    public const string NotANumber = "The value must be a number.";

    public static void Localize(DefaultModelBindingMessageProvider messages, IStringLocalizer localizer)
    {
        messages.SetAttemptedValueIsInvalidAccessor((value, _) => localizer[InvalidValue, value]);
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => localizer[InvalidValue, value]);
        messages.SetValueIsInvalidAccessor(value => localizer[InvalidValue, value]);
        messages.SetUnknownValueIsInvalidAccessor(_ => localizer[InvalidUnknownValue]);
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => localizer[InvalidUnknownValue]);
        messages.SetValueMustNotBeNullAccessor(_ => localizer[RequiredValue]);
        messages.SetMissingBindRequiredValueAccessor(_ => localizer[RequiredValue]);
        messages.SetMissingKeyOrValueAccessor(() => localizer[RequiredValue]);
        messages.SetMissingRequestBodyRequiredValueAccessor(() => localizer[RequiredValue]);
        messages.SetValueMustBeANumberAccessor(_ => localizer[NotANumber]);
        messages.SetNonPropertyValueMustBeANumberAccessor(() => localizer[NotANumber]);
    }
}
