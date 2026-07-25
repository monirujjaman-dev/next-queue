using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NextQueue.Application.Abstractions;

namespace NextQueue.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddValidatorsFromAssembly(assembly);
        services.Scan(scan => scan
            .FromAssemblies(assembly)
            .AddClasses(
                classes => classes.AssignableTo(typeof(IRequestHandler<,>)),
                publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());

        services.AddScoped<IRequestDispatcher, RequestDispatcher>();
        return services;
    }
}
