using System.Threading.Channels;

namespace SC3Studio.Audio;

public abstract class AudioEngine : IAudioEngine
{
    private readonly Channel<Action> work = Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock meterLock = new();
    private readonly TimeSpan meterInterval;
    private readonly TimeProvider timeProvider;
    private ITimer? timer;
    private EventHandler<IReadOnlyList<AudioPeak>>? peaks;
    private int meterPending;
    private bool disposing;

    private protected AudioEngine(TimeSpan? meterInterval, TimeProvider? timeProvider, bool useMta)
    {
        this.meterInterval = meterInterval ?? TimeSpan.FromSeconds(1d / 30);
        if (this.meterInterval < TimeSpan.FromMilliseconds(1) ||
            this.meterInterval > TimeSpan.FromMilliseconds(uint.MaxValue - 1))
            throw new ArgumentOutOfRangeException(nameof(meterInterval));

        this.timeProvider = timeProvider ?? TimeProvider.System;
        var worker = new Thread(Run) { IsBackground = true, Name = "SC3 Studio audio" };
        if (useMta && OperatingSystem.IsWindows())
            worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }

    public event EventHandler<AudioDeviceChange>? DevicesChanged;
    public event EventHandler<EndpointVolumeChange>? EndpointVolumeChanged;
    public event EventHandler<AudioSessionChange>? SessionsChanged;
    public event EventHandler<SessionVolumeChange>? SessionVolumeChanged;
    public event EventHandler<AudioFault>? Faulted;

    public event EventHandler<IReadOnlyList<AudioPeak>> PeaksChanged
    {
        add
        {
            if (value is null)
                return;
            lock (meterLock)
            {
                ObjectDisposedException.ThrowIf(disposing, this);
                timer ??= timeProvider.CreateTimer(_ => QueueMeterSample(), null, meterInterval, meterInterval);
                peaks += value;
            }
        }
        remove
        {
            lock (meterLock)
            {
                peaks -= value;
                if (peaks is null)
                    StopTimer();
            }
        }
    }

    public abstract Task<IReadOnlyList<AudioDevice>> GetDevicesAsync();
    public abstract Task<AudioVolume?> GetEndpointVolumeAsync(string endpointId);
    public abstract Task<EndpointVolumeState?> GetEndpointVolumeStateAsync(string endpointId);
    public abstract Task<bool> SetEndpointVolumeAsync(string endpointId, float volume);
    public abstract Task<bool> SetEndpointVolumeDbAsync(string endpointId, float decibels);
    public abstract Task<bool> SetEndpointMuteAsync(string endpointId, bool muted);
    public abstract Task<IReadOnlyList<AudioSessionGroup>> GetSessionGroupsAsync(string endpointId);
    public abstract Task<AudioVolume?> GetSessionVolumeAsync(AudioSessionId session);
    public abstract Task<bool> SetSessionVolumeAsync(AudioSessionId session, float volume);
    public abstract Task<bool> SetSessionMuteAsync(AudioSessionId session, bool muted);

    public ValueTask DisposeAsync()
    {
        lock (meterLock)
        {
            if (!disposing)
            {
                disposing = true;
                peaks = null;
                StopTimer();
                work.Writer.TryComplete();
            }
        }
        return new ValueTask(stopped.Task);
    }

    private protected bool Post(Action action) => work.Writer.TryWrite(action);

    private protected Task<T> InvokeAsync<T>(Func<T> action)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!Post(() =>
        {
            try { result.SetResult(action()); }
            catch (Exception error) { result.SetException(error); }
        }))
            result.SetException(new ObjectDisposedException(GetType().Name));
        return result.Task;
    }

    private void Run()
    {
        try
        {
            while (work.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
            {
                while (work.Reader.TryRead(out var action))
                {
                    try { action(); }
                    catch (Exception error) { Report(new("Audio worker", null, null, error)); }
                }
            }

            try { ReleaseResources(); }
            finally
            {
                DevicesChanged = null;
                EndpointVolumeChanged = null;
                SessionsChanged = null;
                SessionVolumeChanged = null;
                Faulted = null;
            }
            stopped.SetResult();
        }
        catch (Exception error)
        {
            stopped.SetException(error);
        }
    }

    private protected abstract IReadOnlyList<AudioPeak> ReadPeaks();
    private protected virtual void ReleaseResources() { }

    private void QueueMeterSample()
    {
        // Drop ticks while the worker is still processing the previous sample.
        if (Interlocked.Exchange(ref meterPending, 1) != 0)
            return;
        if (!Post(() =>
        {
            try
            {
                EventHandler<IReadOnlyList<AudioPeak>>? handlers;
                lock (meterLock)
                    handlers = peaks;
                if (handlers is not null)
                    Raise(handlers, ReadPeaks());
            }
            finally
            {
                Volatile.Write(ref meterPending, 0);
            }
        }))
            Volatile.Write(ref meterPending, 0);
    }

    private void StopTimer()
    {
        timer?.Dispose();
        timer = null;
    }

    private protected void RaiseDevice(AudioDeviceChange change) => Raise(DevicesChanged, change);
    private protected void RaiseEndpointVolume(EndpointVolumeChange change) => Raise(EndpointVolumeChanged, change);
    private protected void RaiseSession(AudioSessionChange change) => Raise(SessionsChanged, change);
    private protected void RaiseSessionVolume(SessionVolumeChange change) => Raise(SessionVolumeChanged, change);
    private protected void Report(AudioFault fault) => Raise(Faulted, fault, reportHandlerErrors: false);

    private void Raise<T>(EventHandler<T>? handlers, T data, bool reportHandlerErrors = true)
    {
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try { ((EventHandler<T>)handler)(this, data); }
            catch (Exception error) when (reportHandlerErrors)
            {
                Report(new("Audio event handler", null, null, error));
            }
            catch (Exception) when (!reportHandlerErrors) { }
        }
    }
}
