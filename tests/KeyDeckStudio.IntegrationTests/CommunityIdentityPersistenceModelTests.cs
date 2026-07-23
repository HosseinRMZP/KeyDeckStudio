using KeyDeckStudio.Community.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityIdentityPersistenceModelTests
{
    [Fact]
    public void ModelContainsOnlyTheFiveReviewedIdentityTables()
    {
        using var context = CreateContext();

        Assert.Equal(
            [
                "IdentityAuthorizationCodes",
                "IdentityExternalIdentities",
                "IdentityRefreshTokens",
                "IdentityUserAccounts",
                "IdentityUserSessions",
            ],
            context.Model.GetEntityTypes()
                .Select(entity => entity.GetTableName())
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public void SensitiveAndExternalValuesHaveExactBoundsAndUniqueIndexes()
    {
        using var context = CreateContext();
        var model = context.Model;
        var externalIdentity = Table(model, "IdentityExternalIdentities");
        var refreshToken = Table(model, "IdentityRefreshTokens");
        var authorizationCode = Table(model, "IdentityAuthorizationCodes");

        Assert.Equal(512, Property(externalIdentity, "Issuer").GetMaxLength());
        Assert.Equal(256, Property(externalIdentity, "Subject").GetMaxLength());
        AssertUniqueIndex(externalIdentity, "Issuer", "Subject");
        Assert.Equal(512, Property(refreshToken, "TokenHash").GetMaxLength());
        AssertUniqueIndex(refreshToken, "TokenHash");
        Assert.Equal(512, Property(authorizationCode, "CodeHash").GetMaxLength());
        Assert.Equal(2048, Property(authorizationCode, "RedirectUri").GetMaxLength());
        Assert.Equal(512, Property(authorizationCode, "StateHash").GetMaxLength());
        Assert.Equal(512, Property(authorizationCode, "NonceHash").GetMaxLength());
        Assert.Equal(43, Property(authorizationCode, "PkceChallenge").GetMaxLength());
        AssertUniqueIndex(authorizationCode, "CodeHash");
    }

    [Fact]
    public void EveryMutableTableUsesOptimisticRevision()
    {
        using var context = CreateContext();

        foreach (var entity in context.Model.GetEntityTypes())
        {
            var revision = Property(entity, "Revision");
            Assert.False(revision.IsNullable);
            Assert.True(revision.IsConcurrencyToken);
        }
    }

    [Fact]
    public void IdentityRelationshipsNeverCascadeDelete()
    {
        using var context = CreateContext();
        var foreignKeys = context.Model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()).ToArray();

        Assert.Equal(5, foreignKeys.Length);
        Assert.All(foreignKeys, foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
    }

    [Fact]
    public void TokenFamilyAndLookupIndexesAreBoundedAndDeterministic()
    {
        using var context = CreateContext();
        var sessions = Table(context.Model, "IdentityUserSessions");
        var tokens = Table(context.Model, "IdentityRefreshTokens");

        AssertUniqueIndex(sessions, "TokenFamilyId");
        AssertIndex(sessions, "UserAccountId", "CreatedAt");
        AssertIndex(tokens, "TokenFamilyId", "CreatedAt");
        AssertIndex(tokens, "SessionId");
    }

    [Fact]
    public void ModelContainsHashesButNoPlaintextCredentialColumn()
    {
        using var context = CreateContext();
        var propertyNames = context.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Select(property => property.Name)
            .ToArray();

        Assert.Contains("TokenHash", propertyNames, StringComparer.Ordinal);
        Assert.Contains("CodeHash", propertyNames, StringComparer.Ordinal);
        Assert.DoesNotContain(propertyNames, name =>
            name.Contains("Password", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Plaintext", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ProviderToken", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("RefreshToken", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("AuthorizationCode", StringComparison.OrdinalIgnoreCase));
    }

    private static CommunityIdentityDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<CommunityIdentityDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options);

    private static IEntityType Table(IModel model, string tableName) =>
        Assert.Single(model.GetEntityTypes(), entity => entity.GetTableName() == tableName);

    private static IProperty Property(IEntityType entity, string propertyName) =>
        Assert.Single(entity.GetProperties(), property => property.Name == propertyName);

    private static void AssertUniqueIndex(IEntityType entity, params string[] properties)
    {
        var index = Assert.Single(entity.GetIndexes(), index =>
            index.Properties.Select(property => property.Name).SequenceEqual(properties));
        Assert.True(index.IsUnique);
    }

    private static void AssertIndex(IEntityType entity, params string[] properties)
    {
        _ = Assert.Single(entity.GetIndexes(), index =>
            index.Properties.Select(property => property.Name).SequenceEqual(properties));
    }
}
