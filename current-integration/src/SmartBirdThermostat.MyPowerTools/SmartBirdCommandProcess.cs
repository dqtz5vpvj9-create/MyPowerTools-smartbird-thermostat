using System.Diagnostics;

namespace SmartBirdThermostat.MyPowerTools;

internal static class SmartBirdCommandProcess
{
    internal static async Task<(string Output, string Error)> ReadCommandAsync(Process process, CancellationToken token)
    {
        var stdout = process.StandardOutput.ReadToEndAsync(token);
        var stderr = process.StandardError.ReadToEndAsync(token);
        try
        {
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(token)).WaitAsync(token).ConfigureAwait(false);
            return (await stdout.ConfigureAwait(false), await stderr.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { } // Process exited during cancellation.
            throw;
        }
    }
}
