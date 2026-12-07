using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Fargo.Infrastructure.Tests.Persistence;

public class EntityEventModelTests
{
    // Builds the PostgreSQL model without opening a connection.
    private static IModel RelationalModel()
    {
        var options = new DbContextOptionsBuilder<FargoDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var context = new FargoDbContext(options);

        return context.GetService<IDesignTimeModel>().Model;
    }

    public static TheoryData<Type, Type, string> Events => new()
    {
        { typeof(UserEvent), typeof(Actor), "user_events" },
        { typeof(ServiceAccountEvent), typeof(Actor), "service_account_events" },
        { typeof(UserGroupEvent), typeof(UserGroup), "user_group_events" },
        { typeof(PartitionEvent), typeof(Partition), "partition_events" },
    };

    [Theory]
    [MemberData(nameof(Events))]
    public void Events_AreStoredInTheirOwnTableAndDeletedWithTheirOwner(Type eventType, Type ownerType, string table)
    {
        var entity = RelationalModel().FindEntityType(eventType)!;

        Assert.Equal(table, entity.GetTableName());
        Assert.Equal(typeof(Event), entity.BaseType!.ClrType);

        var foreignKey = entity.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == ownerType);

        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
    }

    [Theory]
    [MemberData(nameof(Events))]
    public void Events_ChangedFieldsIsATextArray(Type eventType, Type ownerType, string table)
    {
        _ = ownerType;
        _ = table;

        var property = RelationalModel().FindEntityType(eventType)!.FindProperty("ChangedFields")!;

        Assert.Equal("text[]", property.GetColumnType());
    }
}
