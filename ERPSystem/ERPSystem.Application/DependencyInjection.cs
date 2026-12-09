using ERPSystem.Application.Common.Behaviors;
using ERPSystem.Application.Identity.Auth.Services;
using ERPSystem.Application.Inventory.Items.Commands;
using ERPSystem.Application.Inventory.ItemCategories.Commands;
using ERPSystem.Application.Accounting.Accounts.Commands;
using ERPSystem.Application.Accounting.CostCenters.Commands;
using ERPSystem.Application.Accounting.Customers.Commands;
using ERPSystem.Application.Accounting.Vendors.Commands;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.JournalEntries.Services;
using ERPSystem.Application.Accounting.FiscalYears.Commands;
using ERPSystem.Application.HR.Employees.Commands;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ERPSystem.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Reflection;

namespace ERPSystem.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssembly(assembly);
        services.TryAddScoped<ICurrentUserService, DefaultCurrentUserService>();
        
        // Register Auth Services
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // Register Excel Parsers and Import Services
        services.AddScoped<ItemsExcelParser>();
        services.AddScoped<ItemsExcelImportService>();
        services.AddScoped<ItemCategoriesExcelParser>();
        services.AddScoped<ItemCategoriesExcelImportService>();
        services.AddScoped<AccountsExcelParser>();
        services.AddScoped<AccountsExcelImportService>();
        services.AddScoped<CostCentersExcelParser>();
        services.AddScoped<CostCentersExcelImportService>();
        services.AddScoped<CustomersExcelParser>();
        services.AddScoped<CustomersExcelImportService>();
        services.AddScoped<VendorsExcelParser>();
        services.AddScoped<VendorsExcelImportService>();
        services.AddScoped<JournalEntriesExcelParser>();
        services.AddScoped<JournalEntriesExcelImportService>();
        services.AddScoped<StreamingJournalEntriesExcelImporter>();
        services.AddScoped<OpeningBalancesExcelParser>();
        services.AddScoped<EmployeesExcelParser>();
        services.AddScoped<EmployeesExcelImportService>();
        services.AddScoped<ERPSystem.Application.Inventory.PriceLists.Commands.PriceListComponentsExcelParser>();
        services.AddScoped<ERPSystem.Application.Inventory.PriceLists.Commands.PriceListComponentsExcelImportService>();

        return services;
    }
}
