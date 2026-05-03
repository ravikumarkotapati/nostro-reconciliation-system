namespace Reconciliation.Core.Models;

public sealed record ProcessingResult(
    bool Success,
    bool Duplicate,
    string Status,
    string? ErrorMessage = null)
{
    public static ProcessingResult Processed() =>
        new(true, false, "PROCESSED");

    public static ProcessingResult DuplicateMessage() =>
        new(true, true, "DUPLICATE");

    public static ProcessingResult Failed(string error) =>
        new(false, false, "FAILED", error);
}