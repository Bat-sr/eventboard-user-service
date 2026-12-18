namespace EventBoard.UserService.Contracts;

public class UserProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public string? Email { get; set; }
    public string? DisplayName { get; set; }
    public string? ProfileSlug { get; set; }
    public string? About { get; set; }
    public string? AvatarUrl { get; set; }
    public string? Tags { get; set; }
    public string? Interests { get; set; }
}

public class PublicUserDto
{
    public string Id { get; set; } = string.Empty;
    public string? ProfileSlug { get; set; }
    public string? DisplayName { get; set; }
}

public class UpdateProfileRequest
{
    public string DisplayName { get; set; } = string.Empty;
    public string? About { get; set; }
    public string? Tags { get; set; }
    public string? Interests { get; set; }
    public string? AvatarUrl { get; set; }
}

public class LookupRequest
{
    public List<string> Ids { get; set; } = new();
}

public class UserLookupDto
{
    public string Id { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public string? DisplayName { get; set; }
    public string? ProfileSlug { get; set; }
}
