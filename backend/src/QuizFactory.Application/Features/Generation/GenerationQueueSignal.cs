using System.Threading.Channels;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Будит обработчик после сохранения задания в очереди
/// </summary>
public sealed class GenerationQueueSignal
{
    /// <summary>
    /// Объединяет уведомления до следующей проверки очереди
    /// </summary>
    private readonly Channel<bool> _notifications = Channel.CreateBounded<bool>(1);

    /// <summary>
    /// Запоминает уведомление, если обработчик ещё не начал ожидание
    /// </summary>
    public void Notify() => _notifications.Writer.TryWrite(true);

    /// <summary>
    /// Ожидает уведомление или истечение интервала проверки
    /// </summary>
    public async Task WaitAsync(TimeSpan timeout, CancellationToken stoppingToken)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        wait.CancelAfter(timeout);
        try
        {
            await _notifications.Reader.ReadAsync(wait.Token);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            // По истечении интервала обработчик проверяет PostgreSQL
        }
    }
}
