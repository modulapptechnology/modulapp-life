namespace Life.Domain.Audit;

public enum AuditAction
{
    UserRegistered = 0,
    LoginSucceeded = 1,
    LoginFailed = 2,
    SessionEnded = 3,
    PasswordChanged = 4,
    PasswordChangeRejected = 5,
    PasswordReset = 6,
    AccessDenied = 7,
    WorkspaceArchived = 8,
    TaskDeleted = 9,
    SubscriptionReconciled = 10,
    EventCreated = 11,
    MemberRoleChanged = 12,
    MemberRemoved = 13,
}
