using System.Diagnostics;
using System.Net.Http;
using Grpc.Core;
using Grpc.Net.Client;
using Sc.Game.Telemetry.V1;

namespace Cinematic;

internal static class Telemetry
{
    internal const int GamePort = 2942;

    // Only the test harness supplies a different loopback port.
    internal static async Task Listen(string phrase, Action connected, Action<Target> arrival,
        CancellationToken cancel, int port = GamePort, LocationSearch? locations=null)
    {
        using var handler = new SocketsHttpHandler {
            UseProxy = false, AllowAutoRedirect = false, UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(4)
        };
        using var channel = GrpcChannel.ForAddress($"http://127.0.0.1:{port}",
            new GrpcChannelOptions { HttpHandler = handler });
        var client = new GameTelemetryService.GameTelemetryServiceClient(channel);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        var headers = new Metadata { { "authorization", "Bearer " + phrase } };
        using var stream = client.TelemetryStream(new TelemetryStreamRequest(), headers, cancellationToken:timeout.Token);
        var tracker = new ArrivalTracker(locations);
        var clock = Stopwatch.StartNew();
        bool first = true;
        ulong? previous = null;
        try
        {
            while (await stream.ResponseStream.MoveNext(timeout.Token).ConfigureAwait(false))
            {
                var frame = stream.ResponseStream.Current;
                if (first) { connected(); first = false; }
                if (frame.Header == null || previous != frame.Header.Sequence)
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(12));
                    previous = frame.Header?.Sequence;
                }
                if (tracker.Read(frame,clock.Elapsed) != null) arrival(tracker.LastArrival!);
            }
        }
        catch (Exception) when (!cancel.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
    }

    internal static string Explain(Exception ex) => ex switch
    {
        RpcException {StatusCode:StatusCode.Unauthenticated} => "Check your telemetry passphrase and reconnect.",
        RpcException {StatusCode:StatusCode.ResourceExhausted} => "Wait a moment before reconnecting.",
        RpcException {StatusCode:StatusCode.Unimplemented} => "Game and telemetry SDK versions may differ.",
        TimeoutException => "No fresh frames. Check the game and reconnect.",
        _ => "Check that Star Citizen and Game Telemetry are running."
    };
}
