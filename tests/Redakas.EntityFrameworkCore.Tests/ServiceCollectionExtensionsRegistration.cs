using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Redakas.EntityFrameworkCore.Interceptors;

namespace Redakas.EntityFrameworkCore.Tests;

public class ServiceCollectionExtensionsRegistration
{
    private static Type[] Registered(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);
        return
        [
            .. services
                .Where(service => service.ServiceType == typeof(ISaveChangesInterceptor))
                .Select(service => service.ImplementationType!),
        ];
    }

    [Fact]
    public void RegistersAllThreeInTheOrderThatMatters()
    {
        Registered(services => services.AddAggregateInterceptors())
            .ShouldBe([
                typeof(TimestampInterceptor),
                typeof(OptimisticLockInterceptor),
                typeof(EventDispatchInterceptor),
            ]);
    }

    [Fact]
    public void RegistersTheTimestampInterceptorAloneWithTheSystemClock()
    {
        var services = new ServiceCollection();

        services.AddTimestampInterceptor();

        Registered(s => s.AddTimestampInterceptor()).ShouldBe([typeof(TimestampInterceptor)]);
        services.ShouldContain(service => service.ServiceType == typeof(TimeProvider));
    }

    [Fact]
    public void RegistersTheOptimisticLockInterceptorAlone()
    {
        Registered(services => services.AddOptimisticLockInterceptor())
            .ShouldBe([typeof(OptimisticLockInterceptor)]);
    }

    [Fact]
    public void RegistersTheDomainEventInterceptorAlone()
    {
        Registered(services => services.AddDomainEventInterceptor())
            .ShouldBe([typeof(EventDispatchInterceptor)]);
    }

    [Fact]
    public void RegistersEachInterceptorOnceWhenAskedTwice()
    {
        Registered(services => services.AddAggregateInterceptors().AddAggregateInterceptors())
            .Length.ShouldBe(3);
    }
}
