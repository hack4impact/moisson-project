namespace MoissonMontreal.Core.Authorization;

/// <summary>
/// Codes of the roles, exactly as stored in the <c>code</c> column of the roles table.
/// Use these constants instead of typing the codes by hand.
/// </summary>
public static class RoleCodes
{
    /// <summary>
    /// Philanthropy team: enters or imports donations, manages donors, prepares receipts and issues them once approved.
    /// </summary>
    public const string Philanthropy = "Philanthropy";

    /// <summary>
    /// Supply director: first-level approval of receipts.
    /// </summary>
    public const string SupplyDirector = "SupplyDirector";

    /// <summary>
    /// Finance team: second-level approval of receipts, history and data export.
    /// </summary>
    public const string Finance = "Finance";

    /// <summary>
    /// Administrator: everything, plus accounts, the price grid and the quality percentages.
    /// </summary>
    public const string Admin = "Admin";

    /// <summary>
    /// Executive director: third-level approval of receipts, the last one before they are issued, and history.
    /// </summary>
    public const string ExecutiveDirector = "ExecutiveDirector";

    /// <summary>
    /// Codes of every role, used when any active employee is allowed regardless of their role.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = [Philanthropy, SupplyDirector, Finance, Admin, ExecutiveDirector];
}
