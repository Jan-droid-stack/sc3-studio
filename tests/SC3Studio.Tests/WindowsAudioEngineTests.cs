using System.Collections.Concurrent;
using SC3Studio.Audio;
using Xunit;

namespace SC3Studio.Tests;

public sealed class WindowsAudioEngineTests
{
    [Fact]
    public async Task EnumeratesWindowsEndpointsAndSessionsWithoutWrites()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows Core Audio is only available on Windows.");
            return;
        }

        await using var engine = await WindowsAudioEngine.CreateAsync();
        var faults = new ConcurrentQueue<AudioFault>();
        engine.Faulted += (_, fault) => faults.Enqueue(fault);
        var devices = await engine.GetDevicesAsync();
        Assert.Empty(faults);
        Assert.SkipWhen(devices.Count == 0, "Windows reports no active audio endpoints.");

        Assert.All(devices, device =>
        {
            Assert.False(string.IsNullOrWhiteSpace(device.Id));
            Assert.False(string.IsNullOrWhiteSpace(device.FriendlyName));
            Assert.Equal(AudioDeviceState.Active, device.State);
        });
        var outputs = devices.Where(device => device.Flow == AudioFlow.Render).ToArray();
        Assert.SkipWhen(outputs.Length == 0, "Windows reports no active render endpoint for session enumeration.");

        foreach (var output in outputs)
        {
            var groups = await engine.GetSessionGroupsAsync(output.Id);
            foreach (var group in groups)
            {
                Assert.NotEmpty(group.Sessions);
                Assert.All(group.Sessions, session =>
                {
                    Assert.Equal(output.Id, session.Id.EndpointId);
                    Assert.False(string.IsNullOrWhiteSpace(session.Id.InstanceId));
                    Assert.False(string.IsNullOrWhiteSpace(session.ProcessName));
                    Assert.Equal(group.ProcessName, session.ProcessName, StringComparer.OrdinalIgnoreCase);
                    Assert.Equal(group.IsSystemSounds, session.IsSystemSounds);
                    Assert.NotEqual(AudioSessionState.Expired, session.State);
                });
            }
        }
        Assert.Empty(faults);
    }
}
