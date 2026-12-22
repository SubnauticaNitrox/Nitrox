using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Nitrox.Server.Subnautica.Services;

[TestClass]
public class PreventMultiServerInitServiceTest
{
    [TestMethod]
    public async Task Dispose_AfterFailedStart_ReleasesMutex()
    {
        PreventMultiServerInitService service = new(NullLogger<PreventMultiServerInitService>.Instance);
        await service.StartingAsync(CancellationToken.None);
        CanAcquireMutex().Should().BeFalse();

        service.Dispose();

        CanAcquireMutex().Should().BeTrue();
    }

    [TestMethod]
    public async Task StartedAsync_ReleasesMutex()
    {
        PreventMultiServerInitService service = new(NullLogger<PreventMultiServerInitService>.Instance);
        await service.StartingAsync(CancellationToken.None);

        await service.StartedAsync(CancellationToken.None);

        CanAcquireMutex().Should().BeTrue();
        service.Dispose();
    }

    // A mutex is owned by a thread, so it is tried on a thread of its own
    private static bool CanAcquireMutex()
    {
        bool acquired = false;
        Thread thread = new(() =>
        {
            using Mutex mutex = new(false, typeof(PreventMultiServerInitService).Assembly.FullName);
            try
            {
                acquired = mutex.WaitOne(TimeSpan.FromSeconds(2));
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }
            if (acquired)
            {
                mutex.ReleaseMutex();
            }
        });
        thread.Start();
        thread.Join();
        return acquired;
    }
}
