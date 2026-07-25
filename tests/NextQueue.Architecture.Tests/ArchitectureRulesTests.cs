using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using NextQueue.Application;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Common;
using NextQueue.Infrastructure.Persistence;
using NextQueue.Processing.Abstractions;

namespace NextQueue.Architecture.Tests;

public sealed class ArchitectureRulesTests
{
    [Fact]
    public void CleanArchitectureDependencies_PointInward()
    {
        var domainReferences = typeof(Entity<>).Assembly.GetReferencedAssemblies()
            .Select(x => x.Name).ToHashSet();
        var applicationReferences = typeof(IRequest<>).Assembly.GetReferencedAssemblies()
            .Select(x => x.Name).ToHashSet();
        var abstractionsReferences = typeof(IQueueMessageHandler<>).Assembly.GetReferencedAssemblies()
            .Select(x => x.Name).ToHashSet();

        Assert.DoesNotContain("NextQueue.Application", domainReferences);
        Assert.DoesNotContain("NextQueue.Infrastructure", domainReferences);
        Assert.DoesNotContain("NextQueue.Infrastructure", applicationReferences);
        Assert.DoesNotContain("NextQueue.Domain", abstractionsReferences);
    }

    [Fact]
    public void ApplicationOwnedTypes_DoNotDeclareOffsetDateTimeProperties()
    {
        var assemblies = new[]
        {
            typeof(Entity<>).Assembly,
            typeof(IRequest<>).Assembly,
            typeof(IQueueMessageHandler<>).Assembly,
            typeof(NextQueueDbContext).Assembly
        };

        var violations = assemblies
            .SelectMany(x => x.GetTypes())
            .Where(x => x.Namespace?.StartsWith("NextQueue", StringComparison.Ordinal) == true)
            .SelectMany(x => x.GetProperties(
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.DeclaredOnly))
            .Where(x =>
                x.PropertyType.FullName == "System.DateTimeOffset" ||
                x.PropertyType.FullName?.StartsWith(
                    "System.Nullable`1[[System.DateTimeOffset",
                    StringComparison.Ordinal) == true)
            .Select(x => $"{x.DeclaringType?.FullName}.{x.Name}")
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void EveryConcreteDomainEntity_HasAFluentConfiguration()
    {
        var entityTypes = typeof(Entity<>).Assembly.GetTypes()
            .Where(type => !type.IsAbstract &&
                InheritsGeneric(type, typeof(Entity<>)))
            .ToArray();
        var configuredTypes = typeof(NextQueueDbContext).Assembly.GetTypes()
            .SelectMany(type => type.GetInterfaces())
            .Where(type => type.IsGenericType &&
                type.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>))
            .Select(type => type.GenericTypeArguments[0])
            .ToHashSet();

        var missing = entityTypes.Where(type => !configuredTypes.Contains(type)).ToArray();
        Assert.Empty(missing);
    }

    [Fact]
    public void EveryMappedApplicationProperty_HasAnExplicitUppercaseColumnName()
    {
        using var context = new NextQueueDbContextFactory().CreateDbContext([]);
        var violations = context.Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Namespace?.StartsWith("NextQueue.Domain", StringComparison.Ordinal) == true)
            .SelectMany(entity => entity.GetProperties())
            .Where(property =>
            {
                var name = property.GetColumnName();
                return string.IsNullOrWhiteSpace(name) ||
                    name.Any(character => char.IsLetter(character) && char.IsLower(character));
            })
            .Select(property => $"{property.DeclaringType.Name}.{property.Name}")
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void EveryCqrsHandler_IsRegisteredByApplicationComposition()
    {
        var services = new ServiceCollection();
        services.AddApplication();

        var requestHandlerType = typeof(IRequestHandler<,>);
        var expectedServiceTypes = typeof(IRequest<>).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.IsInterface)
            .SelectMany(type => type.GetInterfaces())
            .Where(type => type.IsGenericType &&
                type.GetGenericTypeDefinition() == requestHandlerType)
            .Distinct()
            .ToArray();

        var registeredServiceTypes = services
            .Select(descriptor => descriptor.ServiceType)
            .ToHashSet();
        var missing = expectedServiceTypes
            .Where(type => !registeredServiceTypes.Contains(type))
            .Select(type => type.FullName)
            .ToArray();

        Assert.Empty(missing);
    }

    private static bool InheritsGeneric(Type candidate, Type genericBase)
    {
        for (var current = candidate; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == genericBase)
                return true;
        }
        return false;
    }
}
