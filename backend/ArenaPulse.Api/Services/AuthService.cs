using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ArenaPulse.Api.Services;

public enum AuthStatus
{
    Success,
    ValidationFailed,
    Conflict,
    InvalidCredentials,
}

/// <summary>Outcome of an auth operation. <see cref="Errors"/> is keyed by camelCase request field.</summary>
public sealed record AuthResult(AuthStatus Status, AuthResponse? Response, Dictionary<string, string[]> Errors)
{
    public static AuthResult Success(AuthResponse response) => new(AuthStatus.Success, response, []);
    public static AuthResult Invalid(Dictionary<string, string[]> errors) => new(AuthStatus.ValidationFailed, null, errors);
    public static AuthResult Conflict(Dictionary<string, string[]> errors) => new(AuthStatus.Conflict, null, errors);
    public static AuthResult Unauthorized() => new(AuthStatus.InvalidCredentials, null, []);
}

public sealed partial class AuthService(ArenaPulseDbContext db, JwtOptions jwt)
{
    private const int MaxEmailLength = 255;
    private const int MinPasswordLength = 8;

    // BCrypt silently ignores everything past 72 bytes.
    private const int MaxPasswordBytes = 72;

    // Verified against when the email is unknown, so both failure paths cost the same time.
    private static readonly Lazy<string> DummyHash = new(() => BCrypt.Net.BCrypt.HashPassword("no-such-user"));

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+\z")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^[A-Za-z0-9_-]{3,50}\z")]
    private static partial Regex UsernamePattern();

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);
        var username = request.Username?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        var errors = new Dictionary<string, string[]>();

        if (email.Length == 0)
            errors["email"] = ["Email is required."];
        else if (email.Length > MaxEmailLength)
            errors["email"] = [$"Email must be at most {MaxEmailLength} characters."];
        else if (!EmailPattern().IsMatch(email))
            errors["email"] = ["Email format is invalid."];

        if (username.Length == 0)
            errors["username"] = ["Username is required."];
        else if (!UsernamePattern().IsMatch(username))
            errors["username"] = ["Username must be 3-50 characters: letters, digits, '_' or '-'."];

        if (password.Length == 0)
            errors["password"] = ["Password is required."];
        else if (password.Length < MinPasswordLength)
            errors["password"] = [$"Password must be at least {MinPasswordLength} characters."];
        else if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
            errors["password"] = [$"Password must be at most {MaxPasswordBytes} bytes."];

        if (errors.Count > 0)
            return AuthResult.Invalid(errors);

        var conflicts = await FindConflictsAsync(email, username, ct);
        if (conflicts.Count > 0)
            return AuthResult.Conflict(conflicts);

        var starterIds = await db.Unlockables
            .Where(u => u.IsDefaultUnlocked)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var user = new User
        {
            Email = email,
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        };
        user.PlayerProfile = new PlayerProfile
        {
            UserId = user.Id,
            PlayerUnlockables = starterIds
                .Select(id => new PlayerUnlockable { UnlockableId = id, IsEquipped = true })
                .ToList(),
        };

        // A single SaveChanges runs in one transaction: user, profile and starters commit together.
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another registration may have taken the email or username since the check above.
            db.ChangeTracker.Clear();
            var raced = await FindConflictsAsync(email, username, ct);
            if (raced.Count == 0)
                throw;

            return AuthResult.Conflict(raced);
        }

        return AuthResult.Success(CreateResponse(user));
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);
        var password = request.Password ?? string.Empty;

        var errors = new Dictionary<string, string[]>();
        if (email.Length == 0)
            errors["email"] = ["Email is required."];
        if (password.Length == 0)
            errors["password"] = ["Password is required."];
        if (errors.Count > 0)
            return AuthResult.Invalid(errors);

        if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
            return AuthResult.Unauthorized();

        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, ct);
        var passwordMatches = BCrypt.Net.BCrypt.Verify(password, user?.PasswordHash ?? DummyHash.Value);

        return user is not null && passwordMatches
            ? AuthResult.Success(CreateResponse(user))
            : AuthResult.Unauthorized();
    }

    private static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? string.Empty;

    private async Task<Dictionary<string, string[]>> FindConflictsAsync(string email, string username, CancellationToken ct)
    {
        var conflicts = new Dictionary<string, string[]>();
        var usernameKey = username.ToLowerInvariant();

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            conflicts["email"] = ["Email is already registered."];

        if (await db.Users.AnyAsync(u => u.Username.ToLower() == usernameKey, ct))
            conflicts["username"] = ["Username is already taken."];

        return conflicts;
    }

    private AuthResponse CreateResponse(User user)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(jwt.ExpiresInMinutes);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(ClaimTypes.Name, user.Username),
            ]),
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return new AuthResponse(token, expiresAt, user.Id, user.Email, user.Username);
    }
}
