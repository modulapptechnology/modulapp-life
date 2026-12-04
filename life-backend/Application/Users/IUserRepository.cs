using Life.Domain.Users;

namespace Life.Application.Users;

public interface IUserRepository
{
    Task AddAsync(User user, EmailVerificationToken token, CancellationToken cancellationToken = default);

    void AddVerificationToken(EmailVerificationToken token);

    Task<EmailVerificationToken?> FindLatestVerificationTokenAsync(
        string email,
        CancellationToken cancellationToken = default);

    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    void AddLoginAttempt(LoginAttempt attempt);
}
