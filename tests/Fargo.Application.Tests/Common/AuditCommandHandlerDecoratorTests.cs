using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Requests;
using Fargo.Application.Decorators;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Audits;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Informations;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using System.Net;

namespace Fargo.Application.Tests.Common;

public class AuditCommandHandlerDecoratorTests
{
    private readonly IAuditLogRepository auditLogRepository = Substitute.For<IAuditLogRepository>();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero));

    private static ArticleCreateCommand Command() => new(new ArticleCreateDto(new Name("Widget")));

    [Fact]
    public async Task HandleAsync_WhenInnerSucceedsAndActorAuthenticated_RecordsAudit()
    {
        var actorGuid = Guid.NewGuid();
        var currentActor = new TestCurrentActor { Guid = actorGuid, ActorType = ActorType.User, IsAuthenticated = true };
        var inner = Substitute.For<ICommandHandler<ArticleCreateCommand>>();

        var decorator = new AuditCommandHandlerDecorator<ArticleCreateCommand>(
            inner, currentActor, auditLogRepository, clock);

        await decorator.HandleAsync(Command());

        auditLogRepository.Received(1).Add(Arg.Is<AuditLog>(a =>
            a!.ActorGuid == actorGuid
            && a.AuditLogType == AuditLogType.ArticleCreate
            && a.OccurredAt == clock.GetUtcNow()));
    }

    [Fact]
    public async Task HandleAsync_WhenInnerThrows_DoesNotRecordAuditAndPropagates()
    {
        var currentActor = new TestCurrentActor { IsAuthenticated = true };
        var inner = Substitute.For<ICommandHandler<ArticleCreateCommand>>();
        inner.HandleAsync(Arg.Any<ArticleCreateCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("boom"));

        var decorator = new AuditCommandHandlerDecorator<ArticleCreateCommand>(
            inner, currentActor, auditLogRepository, clock);

        await Assert.ThrowsAsync<InvalidOperationException>(() => decorator.HandleAsync(Command()));

        auditLogRepository.DidNotReceive().Add(Arg.Any<AuditLog>());
    }

    [Fact]
    public async Task HandleAsync_WhenNoAuthenticatedActor_DoesNotRecordAuditButRunsInner()
    {
        var inner = Substitute.For<ICommandHandler<ArticleCreateCommand>>();

        // No current actor (actor-less host, e.g. initializer worker).
        var decorator = new AuditCommandHandlerDecorator<ArticleCreateCommand>(
            inner, currentActor: null, auditLogRepository, clock);

        await decorator.HandleAsync(Command());

        await inner.Received(1).HandleAsync(Arg.Any<ArticleCreateCommand>(), Arg.Any<CancellationToken>());

        auditLogRepository.DidNotReceive().Add(Arg.Any<AuditLog>());
    }

    [Fact]
    public async Task HandleAsync_WhenActorPresentButNotAuthenticated_DoesNotRecordAudit()
    {
        var currentActor = new TestCurrentActor { IsAuthenticated = false };
        var inner = Substitute.For<ICommandHandler<ArticleCreateCommand>>();

        var decorator = new AuditCommandHandlerDecorator<ArticleCreateCommand>(
            inner, currentActor, auditLogRepository, clock);

        await decorator.HandleAsync(Command());

        auditLogRepository.DidNotReceive().Add(Arg.Any<AuditLog>());
    }

    [Fact]
    public async Task HandleAsync_RecordsTheSourceIpAndLlmFlagOfTheRequest()
    {
        var currentActor = new TestCurrentActor { IsAuthenticated = true };
        var inner = Substitute.For<ICommandHandler<ArticleCreateCommand>>();
        var requestContext = Substitute.For<IRequestContext>();
        requestContext.SourceType.Returns(AuditSourceType.Integration);

        requestContext.IpAddress.Returns(IPAddress.Parse("192.168.1.100"));

        requestContext.IsLlmRequest.Returns(true);

        var decorator = new AuditCommandHandlerDecorator<ArticleCreateCommand>(
            inner, currentActor, auditLogRepository, clock, requestContext);

        await decorator.HandleAsync(Command());

        auditLogRepository.Received(1).Add(Arg.Is<AuditLog>(a =>
            a!.SourceType == AuditSourceType.Integration
            && Equals(a.IpAddress, IPAddress.Parse("192.168.1.100"))
            && a.IsLlmRequest));
    }

    [Fact]
    public async Task HandleAsync_WhenThereIsNoRequestContext_RecordsASystemSourceWithoutAddress()
    {
        var currentActor = new TestCurrentActor { IsAuthenticated = true };
        var inner = Substitute.For<ICommandHandler<ArticleCreateCommand>>();

        var decorator = new AuditCommandHandlerDecorator<ArticleCreateCommand>(
            inner, currentActor, auditLogRepository, clock);

        await decorator.HandleAsync(Command());

        auditLogRepository.Received(1).Add(Arg.Is<AuditLog>(a =>
            a!.SourceType == AuditSourceType.System && a.IpAddress == null && !a.IsLlmRequest));
    }
}
