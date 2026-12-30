using Microsoft.Extensions.DependencyInjection;
using Shields.UI;

namespace DabRadio.UI;

public static class UiServiceCollectionExtensions
{
    /// <summary>Registers the kit's services (<see cref="ShieldsUiServiceCollectionExtensions.AddShieldsUi"/>, which gives the theme, system-bar, back-button and app-lifecycle services). The host must register Core's services, logging, an <see cref="DabRadio.Core.Services.IStationPlayer"/> and an <see cref="DabRadio.Core.Services.ILastStationStore"/>.</summary>
    public static IServiceCollection AddUi(this IServiceCollection services) => services.AddShieldsUi();
}
