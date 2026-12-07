using ERPSystem.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.System.Services;

public static class BranchAccessHelper
{
    /// <summary>
    /// Returns the branch IDs assigned to the user via UserBranches, or null if unrestricted.
    /// </summary>
    public static async Task<List<int>?> GetAllowedBranchIdsAsync(IERPDbContext context, int? userId, CancellationToken cancellationToken)
    {
        if (!userId.HasValue || userId.Value <= 0)
            return null;

        var branchIds = await context.UserBranches
            .AsNoTracking()
            .Where(ub => ub.UserId == userId.Value)
            .Select(ub => ub.BranchId)
            .ToListAsync(cancellationToken);

        return branchIds.Count > 0 ? branchIds : null;
    }

    public static async Task<bool> HasBranchAccessAsync(IERPDbContext context, int? userId, int branchId, CancellationToken cancellationToken)
    {
        var allowed = await GetAllowedBranchIdsAsync(context, userId, cancellationToken);
        return allowed == null || allowed.Contains(branchId);
    }
}
