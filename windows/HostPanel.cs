internal sealed record Sample(double Input, double Encoded, double Mbps, long WriteMs);

internal sealed class HostPanel
{
    public required ScreenInfo Expected { get; init; }
    public required Action<string, string, string> Ready { get; init; }
    public required Action<string> NextPin { get; init; }
    public required Func<string, CancellationToken, Task<bool>> Confirm { get; init; }
    public required Action<string> State { get; init; }
    public required Action<Sample> Update { get; init; }
}
