namespace OrderManagement.Domain.Common;

public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : notnull
{
    public TId Id { get; }

    protected Entity(TId id)
    {
        if (id is null ||
            EqualityComparer<TId>.Default.Equals(id, default!))
        {
            throw new ArgumentException(
                "Entity identifier cannot be null or default.",
                nameof(id));
        }

        Id = id;
    }

    public bool Equals(Entity<TId>? other)
    {
        if (other is null)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        if (GetType() != other.GetType())
            return false;

        return EqualityComparer<TId>.Default.Equals(Id, other.Id);
    }

    public override bool Equals(object? obj)
        => obj is Entity<TId> other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(GetType(), Id);

    public static bool operator ==(
        Entity<TId>? left,
        Entity<TId>? right)
        => Equals(left, right);

    public static bool operator !=(
        Entity<TId>? left,
        Entity<TId>? right)
        => !Equals(left, right);
}
