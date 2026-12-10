// FILE: Roles.cs (SECURITY). The three roles. Using constants avoids spelling mistakes in the code.
namespace ANDtr.Web.Data;

public static class Roles
{
    public const string Employee = "Employee";
    public const string Customer = "Customer";
    public const string Admin = "Admin";

    // All the roles in one list.
    public static readonly IReadOnlyList<string> All = [Employee, Customer, Admin];
}
