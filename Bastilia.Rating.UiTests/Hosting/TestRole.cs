namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>Кем открыт портал. Права роли портал вычисляет сам по данным <see cref="SeedData"/>.</summary>
public enum TestRole
{
    /// <summary>Не вошёл.</summary>
    Guest,

    /// <summary>Бастилец. Координирует только проекты <c>maskarad</c> (удалён) и 11.</summary>
    Member,

    /// <summary>Бастилец, координатор нескольких проектов, в том числе <c>letnyaya-shkola</c>.</summary>
    Coordinator,

    /// <summary>Председатель: управляет всеми проектами.</summary>
    President,

    /// <summary>Админ сайта. Ни проектами, ни клубом не управляет.</summary>
    Admin,
}

internal static class TestRoleExtensions
{
    public static int? GetUserId(this TestRole role) => role switch
    {
        TestRole.Guest => null,
        TestRole.Member => SeedData.MemberId,
        TestRole.Coordinator => SeedData.CoordinatorId,
        TestRole.President => SeedData.PresidentId,
        TestRole.Admin => SeedData.SiteAdminId,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
    };

    public static string GetDescription(this TestRole role) => role switch
    {
        TestRole.Guest => "гость",
        TestRole.Member => "участник",
        TestRole.Coordinator => "координатор",
        TestRole.President => "председатель",
        TestRole.Admin => "админ сайта",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
    };
}
