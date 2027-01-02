using DabRadio.App.Diagnostics;
using DabRadio.App.Logging;
using DabRadio.App.Services;
using DabRadio.Core;
using DabRadio.Core.Logging;
using DabRadio.Core.Services;
using DabRadio.UI;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;

namespace DabRadio.App;

public static class MauiProgram
{
    /// <summary>The MAUI preference the deleted <c>PreferencesLastEpisodeStore</c> wrote; nothing reads it now.</summary>
    private const string LegacyLastEpisodeKey = "last-episode";

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Devices upgraded from the ILastEpisodeStore build keep a stale "last-episode" preference; the key is
        // unused now, so remove it at every startup (removal is idempotent, and a fresh install has nothing to remove).
        Preferences.Remove(LegacyLastEpisodeKey);

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddCore(
            Path.Combine(FileSystem.AppDataDirectory, "stations.json"),
            Path.Combine(FileSystem.AppDataDirectory, "dab-radio.db3"));
        // The downloader's client lives in the factory pool with the no-timeout configuration; the factory lambda
        // keeps its other parameters at the registration site.
        builder.Services.AddHttpClient(EpisodeDownloader.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan);
        builder.Services.AddSingleton<IEpisodeDownloader>(sp => new EpisodeDownloader(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(EpisodeDownloader.HttpClientName),
            Path.Combine(FileSystem.AppDataDirectory, "downloads"),
            sp.GetRequiredService<IEpisodeDownloadStore>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<EpisodeDownloader>>()));
        builder.Services.AddUi();
        builder.Services.AddSingleton<ILastStationStore, PreferencesLastStationStore>();
        builder.Services.AddHttpClient(NotificationArtwork.HttpClientName, client => client.Timeout = NotificationArtwork.DownloadTimeout);
        builder.Services.AddSingleton(sp => new NotificationArtwork(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(NotificationArtwork.HttpClientName),
            Path.Combine(FileSystem.CacheDirectory, "notification-artwork")));
        builder.Services.AddSingleton<LastPlayTargetStore>();
        builder.Services.AddSingleton<Media3StationPlayer>();
        builder.Services.AddSingleton<IStationPlayer>(sp => sp.GetRequiredService<Media3StationPlayer>());
        builder.Services.AddSingleton<IAppVersion, AppVersion>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif

        AddLogging(builder);
        AddDiagnostics(builder);

        var app = builder.Build();

        // Resolving the tracker runs its constructor, which starts the episode progress loop for the app's lifetime.
        _ = app.Services.GetRequiredService<EpisodeProgressTracker>();
        return app;
    }

    /// <summary>
    /// Logs to logcat and to a file in the app's external files folder, or the app data folder if there is none.
    /// Debug builds log from Debug, Release from Information; <c>Microsoft.*</c> from Warning.
    /// </summary>
    private static void AddLogging(MauiAppBuilder builder)
    {
        var folder = Path.Combine(Android.App.Application.Context.GetExternalFilesDir(null)?.AbsolutePath ?? FileSystem.AppDataDirectory, "logs");

        builder.Logging.ClearProviders();
#if DEBUG
        builder.Logging.SetMinimumLevel(LogLevel.Debug);
#else
        builder.Logging.SetMinimumLevel(LogLevel.Information);
#endif
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

        builder.Services.AddSingleton(_ => new FileLogWriter(folder, FileLogWriter.DefaultMaxBytes));
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider, AndroidLogProvider>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider, FileLogProvider>());
    }

    /// <summary>
    /// Logs the process start, activity lifecycle and trim-memory requests through <see cref="AndroidDiagnostics"/>.
    /// The handlers resolve it from the app's services.
    /// </summary>
    private static void AddDiagnostics(MauiAppBuilder builder)
    {
        builder.Services.AddSingleton<AndroidDiagnostics>();
        builder.ConfigureLifecycleEvents(events => events.AddAndroid(android => android
            .OnApplicationCreate(app => Diagnostics().ProcessStarted(app))
            .OnCreate((_, _) => Diagnostics().ActivityCreated())
            .OnStart(_ => Diagnostics().ActivityStarted())
            .OnStop(_ => Diagnostics().ActivityStopped())
            .OnDestroy(_ => Diagnostics().ActivityDestroyed())
            .OnApplicationTrimMemory((_, level) => Diagnostics().TrimMemory(level))));

        static AndroidDiagnostics Diagnostics() => IPlatformApplication.Current!.Services.GetRequiredService<AndroidDiagnostics>();
    }
}
