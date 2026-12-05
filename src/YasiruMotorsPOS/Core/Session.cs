namespace YasiruMotorsPOS.Core;

public sealed class CurrentUser
{
    public string UserId { get; set; }
    public string FullName { get; set; }
    public string Username { get; set; }
    public string Role { get; set; }
    public bool IsAdmin => string.Equals(Role, Roles.Admin, StringComparison.OrdinalIgnoreCase);
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Cashier = "Cashier";
}

public static class Session
{
    public static CurrentUser User { get; set; }
    public static bool IsAdmin => User != null && User.IsAdmin;
}

/// <summary>Used for expected business-rule failures (shown as a warning, not a crash).</summary>
public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
}

public static class Constants
{
    public const string WalkInCustomerId = "C0000";
    public static readonly string[] PaymentMethods = { "Cash", "Card", "Bank Transfer", "Credit", "Split Payment" };
    public static readonly string[] PayOutMethods = { "Cash", "Card", "Bank Transfer", "Cheque" };
    public static readonly string[] ExpenseCategories =
        { "Rent", "Electricity", "Water", "Salary", "Transport", "Telephone / Internet", "Maintenance", "Other" };
}
