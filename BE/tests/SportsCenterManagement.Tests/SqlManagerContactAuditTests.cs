namespace SportsCenterManagement.Tests;

public sealed partial class SqlLinkedAccountEndpointsTests
{
    [Fact]
    public async Task ReceptionistCannotTakeManagerLoginThroughMemberProfileOnSql()
    {
        using var factory = CreateFactory();
        await FinalScopeAuditTests.AssertManagerContactProtectedAsync(factory);
    }
}
