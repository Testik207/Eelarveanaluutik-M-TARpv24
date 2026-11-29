namespace Eelarveanaluutik.Contracts;

public record UserDto(Guid Id, string Email, string DisplayName, string Role);

public record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);
