using ERPSystem.Application.Accounting.JournalEntries;
using MediatR;

namespace ERPSystem.API.BackgroundServices;

/// <summary>
/// خدمة خلفية مجدولة لتشغيل القيود المتكررة المستحقة تلقائياً
/// </summary>
public class RecurringJournalBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RecurringJournalBackgroundService> _logger;

    public RecurringJournalBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<RecurringJournalBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("AccountingAutomation:RecurringJournalsEnabled", true);
        if (!enabled)
        {
            _logger.LogInformation("RecurringJournalBackgroundService is disabled by configuration.");
            return;
        }

        var intervalMinutes = Math.Max(5, _configuration.GetValue("AccountingAutomation:RecurringJournalsIntervalMinutes", 60));

        // Short startup delay to allow migrations/seeding to complete
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                var result = await mediator.Send(new RunRecurringJournalsCommand { AsOfDate = DateTime.Today }, stoppingToken);

                if (result.GeneratedCount > 0)
                {
                    _logger.LogInformation(
                        "RecurringJournalBackgroundService generated {Count} journal entries: {Entries}",
                        result.GeneratedCount,
                        string.Join(", ", result.EntryNumbers));
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while running scheduled recurring journals.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
