using System.Text.Json;
using Dapper;
using Marina.Application.Abstractions;
using Marina.SharedKernel;

namespace Marina.Infrastructure.Messaging;

internal sealed class SqlOutboxWriter(IUnitOfWork unitOfWork, IClock clock) : IOutboxWriter
{
    public async Task EnqueueAsync(
        string eventType,
        string? aggregateType,
        string? aggregateId,
        object payload,
        CancellationToken ct = default)
    {
        var connection = unitOfWork.Connection;
        var transaction = unitOfWork.Transaction
            ?? throw new InvalidOperationException("Outbox enqueue requires an active transaction.");

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO core.OutboxMessages (EventType, AggregateType, AggregateId, Payload, OccurredAt)
            VALUES (@EventType, @AggregateType, @AggregateId, @Payload, @OccurredAt)
            """,
            new
            {
                EventType = eventType,
                AggregateType = aggregateType,
                AggregateId = aggregateId,
                Payload = JsonSerializer.Serialize(payload),
                OccurredAt = clock.UtcNow
            },
            transaction, cancellationToken: ct));
    }
}
