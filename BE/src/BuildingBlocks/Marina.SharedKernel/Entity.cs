namespace Marina.SharedKernel;

public abstract class Entity
{
    public int Id { get; protected set; }
}

public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}
