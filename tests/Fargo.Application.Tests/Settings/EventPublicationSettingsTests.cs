using Fargo.Application.Commands.Settings;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.IntegrationEvents;
using Fargo.Application.Queries.Settings;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Settings;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Settings;

public class EventPublicationSettingsTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly IEventPublicationSettingRepository repository = Substitute.For<IEventPublicationSettingRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Query_ShouldReturnEveryKnownType_DefaultingToEnabled()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadSystem]);
        repository.GetAllAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<EventPublicationSetting>>(
        [
            EventPublicationSetting.New(IntegrationEventTypes.ArticleCreated, false, clock.GetUtcNow(), currentActor.Guid),
        ]));

        var handler = new EventPublicationSettingsQueryHandler(
            ActorTestFactory.Resolver(userRepository), repository, currentActor);

        var result = await handler.HandleAsync(new EventPublicationSettingsQuery());

        Assert.Equal(IntegrationEventTypes.All.Count, result.Count);
        Assert.False(result.Single(x => x.EventType == IntegrationEventTypes.ArticleCreated).IsEnabled);
        Assert.True(result.Single(x => x.EventType == IntegrationEventTypes.ArticleEdited).IsEnabled);
    }

    [Fact]
    public async Task Query_WithoutReadSystem_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditSystem]);
        var handler = new EventPublicationSettingsQueryHandler(
            ActorTestFactory.Resolver(userRepository), repository, currentActor);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(
            () => handler.HandleAsync(new EventPublicationSettingsQuery()));
    }

    [Fact]
    public async Task Set_ShouldAddAnExactKnownType()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditSystem]);
        var handler = new EventPublicationSetCommandHandler(
            ActorTestFactory.Resolver(userRepository), repository, currentActor, clock);

        await handler.HandleAsync(new EventPublicationSetCommand(
            IntegrationEventTypes.ArticleCreated, new EventPublicationSetDto(false)));

        repository.Received(1).Add(Arg.Is<EventPublicationSetting>(x =>
            x.EventType == IntegrationEventTypes.ArticleCreated
            && !x.IsEnabled
            && x.UpdatedAt == clock.GetUtcNow()
            && x.UpdatedByActorGuid == currentActor.Guid));
    }

    [Fact]
    public async Task Set_UnknownType_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditSystem]);
        var handler = new EventPublicationSetCommandHandler(
            ActorTestFactory.Resolver(userRepository), repository, currentActor, clock);

        var exception = await Assert.ThrowsAsync<FargoApplicationException>(() => handler.HandleAsync(
            new EventPublicationSetCommand("article.*", new EventPublicationSetDto(false))));

        Assert.Equal(FargoErrorCodes.SettingEventTypeUnknown, exception.Code);
    }
}
