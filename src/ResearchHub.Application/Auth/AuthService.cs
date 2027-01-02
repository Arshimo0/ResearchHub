using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ResearchHub.Application.Common;
using ResearchHub.Domain.Entities;
using FluentValidation;
using ResearchHub.Application.Users;
namespace ResearchHub.Application.Auth
{
    public class AuthService
    {
        private const int RefreshTokenExpiryDays = 7;

        private readonly IUserRepository _userRepository;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly IValidator<RegisterRequest> _registerValidator;
        private readonly IValidator<LoginRequest> _loginValidator;
        private readonly RefreshTokenPolicy _refreshTokenPolicy;
        public AuthService(
            IUserRepository userRepository,
            IRefreshTokenRepository refreshTokenRepository,
            IUnitOfWork unitOfWork,
            IPasswordHasher passwordHasher,
            ITokenService tokenService,
            IValidator<RegisterRequest> registerValidator,
            IValidator<LoginRequest> loginValidator,
            RefreshTokenPolicy refreshTokenPolicy)
        {
            _userRepository = userRepository;
            _refreshTokenRepository = refreshTokenRepository;
            _unitOfWork = unitOfWork;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _registerValidator = registerValidator;
            _loginValidator = loginValidator;
            _refreshTokenPolicy = refreshTokenPolicy;
        }

        public async Task<AuthResult> RegisterAsync(RegisterRequest request)
        {
            await _registerValidator.ValidateOrThrowAsync(request);
            var existingUser = await _userRepository.GetByEmailAsync(request.Email);
            if (existingUser is not null)
                throw new InvalidOperationException("A user with this email already exists.");

            var passwordHash = _passwordHasher.Hash(request.Password);
            var user = new User(request.Email, request.DisplayName, passwordHash);

            await _userRepository.AddAsync(user);
            await _unitOfWork.SaveChangesAsync();

            return await IssueTokensAsync(user);
        }

        public async Task<AuthResult> LoginAsync(LoginRequest request)
        {
            await _loginValidator.ValidateOrThrowAsync(request);

            var user = await _userRepository.GetByEmailAsync(request.Email);
            if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
                throw new UnauthorizedAccessException("Invalid email or password.");

            // The password is right, so the plain text is at hand: upgrade a hash made with fewer iterations
            // than the current setting. It is saved together with the new tokens, in one save.
            if (_passwordHasher.NeedsRehash(user.PasswordHash))
                user.ChangePasswordHash(_passwordHasher.Hash(request.Password));

            return await IssueTokensAsync(user);
        }

        public async Task<AuthResult> RefreshAsync(string refreshToken)
        {
            var storedToken = await _refreshTokenRepository.GetByTokenHashAsync(_tokenService.HashRefreshToken(refreshToken));
            if (storedToken is null)
                throw new UnauthorizedAccessException("Invalid or expired refresh token.");

            if (storedToken.RevokedAt is { } revokedAt)
            {
                // A token is single use. Presenting a revoked one is either two tabs racing, right after the
                // rotation, or a sign that a copy of the token exists somewhere else. Past the grace period,
                // assume the worst and end every session of this user.
                if (DateTime.UtcNow - revokedAt >= _refreshTokenPolicy.ReuseGracePeriod)
                    await RevokeAllSessionsAsync(storedToken.UserId);

                throw new UnauthorizedAccessException("Invalid or expired refresh token.");
            }

            if (!storedToken.IsActive)
                throw new UnauthorizedAccessException("Invalid or expired refresh token.");

            var user = await _userRepository.GetByIdAsync(storedToken.UserId)
                ?? throw new UnauthorizedAccessException("Invalid or expired refresh token.");

            storedToken.Revoke();

            return await IssueTokensAsync(user);
        }

        private async Task RevokeAllSessionsAsync(Guid userId)
        {
            var active = await _refreshTokenRepository.GetActiveByUserIdAsync(userId);
            if (active.Count == 0)
                return;

            foreach (var token in active)
                token.Revoke();

            await _unitOfWork.SaveChangesAsync();
        }
        public async Task LogoutAsync(string refreshToken)
        {
            var stored = await _refreshTokenRepository.GetByTokenHashAsync(_tokenService.HashRefreshToken(refreshToken));
            if (stored is null || !stored.IsActive)
                return;

            stored.Revoke();
            await _unitOfWork.SaveChangesAsync();
        }
        private async Task<AuthResult> IssueTokensAsync(User user)
        {
            var (accessToken, expiresAt) = _tokenService.GenerateAccessToken(user);
            var refreshTokenValue = _tokenService.GenerateRefreshToken();

            var refreshToken = new RefreshToken(user.Id, _tokenService.HashRefreshToken(refreshTokenValue), DateTime.UtcNow.AddDays(RefreshTokenExpiryDays));
            await _refreshTokenRepository.AddAsync(refreshToken);
            await _unitOfWork.SaveChangesAsync();

            return new AuthResult(accessToken, refreshTokenValue, expiresAt, UserDto.FromEntity(user));
        }
    }
}