using ERPSystem.Application.Identity.Auth.Services;
using ERPSystem.Application.Inventory.Items.Commands;
using ERPSystem.Application.Inventory.ItemCategories.Commands;
using ERPSystem.Application.Accounting.Accounts.Commands;
using ERPSystem.Application.HR.Employees.Commands;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace ERPSystem.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        
        // Register Auth Services
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // Register Excel Parsers and Import Services
        services.AddScoped<ItemsExcelParser>();
        services.AddScoped<ItemsExcelImportService>();
        services.AddScoped<ItemCategoriesExcelParser>();
        services.AddScoped<ItemCategoriesExcelImportService>();
        services.AddScoped<AccountsExcelParser>();
        services.AddScoped<AccountsExcelImportService>();
        services.AddScoped<EmployeesExcelParser>();
        services.AddScoped<EmployeesExcelImportService>();
        services.AddScoped<ERPSystem.Application.Inventory.PriceLists.Commands.PriceListComponentsExcelParser>();
        services.AddScoped<ERPSystem.Application.Inventory.PriceLists.Commands.PriceListComponentsExcelImportService>();

        return services;
    }
}
