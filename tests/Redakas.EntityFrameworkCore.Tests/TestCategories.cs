namespace Redakas.EntityFrameworkCore.Tests;

/// <summary>
/// Classes that need Docker carry <c>[Trait(TestCategories.Name, TestCategories.RequiresDocker)]</c>,
/// so a machine without it runs the rest: <c>--filter "Category!=RequiresDocker"</c>.
/// </summary>
public static class TestCategories
{
    public const string Name = "Category";

    public const string RequiresDocker = "RequiresDocker";
}
