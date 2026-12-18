namespace EventBoard.UserService.Contracts;

public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class AuthUserDto
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? ProfileSlug { get; set; }
}

public class AuthResponse
{
    public string Token { get; set; } = string.Empty;
    /// <summary>When the token expires (UTC).</summary>
    public DateTime ExpiresAt { get; set; }
    public AuthUserDto User { get; set; } = new();
}
