namespace Life.Application.Audit;

public interface IAuditLog
{
    void Record(AuditEntry entry);
}
