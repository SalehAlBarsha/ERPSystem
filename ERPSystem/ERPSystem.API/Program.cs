using ERPSystem.Application;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Configure EF Core with SQL Server
builder.Services.AddDbContext<ERPDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
    
builder.Services.AddScoped<IERPDbContext>(provider => provider.GetRequiredService<ERPDbContext>());
builder.Services.AddApplication();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Initialize Database with Seed Data
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ERPDbContext>();
    
    // Ensure new tables/columns exist (incremental schema updates)
    try
    {
        context.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CostCenters')
            BEGIN
                CREATE TABLE CostCenters (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Code NVARCHAR(MAX) NOT NULL,
                    NameAr NVARCHAR(MAX) NOT NULL,
                    NameEn NVARCHAR(MAX) NOT NULL DEFAULT '',
                    ParentId INT NULL,
                    IsActive BIT NOT NULL DEFAULT 1,
                    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
                    CreatedBy NVARCHAR(MAX) NULL,
                    UpdatedAt DATETIME2 NULL,
                    UpdatedBy NVARCHAR(MAX) NULL,
                    CONSTRAINT FK_CostCenters_Parent FOREIGN KEY (ParentId) REFERENCES CostCenters(Id)
                )
            END
            ELSE
            BEGIN
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('CostCenters') AND name = 'CreatedBy')
                BEGIN
                    ALTER TABLE CostCenters ADD CreatedBy NVARCHAR(MAX) NULL
                    ALTER TABLE CostCenters ADD UpdatedBy NVARCHAR(MAX) NULL
                END
            END
        ");
        context.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('JournalEntryLines') AND name = 'CostCenterId')
            BEGIN
                ALTER TABLE JournalEntryLines ADD CostCenterId INT NULL
            END
            
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Safes')
            BEGIN
                CREATE TABLE Safes (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    NameAr NVARCHAR(MAX) NOT NULL,
                    NameEn NVARCHAR(MAX) NOT NULL,
                    IsActive BIT NOT NULL DEFAULT 1,
                    AccountId INT NOT NULL,
                    CreatedBy NVARCHAR(MAX) NULL,
                    CreatedAt DATETIME2 NOT NULL,
                    UpdatedBy NVARCHAR(MAX) NULL,
                    UpdatedAt DATETIME2 NULL,
                    CONSTRAINT FK_Safes_Account FOREIGN KEY (AccountId) REFERENCES Accounts(Id)
                )
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Banks')
            BEGIN
                CREATE TABLE Banks (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    NameAr NVARCHAR(MAX) NOT NULL,
                    NameEn NVARCHAR(MAX) NOT NULL,
                    AccountNumber NVARCHAR(MAX) NOT NULL,
                    IsActive BIT NOT NULL DEFAULT 1,
                    AccountId INT NOT NULL,
                    CreatedBy NVARCHAR(MAX) NULL,
                    CreatedAt DATETIME2 NOT NULL,
                    UpdatedBy NVARCHAR(MAX) NULL,
                    UpdatedAt DATETIME2 NULL,
                    CONSTRAINT FK_Banks_Account FOREIGN KEY (AccountId) REFERENCES Accounts(Id)
                )
            END

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Vouchers') AND name = 'TotalAmount')
            BEGIN
                ALTER TABLE Vouchers ADD TotalAmount DECIMAL(18,2) NOT NULL DEFAULT 0
                ALTER TABLE Vouchers ADD PaymentMethod INT NOT NULL DEFAULT 1
                ALTER TABLE Vouchers ADD SafeId INT NULL
                ALTER TABLE Vouchers ADD BankId INT NULL
                ALTER TABLE Vouchers ADD CheckNumber NVARCHAR(MAX) NULL
                ALTER TABLE Vouchers ADD CheckDate DATETIME2 NULL
                ALTER TABLE Vouchers ADD CheckBankName NVARCHAR(MAX) NULL
                
                ALTER TABLE Vouchers ADD CONSTRAINT FK_Vouchers_Safe FOREIGN KEY (SafeId) REFERENCES Safes(Id)
                ALTER TABLE Vouchers ADD CONSTRAINT FK_Vouchers_Bank FOREIGN KEY (BankId) REFERENCES Banks(Id)
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'VoucherLines')
            BEGIN
                CREATE TABLE VoucherLines (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    VoucherId INT NOT NULL,
                    AccountId INT NOT NULL,
                    CustomerId INT NULL,
                    VendorId INT NULL,
                    CostCenterId INT NULL,
                    Amount DECIMAL(18,2) NOT NULL,
                    Description NVARCHAR(MAX) NOT NULL,
                    CreatedBy NVARCHAR(MAX) NULL,
                    CreatedAt DATETIME2 NOT NULL,
                    UpdatedBy NVARCHAR(MAX) NULL,
                    UpdatedAt DATETIME2 NULL,
                    CONSTRAINT FK_VoucherLines_Vouchers FOREIGN KEY (VoucherId) REFERENCES Vouchers(Id) ON DELETE CASCADE,
                    CONSTRAINT FK_VoucherLines_Accounts FOREIGN KEY (AccountId) REFERENCES Accounts(Id),
                    CONSTRAINT FK_VoucherLines_CostCenters FOREIGN KEY (CostCenterId) REFERENCES CostCenters(Id)
                )
            END

            IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('JournalEntryLines') AND name = 'CustomerId')
            BEGIN
                ALTER TABLE JournalEntryLines ADD CustomerId INT NULL
                ALTER TABLE JournalEntryLines ADD VendorId INT NULL
            END
            
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Customers')
            BEGIN
                CREATE TABLE Customers (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Code NVARCHAR(MAX) NOT NULL,
                    NameAr NVARCHAR(MAX) NOT NULL,
                    NameEn NVARCHAR(MAX) NOT NULL DEFAULT '',
                    Phone NVARCHAR(MAX) NULL,
                    Email NVARCHAR(MAX) NULL,
                    Address NVARCHAR(MAX) NULL,
                    TaxNumber NVARCHAR(MAX) NULL,
                    AccountId INT NULL,
                    IsActive BIT NOT NULL DEFAULT 1,
                    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
                    CreatedBy NVARCHAR(MAX) NULL,
                    UpdatedAt DATETIME2 NULL,
                    UpdatedBy NVARCHAR(MAX) NULL,
                    CONSTRAINT FK_Customers_Accounts FOREIGN KEY (AccountId) REFERENCES Accounts(Id)
                )
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Vendors')
            BEGIN
                CREATE TABLE Vendors (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    Code NVARCHAR(MAX) NOT NULL,
                    NameAr NVARCHAR(MAX) NOT NULL,
                    NameEn NVARCHAR(MAX) NOT NULL DEFAULT '',
                    Phone NVARCHAR(MAX) NULL,
                    Email NVARCHAR(MAX) NULL,
                    Address NVARCHAR(MAX) NULL,
                    TaxNumber NVARCHAR(MAX) NULL,
                    AccountId INT NULL,
                    IsActive BIT NOT NULL DEFAULT 1,
                    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
                    CreatedBy NVARCHAR(MAX) NULL,
                    UpdatedAt DATETIME2 NULL,
                    UpdatedBy NVARCHAR(MAX) NULL,
                    CONSTRAINT FK_Vendors_Accounts FOREIGN KEY (AccountId) REFERENCES Accounts(Id)
                )
            END

            IF NOT EXISTS (SELECT 1 FROM Currencies WHERE Code = 'LYD')
            BEGIN
                UPDATE Currencies SET IsBaseCurrency = 0
                INSERT INTO Currencies (Code, NameAr, NameEn, ExchangeRate, IsBaseCurrency, IsActive, CreatedAt)
                VALUES ('LYD', N'دينار ليبي', 'Libyan Dinar', 1.0, 1, 1, GETUTCDATE())
            END
            ELSE
            BEGIN
                UPDATE Currencies SET IsBaseCurrency = 0 WHERE Code != 'LYD'
                UPDATE Currencies SET IsBaseCurrency = 1 WHERE Code = 'LYD'
            END
        ");
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Failed to execute schema update SQL");
    }
    
    DbInitializer.Initialize(context);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowBlazorClient");

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
