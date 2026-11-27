namespace sleeptracker.DTOs.Common;

public sealed record FieldError(string Field, string Code, string MessageKey);
