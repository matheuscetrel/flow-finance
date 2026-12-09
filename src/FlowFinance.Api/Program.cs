using System.Text;
using System.Globalization;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
var jwtKey = builder.Configuration["Jwt:Key"];

if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Configure Jwt:Key com pelo menos 32 bytes.");

builder.Services.AddDbContext<FlowFinanceDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddScoped<IContractsService, ContractsService>();
builder.Services.AddScoped<IFinancialConfigurationService, FinancialConfigurationService>();
builder.Services.AddScoped<IFinancialCyclesService, FinancialCyclesService>();
builder.Services.AddScoped<ICashFlowService, CashFlowService>();
builder.Services.AddScoped<ICompanyCashPolicyService, CompanyCashPolicyService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(
                "http://localhost:5173",
                "http://127.0.0.1:5173",
                "http://localhost:4173",
                "http://127.0.0.1:4173")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FlowFinanceDbContext>();
    db.Database.Migrate();

    if (!await db.Users.AnyAsync())
    {
        if (!app.Environment.IsDevelopment())
            throw new InvalidOperationException("Cadastre um administrador antes de iniciar fora do ambiente Development.");

        var adminEmail = builder.Configuration["BootstrapAdmin:Email"];
        var adminPassword = builder.Configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            throw new InvalidOperationException("Configure BootstrapAdmin:Email e BootstrapAdmin:Password para criar o administrador local.");

        db.Users.Add(new AppUser
        {
            Name = builder.Configuration["BootstrapAdmin:Name"] ?? "Administrador",
            Email = adminEmail.Trim().ToLowerInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
            Role = "Admin"
        });
        await db.SaveChangesAsync();
    }

    if (app.Environment.IsDevelopment() && !await db.Companies.AnyAsync())
    {
        db.Companies.AddRange(
            new Company { Name = "MB FLOW DIGITAL", TradeName = "MB FLOW", Active = true },
            new Company { Name = "BROTHERS DIGITAL", TradeName = "Brothers Digital", Active = true },
            new Company { Name = "MB TECH INNOVATION LTDA", TradeName = "MB TECH", Active = true });
        await db.SaveChangesAsync();
    }

    if (app.Environment.IsDevelopment())
    {
        var effectiveFrom = DateOnly.FromDateTime(DateTime.Today);
        var professionals = new[]
        {
            new Professional
            {
                Name = "Wendell Barros",
                ContractType = "PJ",
                ClosingDay = 31,
                PaymentDeadlineType = "FixedDay",
                PaymentDay = 18,
                PaymentMonthOffset = 1,
                Active = true,
                CompensationRules =
                [
                    new ProfessionalCompensationRule
                    {
                        Name = "Remuneração mensal",
                        Type = "MonthlyFixed",
                        Amount = 800m,
                        MonthlyHours = 80m,
                        EffectiveFrom = effectiveFrom
                    },
                    new ProfessionalCompensationRule
                    {
                        Name = "Auxílio home office",
                        Type = "Benefit",
                        Amount = 100m,
                        EffectiveFrom = effectiveFrom
                    }
                ]
            },
            new Professional
            {
                Name = "Layon Sales",
                ContractType = "Estágio",
                ClosingDay = 31,
                PaymentDeadlineType = "FifthBusinessDay",
                PaymentMonthOffset = 1,
                Active = true,
                CompensationRules =
                [
                    new ProfessionalCompensationRule
                    {
                        Name = "Bolsa estágio",
                        Type = "MonthlyFixed",
                        Amount = 800m,
                        EffectiveFrom = effectiveFrom
                    }
                ]
            },
            new Professional
            {
                Name = "Junior",
                ContractType = "Estágio",
                ClosingDay = 31,
                PaymentDeadlineType = "None",
                PaymentMonthOffset = 0,
                Notes = "Defina a taxa das horas extras antes de lançar adicionais por hora.",
                Active = true,
                CompensationRules =
                [
                    new ProfessionalCompensationRule
                    {
                        Name = "Bolsa estágio",
                        Type = "MonthlyFixed",
                        Amount = 900m,
                        EffectiveFrom = effectiveFrom
                    }
                ]
            }
        };

        foreach (var professional in professionals)
        {
            if (!await db.Professionals.AnyAsync(x => x.Name == professional.Name))
                db.Professionals.Add(professional);
        }

        await db.SaveChangesAsync();
    }

    if (app.Environment.IsDevelopment())
    {
        var transitionSetting = builder.Configuration["FinancialSeed:PerformaitTransitionCompetence"];
        if (!DateOnly.TryParseExact(
                transitionSetting,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var performaitTransition) ||
            performaitTransition.Day != 1)
        {
            throw new InvalidOperationException(
                "Configure FinancialSeed:PerformaitTransitionCompetence no formato AAAA-MM-01.");
        }

        await DevelopmentFinancialSeed.SeedAsync(db, performaitTransition, CancellationToken.None);
    }
}

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
