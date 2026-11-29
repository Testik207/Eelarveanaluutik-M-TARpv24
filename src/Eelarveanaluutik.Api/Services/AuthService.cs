using System.ComponentModel.DataAnnotations;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Security;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Identity;

namespace Eelarveanaluutik.Api.Services;

public class AuthService(IUserRepository users, IPasswordHasher<AppUser> passwordHasher, ITokenIssuer tokens) : IAuthService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var user = await CreateUserAsync(request, UserRole.User, cancellationToken);
        return tokens.Create(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request);
        var user = await users.FindByNormalizedEmailAsync(request.Email.Trim().ToUpperInvariant(), cancellationToken);
        if (user?.PasswordHash is null ||
            passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            throw new InvalidCredentialsException();
        }
        return tokens.Create(user);
    }

    public async Task<UserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(id, cancellationToken);
        return user is null ? null : ToDto(user);
    }

    public async Task<UserDto> CreateAccountAsync(RegisterRequest request, UserRole role, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        return ToDto(await CreateUserAsync(request, role, cancellationToken));
    }

    private async Task<AppUser> CreateUserAsync(RegisterRequest request, UserRole role, CancellationToken cancellationToken)
    {
        Validate(request);
        var email = request.Email.Trim();
        var normalized = email.ToUpperInvariant();
        if (await users.FindByNormalizedEmailAsync(normalized, cancellationToken) is not null)
        {
            throw new EmailConflictException();
        }
        var user = new AppUser
        {
            Email = email, NormalizedEmail = normalized, DisplayName = request.DisplayName.Trim(), Role = role
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        await users.AddAsync(user, cancellationToken);
        return user;
    }

    private static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
        {
            var fields = errors.SelectMany(error => error.MemberNames.DefaultIfEmpty("request")
                    .Select(member => (member, message: error.ErrorMessage ?? "Invalid value.")))
                .GroupBy(x => x.member).ToDictionary(x => x.Key, x => x.Select(y => y.message).ToArray());
            throw new RequestValidationException(fields);
        }
    }

    private static UserDto ToDto(AppUser user) => new(user.Id, user.Email, user.DisplayName, user.Role.ToString());
}
