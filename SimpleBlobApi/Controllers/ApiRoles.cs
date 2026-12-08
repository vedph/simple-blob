namespace SimpleBlobApi.Controllers;

/// <summary>
/// The role sets used to authorize the BLOB API endpoints.
/// </summary>
internal static class ApiRoles
{
    /// <summary>
    /// Roles allowed to browse (list) items.
    /// </summary>
    public const string Browsers = "admin,browser";

    /// <summary>
    /// Roles allowed to add, update or delete items and their data.
    /// </summary>
    public const string Writers = "admin,browser,writer";
}
