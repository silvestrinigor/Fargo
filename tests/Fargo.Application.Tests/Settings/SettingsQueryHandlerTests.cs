using Fargo.Application.Common.Actors;
using Fargo.Application.Queries.Settings;
using Fargo.Application.Tests.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;
using Fargo.Core.Settings;
using NSubstitute;

namespace Fargo.Application.Tests.Settings;

public class SettingsQueryHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly ISettingRepository settingRepository = Substitute.For<ISettingRepository>();
    private readonly TestCurrentActor currentActor = new();

    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private SettingsQueryHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), settingRepository, currentActor);

    [Fact]
    public async Task WithoutReadSettings_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditSettings]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => CreateHandler().HandleAsync(new SettingsQuery()));
    }

    [Fact]
    public async Task ShouldListTheGeneralValueBeforeTheScopedOnesAndFilterByKey()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadSettings]);
        settingRepository.GetAllAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<Setting>>(
        [
            Setting.New(SettingKey.AuditLogRetention, null, TimeSpan.FromDays(365), Now, Guid.Empty),
            Setting.New(SettingKey.EventRetention, EventType.Article, TimeSpan.FromDays(30), Now, Guid.Empty),
            Setting.New(SettingKey.EventRetention, null, TimeSpan.FromDays(90), Now, Guid.Empty),
        ]));

        var all = await CreateHandler().HandleAsync(new SettingsQuery());
        var events = await CreateHandler().HandleAsync(new SettingsQuery(SettingKey.EventRetention));

        Assert.Equal(3, all.Count);
        Assert.Equal([null, EventType.Article], events.Select(s => s.Scope));
    }
}
