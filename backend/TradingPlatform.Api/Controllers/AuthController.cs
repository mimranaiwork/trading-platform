using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Api.Auth;
using TradingPlatform.Api.Data;

namespace TradingPlatform.Api.Controllers;

public record RegisterRequest(string Username, string Password);
public record LoginRequest(string Username, string Password);
public record AuthResponse(string Token, string Username, string Role);

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly ITradingRepository _repo;
    private readonly JwtTokenService _jwt;

    public AuthController(ITradingRepository repo, JwtTokenService jwt)
    {
        _repo = repo;
        _jwt = jwt;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) || req.Password.Length < 8)
            return BadRequest(new { error = "Username required and password must be at least 8 characters" });

        if (await _repo.GetUserByUsernameAsync(req.Username) is not null)
            return Conflict(new { error = "Username already taken" });

        var hash = PasswordHasher.Hash(req.Password);
        var user = await _repo.CreateUserAsync(req.Username, hash);
        await _repo.CreatePortfolioAsync(user.Id, initialCash: 1_000_000m);

        var token = _jwt.GenerateToken(user.Id.ToString(), user.Username, user.Role);
        return Ok(new AuthResponse(token, user.Username, user.Role));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req)
    {
        var user = await _repo.GetUserByUsernameAsync(req.Username);
        if (user is null || !PasswordHasher.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new { error = "Invalid username or password" });

        var token = _jwt.GenerateToken(user.Id.ToString(), user.Username, user.Role);
        return Ok(new AuthResponse(token, user.Username, user.Role));
    }
}
