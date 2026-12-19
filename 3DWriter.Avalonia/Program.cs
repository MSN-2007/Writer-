using System;
using System.Globalization;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using _3DWriter.Core;

namespace _3DWriter.Avalonia;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

        if (args.Contains("--selftest"))
        {
            return Selftest.Run();
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}

public sealed class App : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());

        if (Application.Current?.ApplicationLifetime is ClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }
    }
}

internal static class Selftest
{
    public static int Run()
    {
        try
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            var preset = PagePresetStore.LoadPreset("Default A4") ?? new PagePreset();
            var font = HersheyFont.LoadByName(fontsDir, preset.FontName);
            var profile = MachineProfile.LoadOrCreateDefault();

            var options = new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = preset.PageWidthMm,
                PageHeightMm = preset.PageHeightMm,
                OffsetXMm = preset.MarginLeftMm,
                OffsetYMm = preset.MarginTopMm,
                MarginRightMm = preset.MarginRightMm,
                MarginBottomMm = preset.MarginBottomMm,
                FontScale = preset.FontScale,
                LineSpacingUnits = preset.LineSpacingMm,
                LetterSpacingUnits = preset.LetterSpacingUnits,
                TravelSpeedMmPerSec = profile.DefaultTravelSpeedMmPerSec,
                DrawSpeedMmPerSec = profile.DefaultDrawSpeedMmPerSec,
                DryRun = true,
                FontName = preset.FontName,
                AppVersion = "2.0.0.0"
            };

            var result = PlotSessionService.Execute(
                "Hello from 3DWriter\nSecond line",
                font,
                preset,
                options);

            Console.WriteLine(
                $"SELFTEST success={result.GCodeResult.Success} pages={result.GCodeResult.PageOutputs.Count} " +
                $"points={result.GCodeResult.SimplifiedPointCount} error={result.GCodeResult.BoundsError}");

            return result.GCodeResult.Success ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("SELFTEST EXCEPTION: " + ex);
            return 2;
        }
    }
}