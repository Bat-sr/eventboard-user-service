using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EventBoard.UserService.Auth;
using EventBoard.UserService.Contracts;
using EventBoard.UserService.Data;
using EventBoard.UserService.Helpers;
using EventBoard.UserService.Models;

namespace EventBoard.UserService.Controllers;

/// <summary>
/// Profiles and the people list. Every action names its authorization on purpose
/// (the test AuthorizationCoverageTests fails if one is missing).
/// </summary>
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly UsersDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public UsersController(UsersDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // GET /api/users   (People/Index)
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetAll()
    {
        var users = await _db.Users
            .OrderBy(u => u.DisplayName)
            .Select(u => new UserCardModel
            {
                Id          = u.Id,
                ProfileSlug = u.ProfileSlug,
                DisplayName = u.DisplayName ?? u.UserName ?? "Unknown",
                About       = u.About,
                AvatarUrl   = u.AvatarUrl,
                Tags        = u.Tags,
                Interests   = u.Interests
            })
            .ToListAsync();

        return Ok(users);
    }

    // GET /api/users/search?q=john   (People/Search)
    [HttpGet("search")]
    [Authorize]
    public async Task<IActionResult> Search(string? q)
    {
        var query = _db.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(u =>
                EF.Functions.ILike(u.DisplayName ?? "", $"%{q}%") ||
                EF.Functions.ILike(u.UserName    ?? "", $"%{q}%") ||
                EF.Functions.ILike(u.Tags        ?? "", $"%{q}%") ||
                EF.Functions.ILike(u.Interests   ?? "", $"%{q}%"));

        var results = await query
            .OrderBy(u => u.DisplayName)
            .Select(u => new {
                id          = u.Id,
                profileSlug = u.ProfileSlug,
                displayName = u.DisplayName ?? u.UserName ?? "Unknown",
                about       = u.About,
                avatarUrl   = u.AvatarUrl,
                tags        = u.Tags,
                interests   = u.Interests
            })
            .ToListAsync();

        return Ok(results);
    }

    // GET /api/users/me   (own profile)
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetMe()
    {
        var userId = User.GetUserId();
        if (userId == null) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        // Lazily generate ProfileSlug for existing users who pre-date this feature
        if (user.ProfileSlug == null)
        {
            user.ProfileSlug = await SlugGenerator.GenerateUniqueProfileSlugAsync(_db, user.DisplayName ?? user.UserName ?? "user");
            await _userManager.UpdateAsync(user);
        }

        return Ok(ToProfile(user));
    }

    // PUT /api/users/me   (update own profile; only the user in the token can be changed)
    [HttpPut("me")]
    [Authorize]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileRequest request)
    {
        var userId = User.GetUserId();
        if (userId == null) return Unauthorized();
        if (request == null) return BadRequest(new { errors = new[] { "Request body is required." } });

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        user.DisplayName = request.DisplayName;
        user.About       = request.About;
        user.Tags        = request.Tags;
        user.Interests   = request.Interests;
        user.AvatarUrl   = request.AvatarUrl;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description).ToList() });

        return NoContent();
    }

    // GET /api/users/by-slug/{slug}
    [HttpGet("by-slug/{slug}")]
    [Authorize]
    public async Task<IActionResult> GetBySlug(string slug)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.ProfileSlug == slug);
        if (user == null) return NotFound();

        return Ok(ToProfile(user));
    }

    // GET /api/users/{id}   (also used by event-service and engagement-service)
    [HttpGet("{id}")]
    [Authorize(Policy = "UserOrService")]
    public async Task<IActionResult> GetById(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        return Ok(ToProfile(user));
    }

    // GET /api/users/{id}/public   (the Event/Join page is public, so this is anonymous)
    [HttpGet("{id}/public")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublic(string id)
    {
        var user = await _db.Users
            .Where(u => u.Id == id)
            .Select(u => new PublicUserDto { Id = u.Id, ProfileSlug = u.ProfileSlug, DisplayName = u.DisplayName })
            .FirstOrDefaultAsync();

        if (user == null) return NotFound();

        return Ok(user);
    }

    // POST /api/users/lookup   body: { "ids": ["...", "..."] }
    [HttpPost("lookup")]
    [Authorize(Policy = "UserOrService")]
    public async Task<IActionResult> Lookup([FromBody] LookupRequest request)
    {
        var ids = (request?.Ids ?? new List<string>()).Distinct().Take(500).ToList();
        if (ids.Count == 0) return Ok(new List<UserLookupDto>());

        var users = await _db.Users
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserLookupDto
            {
                Id          = u.Id,
                UserName    = u.UserName,
                DisplayName = u.DisplayName,
                ProfileSlug = u.ProfileSlug
            })
            .ToListAsync();

        return Ok(users);
    }

    private static UserProfileDto ToProfile(ApplicationUser user) => new UserProfileDto
    {
        Id          = user.Id,
        UserName    = user.UserName,
        Email       = user.Email,
        DisplayName = user.DisplayName,
        ProfileSlug = user.ProfileSlug,
        About       = user.About,
        AvatarUrl   = user.AvatarUrl,
        Tags        = user.Tags,
        Interests   = user.Interests
    };
}
