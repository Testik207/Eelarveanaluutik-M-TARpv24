using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Security;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace Eelarveanaluutik.Tests;

public class AuthServiceTests
{
    private readonly Mock<IUserRepository> users = new();
    private readonly PasswordHasher<AppUser> passwords = new();
    private readonly Mock<ITokenIssuer> tokens = new();

    private AuthService CreateService()
    {
        tokens.Setup(x => x.Create(It.IsAny<AppUser>())).Returns((AppUser user) =>
            new AuthResponse("test-token", DateTime.UtcNow.AddHours(1), new UserDto(user.Id, user.Email, user.DisplayName, user.Role.ToString())));
        return new AuthService(users.Object, passwords, tokens.Object);
    }

    [Fact]
    public async Task RegistrationHashesPasswordAndCreatesAUser()
    {
        AppUser? saved = null;
        users.Setup(x => x.AddAsync(It.IsAny<AppUser>(), It.IsAny<CancellationToken>()))
            .Callback<AppUser, CancellationToken>((user, _) => saved = user).Returns(Task.CompletedTask);
        var result = await CreateService().RegisterAsync(Request());
        Assert.NotNull(saved);
        Assert.Equal(UserRole.User, saved.Role);
        Assert.Equal("ALICE@EXAMPLE.COM", saved.NormalizedEmail);
        Assert.Equal("Alice", saved.DisplayName);
        Assert.NotEqual(Request().Password, saved.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, passwords.VerifyHashedPassword(saved, saved.PasswordHash!, Request().Password));
        Assert.Equal(saved.Id, result.User.Id);
    }

    [Fact]
    public async Task RegistrationRejectsAnExistingNormalizedEmail()
    {
        users.Setup(x => x.FindByNormalizedEmailAsync("ALICE@EXAMPLE.COM", It.IsAny<CancellationToken>())).ReturnsAsync(new AppUser());
        await Assert.ThrowsAsync<EmailConflictException>(() => CreateService().RegisterAsync(Request()));
        users.Verify(x => x.AddAsync(It.IsAny<AppUser>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(129)]
    public async Task RegistrationRejectsPasswordsOutsideTheAllowedLength(int length)
    {
        var request = Request();
        request.Password = new string('a', length);
        await Assert.ThrowsAsync<RequestValidationException>(() => CreateService().RegisterAsync(request));
        users.Verify(x => x.AddAsync(It.IsAny<AppUser>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("no-password")]
    [InlineData("wrong-password")]
    public async Task InvalidLoginsReturnTheSameError(string scenario)
    {
        AppUser? user = scenario == "missing" ? null : new AppUser { Email = "alice@example.com" };
        if (scenario == "wrong-password") user!.PasswordHash = passwords.HashPassword(user, "another-password");
        users.Setup(x => x.FindByNormalizedEmailAsync("ALICE@EXAMPLE.COM", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => CreateService().LoginAsync(new LoginRequest
        {
            Email = "Alice@example.com", Password = "correct-password"
        }));
        tokens.Verify(x => x.Create(It.IsAny<AppUser>()), Times.Never);
    }

    [Fact]
    public async Task LoginUsesTheStoredAccountAndRole()
    {
        var user = new AppUser { Email = "alice@example.com", Role = UserRole.Service };
        user.PasswordHash = passwords.HashPassword(user, "correct-password");
        users.Setup(x => x.FindByNormalizedEmailAsync("ALICE@EXAMPLE.COM", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var result = await CreateService().LoginAsync(new LoginRequest { Email = "Alice@example.com", Password = "correct-password" });
        Assert.Equal("Service", result.User.Role);
        tokens.Verify(x => x.Create(user), Times.Once);
    }

    internal static RegisterRequest Request() => new()
    {
        Email = "Alice@example.com", DisplayName = " Alice ", Password = "correct-password"
    };
}
