using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using EventBoard.UserService.Auth;
using EventBoard.UserService.Contracts;
using EventBoard.UserService.Data;
using EventBoard.UserService.Helpers;
using EventBoard.UserService.Models;

namespace EventBoard.UserService.Controllers;

/// <summary>
/// Register, login and refresh. This is the only place where user tokens are created.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UsersDbContext _db;
    private readonly UserTokenIssuer _tokens;

    public AuthController(UserManager<ApplicationUser> userManager, UsersDbContext db, UserTokenIssuer tokens)
    {
        _userManager = userManager;
        _db = db;
        _tokens = tokens;
    }

    // POST /api/auth/register
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (request == null
            || string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrEmpty(request.Password)
            || string.IsNullOrWhiteSpace(request.DisplayName))
        {
            return BadRequest(new { errors = new[] { "Email, password and display name are required." } });
        }

        var user = new ApplicationUser
        {
            UserName    = request.Email,
            Email       = request.Email,
            DisplayName = request.DisplayName,
            ProfileSlug = await SlugGenerator.GenerateUniqueProfileSlugAsync(_db, request.DisplayName),
            CreatedAt   = DateTime.Now
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            // The Identity messages are returned unchanged (e.g. "Username 'x' is already taken.").
            return BadRequest(new { errors = result.Errors.Select(e => e.Description).ToList() });
        }

        return Ok(BuildResponse(user));
    }

    // POST /api/auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (request == null || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
            return Unauthorized();

        var user = await _userManager.FindByNameAsync(request.Email);
        if (user == null || !await _userManager.CheckPasswordAsync(user, request.Password))
            return Unauthorized();

        return Ok(BuildResponse(user));
    }

    // POST /api/auth/refresh   (Authorization: Bearer <old token>, the token may be expired)
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        var header = Request.Headers["Authorization"].ToString();
        const string prefix = "Bearer ";
        if (!header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return Unauthorized();

        var info = await _tokens.ValidateForRefreshAsync(header.Substring(prefix.Length).Trim());
        if (info == null)
            return Unauthorized();

        var user = await _userManager.FindByIdAsync(info.UserId);
        if (user == null || !string.Equals(user.SecurityStamp, info.SecurityStamp, StringComparison.Ordinal))
            return Unauthorized();

        return Ok(BuildResponse(user));
    }

    private AuthResponse BuildResponse(ApplicationUser user)
    {
        var (token, expiresAtUtc) = _tokens.Issue(user);
        return new AuthResponse
        {
            Token = token,
            ExpiresAt = expiresAtUtc,
            User = new AuthUserDto
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                DisplayName = user.DisplayName,
                ProfileSlug = user.ProfileSlug
            }
        };
    }
}
