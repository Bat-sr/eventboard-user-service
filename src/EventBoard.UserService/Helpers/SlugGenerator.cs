using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using EventBoard.UserService.Data;

namespace EventBoard.UserService.Helpers;

public static class SlugGenerator
{
    /// <summary>
    /// Converts a display name to a URL-safe slug and ensures it is unique
    /// across all existing profile slugs. (Moved from LoginController / ProfileController.)
    /// </summary>
    public static async Task<string> GenerateUniqueProfileSlugAsync(UsersDbContext db, string displayName)
    {
        // Lowercase, replace spaces/special chars with underscores, collapse duplicates
        var baseSlug = Regex.Replace(displayName.ToLowerInvariant(), @"[^a-z0-9]+", "_").Trim('_');
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "user";

        var slug = baseSlug;
        int suffix = 1;
        while (await db.Users.AnyAsync(u => u.ProfileSlug == slug))
            slug = baseSlug + "_" + suffix++;

        return slug;
    }
}
