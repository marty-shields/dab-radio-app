using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shields.UI.Lifecycle;
using Shields.UI.Navigation;
using Shields.UI.Theme;

namespace DabRadio.UI.Tests;

public class UiServiceCollectionExtensionsTests
{
    [Test]
    public void AddUi_RegistersOnlyTheKitsServices()
    {
        var services = new ServiceCollection().AddUi();

        // The kit's own registrations (AddShieldsUi) are the kit's to test; the app registers none of its own here.
        var ours = services.Where(s => s.ServiceType.Assembly == typeof(UiServiceCollectionExtensions).Assembly);

        Assert.That(ours, Is.Empty);
    }

    [Test]
    public void AddUi_RegistersTheKitsThemeAndSystemBarServices()
    {
        using var context = new BunitContext();
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton(context.JSInterop.JSRuntime)
            .AddUi()
            .BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Multiple(() =>
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<ThemeService>(), Is.Not.Null);
            Assert.That(scope.ServiceProvider.GetRequiredService<SystemBarInsetWriter>(), Is.Not.Null);
            Assert.That(scope.ServiceProvider.GetRequiredService<TimeProvider>(), Is.SameAs(TimeProvider.System));
        });
    }

    [Test]
    public void AddUi_GivesEachScopeTheKitsBackButtonAndOneAppLifecycle()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddUi()
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        using var other = provider.CreateScope();

        var lifecycle = scope.ServiceProvider.GetRequiredService<AppLifecycle>();
        var backButton = scope.ServiceProvider.GetRequiredService<IBackButton>();

        Assert.Multiple(() =>
        {
            Assert.That(backButton, Is.TypeOf<BackButton>());
            Assert.That(scope.ServiceProvider.GetRequiredService<IBackButton>(), Is.SameAs(backButton));
            Assert.That(other.ServiceProvider.GetRequiredService<IBackButton>(), Is.Not.SameAs(backButton));
            Assert.That(scope.ServiceProvider.GetRequiredService<IAppStart>(), Is.SameAs(lifecycle));
            Assert.That(scope.ServiceProvider.GetRequiredService<IAppLifecycle>(), Is.SameAs(lifecycle));
            Assert.That(() => provider.GetRequiredService<IBackButton>(), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void AddUi_ResolvesTheActivitysBridgesFromTheRootProvider()
    {
        using var provider = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddUi()
            .BuildServiceProvider(validateScopes: true);

        var back = provider.GetRequiredService<BackButtonBridge>();
        var lifecycle = provider.GetRequiredService<AppLifecycleBridge>();

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetRequiredService<BackButtonBridge>(), Is.SameAs(back));
            Assert.That(provider.GetRequiredService<AppLifecycleBridge>(), Is.SameAs(lifecycle));
        });
    }
}
