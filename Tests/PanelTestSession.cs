using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using AmphetamineNet.Services;

[assembly: AvaloniaTestApplication(typeof(AmphetamineNet.Tests.PanelTestApplication))]

namespace AmphetamineNet.Tests;

[CollectionDefinition(PanelTestSession.CollectionName, DisableParallelization = true)]
public sealed class PanelTestCollection;

public sealed class PanelTestApplication : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<PanelTestApplication>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize() => Styles.Add(new FluentTheme());
}

internal static class PanelTestSession
{
    public const string CollectionName = "Avalonia UI and localization";

    public static Task RunAsync(Action test) => RunAsync(() =>
    {
        test();
        return Task.CompletedTask;
    });

    public static Task RunAsync(Func<Task> test) =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(PanelTestSession).Assembly).Dispatch(async () =>
        {
            var language = Localization.CurrentLanguage;
            try
            {
                await test();
                return true;
            }
            finally
            {
                Localization.SetLanguage(language);
            }
        }, CancellationToken.None);
}
