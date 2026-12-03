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
    private System.Windows.Threading.DispatcherTimer? demoTimer;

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
                AudioRole.Multimedia), new(0.75f, false), new(0, 16, 0.5f));
            // dB ranges like the SC3 (0 to +16 dB); fake values for the demo only.
            await fake.AddDeviceAsync(new("fake-input", "Fake microphone", AudioFlow.Capture, AudioDeviceState.Active,
                AudioRole.Multimedia), new(0.6f, false), new(0, 16, 0.5f));
            StartDemoAudio(fake);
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

    // --fake-audio only: a few demo apps with moving levels, so the window can be seen working without real audio.
    private void StartDemoAudio(FakeAudioEngine fake)
    {
        (string Name, float Volume)[] apps = [("Discord", 0.8f), ("Spotify", 0.55f), ("chrome", 0.3f), ("notepad", 0.7f)];
        var ids = new List<AudioSessionId>();
        for (int i = 0; i < apps.Length; i++)
        {
            var id = new AudioSessionId("fake-output", $"demo-{i}");
            ids.Add(id);
            _ = fake.AddSessionAsync(new(id, (uint)(100 + i), apps[i].Name, apps[i].Name, null, AudioSessionState.Active, false),
                new(apps[i].Volume, false));
        }
        double time = 0;
        demoTimer = new(TimeSpan.FromMilliseconds(100), System.Windows.Threading.DispatcherPriority.Background, (_, _) =>
        {
            time += 0.1;
            for (int i = 0; i < ids.Count; i++)
                _ = fake.SetPeakAsync(ids[i], (float)(0.35 + 0.3 * Math.Sin(time * (1 + i * 0.4) + i)));
            _ = fake.SetPeakAsync("fake-output", (float)(0.4 + 0.3 * Math.Sin(time * 1.3)));
        }, Dispatcher);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        demoTimer?.Stop();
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
