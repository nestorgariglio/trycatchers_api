using TryCatchers.Domain.Users;

namespace TryCatchers.Application.Auth.Interfaces;

public interface IJwtTokenGenerator
{
    string GenerateToken(User user);
}
