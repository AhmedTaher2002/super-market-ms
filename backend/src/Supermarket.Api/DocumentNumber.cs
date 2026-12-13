namespace Supermarket.Api;

/// <summary>
/// Document numbers come from the row's own identity, never from a count of the rows before it. A count is read
/// before the row exists, so two tills ringing at the same instant read the same number and one of them fails on the
/// unique index; an identity is assigned by the database and cannot repeat. The row is inserted under a temporary
/// value, the number is written in the same transaction, and the temporary value never reaches a customer.
/// </summary>
public static class DocumentNumber
{
    public static string Temporary() => $"tmp-{Guid.NewGuid():N}";

    public static string For(string prefix, DateTimeOffset at, int id) => $"{prefix}-{at:yyyyMMdd}-{id:D4}";
}
