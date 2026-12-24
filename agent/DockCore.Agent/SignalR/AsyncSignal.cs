using System.Threading.Channels;

namespace DockCore.Agent.SignalR;

/// <summary>Объединяет уведомления до следующего ожидания единственного читателя.</summary>
internal sealed class AsyncSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        options: new BoundedChannelOptions(capacity: 1)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.DropWrite,
        }
    );

    /// <summary>Будит читателя или сохраняет сигнал до следующего ожидания.</summary>
    public void Set()
        => _channel.Writer.TryWrite(item: true);

    /// <summary>Дожидается сигнала и сбрасывает его.</summary>
    public async ValueTask WaitAsync(CancellationToken cancellationToken)
        => await _channel.Reader.ReadAsync(cancellationToken: cancellationToken);
}
