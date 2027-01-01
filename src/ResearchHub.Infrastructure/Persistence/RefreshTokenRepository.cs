using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ResearchHub.Application.Common;
using ResearchHub.Domain.Entities;

namespace ResearchHub.Infrastructure.Persistence
{
    public class RefreshTokenRepository : IRefreshTokenRepository
    {
        private readonly ResearchHubDbContext _dbContext;

        public RefreshTokenRepository(ResearchHubDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash) =>
            _dbContext.RefreshTokens.SingleOrDefaultAsync(r => r.TokenHash == tokenHash);

        public Task AddAsync(RefreshToken refreshToken)
        {
            _dbContext.RefreshTokens.Add(refreshToken);
            return Task.CompletedTask;
        }
        public async Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId) =>
            await _dbContext.RefreshTokens
                .Where(r => r.UserId == userId && r.RevokedAt == null && r.ExpiresAt > DateTime.UtcNow)
                .ToListAsync();
    }
}