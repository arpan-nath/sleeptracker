namespace sleeptracker.DTOs.Common;

public sealed record SaveResult<TStatus>(TStatus Status, IReadOnlyList<FieldError> Errors)
    where TStatus : struct, Enum
{
    public static implicit operator SaveResult<TStatus>(TStatus status) => new(status, Array.Empty<FieldError>());
}
