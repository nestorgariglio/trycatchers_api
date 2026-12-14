using TryCatchers.Domain.Users;

namespace TryCatchers.Application.Auth.Interfaces;

public interface IPasswordHasherService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string hashedPassword, string providedPassword);
}
