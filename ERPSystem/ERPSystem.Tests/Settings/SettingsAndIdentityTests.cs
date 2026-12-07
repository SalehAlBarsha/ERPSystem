using ERPSystem.Application.Accounting.Currencies;
using ERPSystem.Application.Identity.Auth.Commands;
using ERPSystem.Application.Identity.Users.Commands;
using ERPSystem.Application.Identity.Users.Queries;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Application.System.Queries;
using ERPSystem.Application.System.Settings.Commands;
using ERPSystem.Application.System.Settings.Queries;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.System.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Settings;

public class SettingsAndIdentityTests
{
    [Fact]
    public async Task UpdateSystemSettings_ValidatesFractionDigitsAndAccounts_AndAssignsProperGroups()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new UpdateSystemSettingsCommandHandler(context);

        // Invalid fraction digits should throw
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new UpdateSystemSettingsCommand
        {
            Settings = new Dictionary<string, string> { { "CurrencyFractionDigits", "6" } }
        }, CancellationToken.None));

        // Summary account should be rejected
        context.Accounts.Add(new Account
        {
            Id = 200,
            AccountCode = "1",
            AccountNameAr = "الأصول",
            AccountType = AccountType.Asset,
            AccountNature = AccountNature.Debit,
            IsSummary = true,
            IsActive = true
        });
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new UpdateSystemSettingsCommand
        {
            Settings = new Dictionary<string, string> { { "DefaultCustomerAccountId", "200" } }
        }, CancellationToken.None));

        // Valid update should persist with proper groups, sync DefaultCurrency to base currency (SAR), and ignore per-user keys
        var result = await handler.Handle(new UpdateSystemSettingsCommand
        {
            Settings = new Dictionary<string, string>
            {
                { "CurrencyFractionDigits", "2" },
                { "DefaultCurrency", "USD" }, // Base currency in TestDbContextFactory is SAR
                { "RequirePasswordComplexity", "true" },
                { "ReportHeader", "ترويسة" },
                { "Dock_Apps_Order", "Sales,Accounting" },
                { "Dock_Apps_Order_User_5", "Settings" }
            }
        }, CancellationToken.None);

        Assert.True(result);

        var all = await new GetSystemSettingsQueryHandler(context).Handle(new GetSystemSettingsQuery(), CancellationToken.None);
        Assert.Equal("SAR", all.First(s => s.Key == "DefaultCurrency").Value);
        Assert.Equal("Security", all.First(s => s.Key == "RequirePasswordComplexity").Group);
        Assert.Equal("Printing", all.First(s => s.Key == "ReportHeader").Group);
        Assert.Equal("UI", all.First(s => s.Key == "Dock_Apps_Order").Group);
        Assert.DoesNotContain(all, s => s.Key == "Dock_Apps_Order_User_5");
    }

    [Fact]
    public async Task CreateCurrency_AsBase_SyncsDefaultCurrencySetting()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new CreateCurrencyCommandHandler(context);

        await handler.Handle(new CreateCurrencyCommand
        {
            Code = "LYD",
            NameAr = "دينار ليبي",
            NameEn = "Libyan Dinar",
            ExchangeRate = 1m,
            IsBaseCurrency = true
        }, CancellationToken.None);

        var setting = await context.SystemSettings.FirstOrDefaultAsync(s => s.Key == "DefaultCurrency");
        Assert.NotNull(setting);
        Assert.Equal("LYD", setting!.Value);
    }

    [Fact]
    public async Task CreateAndUpdateUser_EnforcePasswordComplexityAndUniqueness()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.SystemSettings.Add(new SystemSetting
        {
            Key = "RequirePasswordComplexity",
            Value = "true",
            Group = "Security"
        });
        await context.SaveChangesAsync();

        var createHandler = new CreateUserCommandHandler(context);
        var updateHandler = new UpdateUserCommandHandler(context);

        // Weak password fails on create
        await Assert.ThrowsAsync<Exception>(() => createHandler.Handle(new CreateUserCommand
        {
            Username = "ali",
            FullNameAr = "علي",
            Email = "ali@example.com",
            Password = "simple",
            IsActive = true
        }, CancellationToken.None));

        var user1Id = await createHandler.Handle(new CreateUserCommand
        {
            Username = "ali",
            FullNameAr = "علي",
            Email = "ali@example.com",
            Password = "Password@1",
            IsActive = true
        }, CancellationToken.None);

        var user2Id = await createHandler.Handle(new CreateUserCommand
        {
            Username = "omar",
            FullNameAr = "عمر",
            Email = "omar@example.com",
            Password = "Password@2",
            IsActive = true
        }, CancellationToken.None);

        // Weak password fails on update
        await Assert.ThrowsAsync<Exception>(() => updateHandler.Handle(new UpdateUserCommand
        {
            Id = user1Id,
            Username = "ali",
            FullNameAr = "علي",
            Email = "ali@example.com",
            Password = "weak",
            IsActive = true
        }, CancellationToken.None));

        // Duplicate email fails on update
        await Assert.ThrowsAsync<Exception>(() => updateHandler.Handle(new UpdateUserCommand
        {
            Id = user1Id,
            Username = "ali",
            FullNameAr = "علي",
            Email = "omar@example.com",
            IsActive = true
        }, CancellationToken.None));

        Assert.True(user2Id > user1Id);
    }

    [Fact]
    public async Task AuditLog_RecordsSystemSettingChanges_AndSkipsUserPreferences()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.SetCurrentUser("admin");
        context.SystemSettings.Add(new SystemSetting
        {
            Key = "EnableAuditLog",
            Value = "true",
            Group = "Security"
        });
        await context.SaveChangesAsync();

        var settingsHandler = new UpdateSystemSettingsCommandHandler(context);
        await settingsHandler.Handle(new UpdateSystemSettingsCommand
        {
            Settings = new Dictionary<string, string> { { "CompanyNameAr", "شركة النخبة" } }
        }, CancellationToken.None);

        var dockHandler = new UpdateMyDockOrderCommandHandler(context);
        await dockHandler.Handle(new UpdateMyDockOrderCommand
        {
            UserId = 1,
            DockAppsOrder = new List<string> { "Sales", "Settings" }
        }, CancellationToken.None);

        var logs = await context.AuditLogs.ToListAsync();
        Assert.Contains(logs, l => l.EntityType == "SystemSetting" && l.EntityId == "CompanyNameAr");
        Assert.DoesNotContain(logs, l => l.EntityId == "Dock_Apps_Order_User_1");
    }

    [Fact]
    public async Task UserDockOrder_CustomizesPerUser_AndResetsToGlobalDefault()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.AppUsers.Add(new AppUser
        {
            Id = 10,
            Username = "cashier",
            FullNameAr = "كاشير",
            Email = "cashier@example.com",
            PasswordHash = "hash",
            IsActive = true
        });
        context.SystemSettings.Add(new SystemSetting
        {
            Key = "Dock_Apps_Order",
            Value = "Sales,Accounting,Settings",
            Group = "UI"
        });
        await context.SaveChangesAsync();

        var dockHandler = new UpdateMyDockOrderCommandHandler(context);
        var profileHandler = new GetMyProfileQueryHandler(context);

        await dockHandler.Handle(new UpdateMyDockOrderCommand
        {
            UserId = 10,
            DockAppsOrder = new List<string> { "Inventory", "Sales" }
        }, CancellationToken.None);

        var customProfile = await profileHandler.Handle(new GetMyProfileQuery { UserId = 10 }, CancellationToken.None);
        Assert.NotNull(customProfile);
        Assert.True(customProfile!.HasCustomDockOrder);
        Assert.Equal(new[] { "Inventory", "Sales" }, customProfile.DockAppsOrder);

        // Reset to global default
        await dockHandler.Handle(new UpdateMyDockOrderCommand { UserId = 10, DockAppsOrder = null }, CancellationToken.None);

        var resetProfile = await profileHandler.Handle(new GetMyProfileQuery { UserId = 10 }, CancellationToken.None);
        Assert.False(resetProfile!.HasCustomDockOrder);
        Assert.Equal(new[] { "Sales", "Accounting", "Settings" }, resetProfile.DockAppsOrder);
    }

    [Fact]
    public async Task BranchRls_RestrictsBranchesWhenAssigned_AndUnrestrictedWhenEmpty()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.AppUsers.Add(new AppUser
        {
            Id = 20,
            Username = "branch_user",
            FullNameAr = "مستخدم فرع",
            Email = "branch@example.com",
            PasswordHash = "hash",
            IsActive = true
        });
        context.Branches.AddRange(
            new Branch { Id = 1, Code = "BR-1", NameAr = "فرع طرابلس", IsActive = true, RevenueAccountId = 109, CostOfGoodsAccountId = 103, InventoryAccountId = 101 },
            new Branch { Id = 2, Code = "BR-2", NameAr = "فرع بنغازي", IsActive = true, RevenueAccountId = 109, CostOfGoodsAccountId = 103, InventoryAccountId = 101 }
        );
        await context.SaveChangesAsync();

        var queryHandler = new GetBranchesQueryHandler(context);

        // No branches assigned -> sees all active branches
        var unrestricted = await queryHandler.Handle(new GetBranchesQuery { OnlyActive = true, UserId = 20 }, CancellationToken.None);
        Assert.Equal(2, unrestricted.Count);

        // Assign Branch 2 via UpdateUserPermissionsCommand
        var permHandler = new UpdateUserPermissionsCommandHandler(context);
        await permHandler.Handle(new UpdateUserPermissionsCommand
        {
            UserId = "20",
            BranchIds = new List<int> { 2 }
        }, CancellationToken.None);

        var restricted = await queryHandler.Handle(new GetBranchesQuery { OnlyActive = true, UserId = 20 }, CancellationToken.None);
        Assert.Single(restricted);
        Assert.Equal(2, restricted[0].Id);

        var perms = await new GetUserPermissionsQueryHandler(context).Handle(new GetUserPermissionsQuery { UserId = "20" }, CancellationToken.None);
        Assert.Equal(new[] { 2 }, perms.BranchIds);
    }

    [Fact]
    public async Task BranchRls_RestrictsPosConfigsAndSessionsByAssignedBranch()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.AppUsers.Add(new AppUser
        {
            Id = 30,
            Username = "pos_branch_user",
            FullNameAr = "مستخدم نقاط بيع",
            Email = "posbranch@example.com",
            PasswordHash = "hash",
            IsActive = true
        });
        context.Branches.AddRange(
            new Branch { Id = 1, Code = "BR-1", NameAr = "فرع 1", IsActive = true, RevenueAccountId = 109, CostOfGoodsAccountId = 103, InventoryAccountId = 101 },
            new Branch { Id = 2, Code = "BR-2", NameAr = "فرع 2", IsActive = true, RevenueAccountId = 109, CostOfGoodsAccountId = 103, InventoryAccountId = 101 }
        );
        context.PriceLists.Add(new Domain.Inventory.Entities.PriceList { Id = 1, Code = "PL-1", NameAr = "الافتراضي", IsActive = true });
        context.PaymentMethods.Add(new Domain.POS.Entities.PaymentMethod { Id = 1, Code = "CASH", NameAr = "نقد", Type = PaymentMethodType.Cash, IsActive = true });
        context.PosConfigs.AddRange(
            new Domain.POS.Entities.PosConfig { Id = 1, Code = "POS-1", NameAr = "كاشير 1", BranchId = 1, DefaultWarehouseId = 1, DefaultPriceListId = 1, CashPaymentMethodId = 1, IsActive = true },
            new Domain.POS.Entities.PosConfig { Id = 2, Code = "POS-2", NameAr = "كاشير 2", BranchId = 2, DefaultWarehouseId = 2, DefaultPriceListId = 1, CashPaymentMethodId = 1, IsActive = true }
        );
        context.PosSessions.AddRange(
            new Domain.POS.Entities.PosSession { Id = 1, SessionNumber = "S-1", PosConfigId = 1, OpenedByUserId = 30, OpenedAt = DateTime.UtcNow },
            new Domain.POS.Entities.PosSession { Id = 2, SessionNumber = "S-2", PosConfigId = 2, OpenedByUserId = 30, OpenedAt = DateTime.UtcNow }
        );
        context.UserBranches.Add(new UserBranch { UserId = 30, BranchId = 2 });
        await context.SaveChangesAsync();

        var configs = await new GetAllPosConfigsQueryHandler(context).Handle(new GetAllPosConfigsQuery { OnlyActive = true, UserId = 30 }, CancellationToken.None);
        Assert.Single(configs);
        Assert.Equal(2, configs[0].Id);

        var sessions = await new GetPosSessionsQueryHandler(context).Handle(new GetPosSessionsQuery { UserId = 30 }, CancellationToken.None);
        Assert.Single(sessions);
        Assert.Equal(2, sessions[0].Id);
    }
}
