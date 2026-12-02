using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MyPowerTools.AvaloniaSdk;
using SmartBird.Surface.Views;
using Xunit;

namespace PersonalUx.Tests;

public sealed class PersonalUxWebSessionTests
{
    [Fact]
    public async Task Timed_out_command_terminates_its_process()
    {
        var start = new System.Diagnostics.ProcessStartInfo(OperatingSystem.IsWindows() ? "powershell.exe" : "/bin/sh")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (OperatingSystem.IsWindows()) start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add(OperatingSystem.IsWindows() ? "-Command" : "-c");
        start.ArgumentList.Add(OperatingSystem.IsWindows() ? "Start-Sleep -Seconds 30" : "exec sleep 30");
        using var process = System.Diagnostics.Process.Start(start)!;
        try
        {
            await Assert.ThrowsAsync<TimeoutException>(() => SmartBird.Surface.Services.SmartBirdThermostatToolService
                .ReadTaskProcessAsync(process, TimeSpan.FromMilliseconds(200), default));
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    [AvaloniaFact]
    public void Creation_error_does_not_signal_another_navigation()
    {
        var model = new SmartBird.Surface.ViewModels.SmartBirdThermostatViewModel(
            SmartBird.Surface.Services.SmartBirdThermostatSnapshot.Offline(new Uri("http://localhost/"), "offline", ""));
        var navigations = 0;
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.DashboardUri)) navigations++;
        };
        model.SetEmbeddedBrowserUnavailable("creation failed");
        Assert.Equal(0, navigations);
    }

    [AvaloniaFact]
    public void Retry_replaces_failed_session_and_navigates_once()
    {
        var factory = new Factory();
        using var controller = new SmartBirdWebSurfaceSessionController(factory, "smartbird", "overview", _ => { }, (_, _) => { });
        var uri = new Uri("http://localhost/");
        controller.SetSource(uri);
        var first = Assert.Single(factory.Created);
        first.Fail();
        controller.SetSource(uri); // View-model state changes also notify DashboardUri.
        Assert.Single(factory.Created);
        controller.Reload(uri);
        Assert.True(first.Disposed);
        Assert.Equal(2, factory.Created.Count);
        Assert.Equal(0, factory.Created[1].Reloads);
        controller.Reload(uri);
        Assert.Equal(1, factory.Created[1].Reloads);
    }

    private sealed class Factory : IMptWebSurfaceService
    {
        public List<Session> Created { get; } = [];
        public IMptWebSurfaceSession CreateSession(MptWebSurfaceRequest request)
        {
            var session = new Session();
            Created.Add(session);
            return session;
        }
    }

    private sealed class Session : IMptWebSurfaceSession
    {
        public Control View => null!;
        public MptWebSurfaceState State { get; private set; } = MptWebSurfaceState.Ready;
        public int Reloads { get; private set; }
        public bool Disposed { get; private set; }
        public event EventHandler<MptWebSurfaceStateChangedEventArgs>? StateChanged;
        public void Reload() => Reloads++;
        public void Dispose() => Disposed = true;
        public void Fail()
        {
            State = MptWebSurfaceState.Failed;
            StateChanged?.Invoke(this, new MptWebSurfaceStateChangedEventArgs(State, "failed"));
        }
    }
}
