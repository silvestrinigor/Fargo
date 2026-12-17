using Fargo.Application.Exceptions.Settings;
using Fargo.Application.Commands.Settings;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.Persistence.Repositories;
using Fargo.Application.Tests.Common;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Events;
using Fargo.Core.Settings;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Fargo.Application.Tests.Settings;

public class SettingSetCommandHandlerTests
{
    private readonly IUserRepository userRepository = Substitute.For<IUserRepository>();
    private readonly ISettingRepository settingRepository = Substitute.For<ISettingRepository>();
    private readonly IRetentionRepository retentionRepository = Substitute.For<IRetentionRepository>();
    private readonly TestCurrentActor currentActor = new();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private static readonly TimeSpan NinetyDays = TimeSpan.FromDays(90);

    public SettingSetCommandHandlerTests()
    {
        settingRepository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Setting>>([]));
    }

    private SettingSetCommandHandler CreateHandler()
        => new(ActorTestFactory.Resolver(userRepository), settingRepository, retentionRepository, currentActor, clock);

    private void Permitted()
        => ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.EditSettings]);

    private void Existing(Setting setting)
        => settingRepository.GetAsync(setting.Key, setting.Scope, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Setting?>(setting));

    [Fact]
    public async Task WithoutEditSettings_ShouldThrow()
    {
        ActorTestFactory.ConfigureUserActor(userRepository, currentActor.Guid, [ActionType.ReadSettings]);

        await Assert.ThrowsAsync<ActorPermissionDeniedFargoApplicationException>(() => CreateHandler().HandleAsync(
            new SettingSetCommand(SettingKey.EventRetention, new SettingSetDto(Value: NinetyDays))));

        settingRepository.DidNotReceive().Add(Arg.Any<Setting>());
    }

    [Fact]
    public async Task NewValue_WithoutOlderData_ShouldAddIt()
    {
        Permitted();

        await CreateHandler().HandleAsync(
            new SettingSetCommand(SettingKey.EventRetention, new SettingSetDto(EventType.Article, NinetyDays)));

        settingRepository.Received(1).Add(Arg.Is<Setting>(s => s != null &&
            s.Key == SettingKey.EventRetention
            && s.Scope == EventType.Article
            && s.Value == NinetyDays
            && s.UpdatedByActorGuid == currentActor.Guid
            && s.UpdatedAt == clock.GetUtcNow()));

        await retentionRepository.Received(1).AnyEventBeforeAsync(
            Arg.Is<IReadOnlyCollection<EventType>>(t => t != null && t.SequenceEqual(new[] { EventType.Article })),
            clock.GetUtcNow() - NinetyDays,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValueThatDeletesData_WithoutAcknowledgement_ShouldThrowAndChangeNothing()
    {
        Permitted();
        retentionRepository.AnyEventBeforeAsync(Arg.Any<IReadOnlyCollection<EventType>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var exception = await Assert.ThrowsAsync<SettingDataLossNotAcknowledgedFargoApplicationException>(() => CreateHandler().HandleAsync(
            new SettingSetCommand(SettingKey.EventRetention, new SettingSetDto(Value: NinetyDays))));

        Assert.Equal(FargoErrorType.InvalidOperation, exception.ErrorType);
        Assert.Equal(FargoErrorCodes.SettingDataLossNotAcknowledged, exception.Code);
        Assert.Equal(TimeSpan.FromDays(90), exception.Retention);
        settingRepository.DidNotReceive().Add(Arg.Any<Setting>());
    }

    [Fact]
    public async Task ValueThatDeletesData_WithAcknowledgement_ShouldBeSet()
    {
        Permitted();
        retentionRepository.AnyAuditLogBeforeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        await CreateHandler().HandleAsync(new SettingSetCommand(
            SettingKey.AuditLogRetention, new SettingSetDto(Value: NinetyDays, AcknowledgeDataLoss: true)));

        settingRepository.Received(1).Add(Arg.Is<Setting>(s => s != null && s.Key == SettingKey.AuditLogRetention));
    }

    [Fact]
    public async Task GeneralEventRetention_ChecksOnlyTheKindsWithoutTheirOwnValue()
    {
        Permitted();
        var scoped = Setting.New(SettingKey.EventRetention, EventType.Container, TimeSpan.FromDays(365), clock.GetUtcNow(), Guid.NewGuid());
        settingRepository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Setting>>([scoped]));

        await CreateHandler().HandleAsync(
            new SettingSetCommand(SettingKey.EventRetention, new SettingSetDto(Value: NinetyDays)));

        await retentionRepository.Received(1).AnyEventBeforeAsync(
            Arg.Is<IReadOnlyCollection<EventType>>(t => t != null && !t.Contains(EventType.Container) && t.Contains(EventType.Article)),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExistingValue_ShouldBeChanged()
    {
        Permitted();
        var setting = Setting.New(SettingKey.EventRetention, null, TimeSpan.FromDays(365), clock.GetUtcNow().AddDays(-1), Guid.NewGuid());
        Existing(setting);

        await CreateHandler().HandleAsync(
            new SettingSetCommand(SettingKey.EventRetention, new SettingSetDto(Value: NinetyDays)));

        Assert.Equal(NinetyDays, setting.Value);
        Assert.Equal(currentActor.Guid, setting.UpdatedByActorGuid);
        settingRepository.DidNotReceive().Add(Arg.Any<Setting>());
    }

    [Fact]
    public async Task NullValue_ShouldRemoveTheSettingWithoutAnyCheck()
    {
        Permitted();
        var setting = Setting.New(SettingKey.EventRetention, null, NinetyDays, clock.GetUtcNow(), Guid.NewGuid());
        Existing(setting);

        await CreateHandler().HandleAsync(new SettingSetCommand(SettingKey.EventRetention, new SettingSetDto()));

        settingRepository.Received(1).Remove(setting);

        await retentionRepository.DidNotReceiveWithAnyArgs().AnyEventBeforeAsync(default!, default);
    }

    [Fact]
    public async Task ScopeOnAKeyWithoutScopes_ShouldThrow()
    {
        Permitted();

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new SettingSetCommand(
            SettingKey.AuditLogRetention, new SettingSetDto(EventType.Container, NinetyDays))));
    }

    [Fact]
    public async Task ValueBelowTheFloor_ShouldThrow()
    {
        Permitted();

        await Assert.ThrowsAnyAsync<FargoCoreException>(() => CreateHandler().HandleAsync(new SettingSetCommand(
            SettingKey.EventRetention, new SettingSetDto(Value: TimeSpan.FromHours(1)))));
    }
}
