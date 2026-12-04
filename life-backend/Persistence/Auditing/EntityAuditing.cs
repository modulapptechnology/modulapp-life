using Life.Domain.Audit;
using Life.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Life.Persistence.Auditing;

public static class EntityAuditing
{
    public static void Apply(ChangeTracker changeTracker, DateTime utcNow)
    {
        RejectAuditEventChanges(changeTracker);

        foreach (var entry in changeTracker.Entries<BaseEntity>().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = utcNow;
                    entry.Entity.UpdatedAt = utcNow;
                    break;
                case EntityState.Modified:
                    entry.Property(entity => entity.CreatedAt).IsModified = false;
                    entry.Entity.UpdatedAt = utcNow;
                    break;
                case EntityState.Deleted:
                    entry.State = EntityState.Modified;
                    entry.Property(entity => entity.CreatedAt).IsModified = false;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.DeletedAt = utcNow;
                    entry.Entity.UpdatedAt = utcNow;
                    break;
            }
        }
    }

    private static void RejectAuditEventChanges(ChangeTracker changeTracker)
    {
        var changed = changeTracker.Entries<AuditEvent>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted);

        if (changed)
        {
            throw new InvalidOperationException("Audit events are write-only and cannot be modified or deleted.");
        }
    }
}
