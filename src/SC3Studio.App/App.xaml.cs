using System.Windows;
using Microsoft.Extensions.Logging;
using SC3Studio.App.ViewModels;
using SC3Studio.Audio;
using SC3Studio.Core;

namespace SC3Studio.App;

public partial class App : Application
{
    private JsonFileLoggerProvider? logs;
    private ILogger? logger;
    private IAudioEngine? engine;
    private MixerViewModel? mixer;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        logs = new JsonFileLoggerProvider();
        logger = logs.CreateLogger(nameof(App));
        var store = new SettingsStore(logger);
        var settings = store.Load();
        var meterInterval = TimeSpan.FromMilliseconds(Math.Max(1, 1000d / settings.MeterRateHz));
        if (e.Args.Contains("--fake-audio", StringComparer.Ordinal))
        {
            var fake = new FakeAudioEngine(meterInterval);
            engine = fake;
            await fake.AddDeviceAsync(new("fake-output", "Fake speakers", AudioFlow.Render, AudioDeviceState.Active,
                AudioRole.Multimedia), new(0.75f, false));
            await fake.AddDeviceAsync(new("fake-input", "Fake microphone", AudioFlow.Capture, AudioDeviceState.Active,
                AudioRole.Multimedia));
        }
        else
        {
            try
            {
                engine = await WindowsAudioEngine.CreateAsync(meterInterval);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Could not start Windows audio. Starting the mixer without audio devices.");
                engine = new FakeAudioEngine(meterInterval);
            }
        }

        mixer = new MixerViewModel(engine, store, settings, new WpfUiDispatcher(Dispatcher), logger);
        _ = mixer.InitializeAsync();
        MainWindow = new MainWindow { DataContext = mixer };
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            mixer?.Dispose();
            // The audio worker can finish without pumping the WPF dispatcher.
            engine?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception error)
        {
            logger?.LogWarning(error, "Could not shut down the audio engine cleanly.");
        }
        finally
        {
            logs?.Dispose();
            base.OnExit(e);
        }
    }
}
