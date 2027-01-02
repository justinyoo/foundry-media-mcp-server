using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FoundryMediaMcp;

/// <summary>
/// Reports progress while a tool runs. MCP clients can end a silent call before the service answers,
/// which loses the result of a request that is already billed.
/// </summary>
internal static class ProgressHeartbeat
{
    private static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(10);

    public static IMcpServerBuilder WithProgressHeartbeat(this IMcpServerBuilder builder, TimeSpan? interval = null) =>
        builder.WithRequestFilters(filters => filters.AddCallToolFilter(next => async (context, cancellationToken) =>
        {
            if (context.Params?.ProgressToken is not { } token)
            {
                return await next(context, cancellationToken);
            }

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var heartbeat = SendAsync(context.Server, token, interval ?? DefaultInterval, stop.Token);
            try
            {
                return await next(context, cancellationToken);
            }
            finally
            {
                // Waiting keeps notifications from following the result, and a failed one must not replace it.
                await stop.CancelAsync();
                await heartbeat.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }));

    private static async Task SendAsync(
        McpServer server, ProgressToken token, TimeSpan interval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval);
        for (var elapsed = interval; await timer.WaitForNextTickAsync(cancellationToken); elapsed += interval)
        {
            // A cancelled write can leave out the line break, and the result would then follow on the same line.
            await server.NotifyProgressAsync(
                token,
                new ProgressNotificationValue
                {
                    Progress = (float)elapsed.TotalSeconds,
                    Message = $"Waiting for the service ({elapsed.TotalSeconds:N0} seconds)"
                },
                cancellationToken: CancellationToken.None);
        }
    }
}
