using Microsoft.EntityFrameworkCore;
using ZZApp.Application.MarketSchedules;
using ZZApp.Domain;

namespace ZZApp.Infrastructure.Persistence.Repositories;

public sealed class EfMarketScheduleRepository(ApplicationDbContext context) : IMarketScheduleRepository
{
    public Task<MarketSchedule> GetAsync(CancellationToken ct) =>
        context.MarketSchedules.OrderBy(schedule => schedule.Id).FirstAsync(ct);

    public async Task UpdateAsync(MarketSchedule schedule, CancellationToken ct)
    {
        context.MarketSchedules.Update(schedule);
        await context.SaveChangesAsync(ct);
    }
}
