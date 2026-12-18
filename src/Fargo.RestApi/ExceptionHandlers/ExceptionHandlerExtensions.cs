namespace Fargo.RestApi.ExceptionHandlers;

public static class ExceptionHandlerExtensions
{
    public static IServiceCollection AddFargoExceptionHandler(this IServiceCollection services)
    {
        services.AddExceptionHandler<ConcurrencyConflictExceptionHandler>();

        services.AddExceptionHandler<UniqueConstraintExceptionHandler>();

        services.AddExceptionHandler<CoreExceptionHandler>();

        services.AddExceptionHandler<ApplicationExceptionHandler>();

        services.AddExceptionHandler<InfrastructureExceptionHandler>();

        services.AddExceptionHandler<ArgumentExceptionHandler>();

        services.AddExceptionHandler<BadRequestExceptionHandler>();

        return services;
    }
}

