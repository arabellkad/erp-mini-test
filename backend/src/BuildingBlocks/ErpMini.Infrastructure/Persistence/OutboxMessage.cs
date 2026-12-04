using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ErpMini.Infrastructure.Persistence;

/// <summary>
/// Integration event stored in the same transaction as the business change (transactional outbox).
/// A dispatcher delivers it to other modules; this keeps modules decoupled and lets a module move
/// to its own service later without changing how it publishes events.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Type { get; init; }
    public required string Payload { get; init; }
    public Guid? CompanyId { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? Error { get; set; }

    public static OutboxMessage From<T>(T @event, Guid? companyId, DateTimeOffset occurredAt) where T : notnull => new()
    {
        Type = typeof(T).FullName!,
        Payload = JsonSerializer.Serialize(@event),
        CompanyId = companyId,
        OccurredAt = occurredAt,
    };
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.Property(x => x.Type).HasMaxLength(300);
        builder.Property(x => x.Payload).HasColumnType("jsonb");
        builder.HasIndex(x => x.ProcessedAt).HasFilter("processed_at IS NULL");
    }
}
