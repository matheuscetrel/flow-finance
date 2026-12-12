using System.Text;
using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
#if HOSTED_PACKAGE
if (!builder.Environment.IsProduction() ||
    !string.Equals(builder.Configuration["Database:Provider"], "SqlServer", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("O pacote hospedado requer Production e Database:Provider=SqlServer.");
#endif
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
var jwtKey = builder.Configuration["Jwt:Key"];

if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Configure Jwt:Key com pelo menos 32 bytes.");

var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
{
    var connection = builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Configure ConnectionStrings:Default.");
    builder.Services.AddDbContext<SqlServerFinanceDbContext>(options => options.UseSqlServer(connection));
    builder.Services.AddScoped<FlowFinanceDbContext>(sp => sp.GetRequiredService<SqlServerFinanceDbContext>());
}
else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddDbContext<FlowFinanceDbContext>(options =>
        options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
}
else
{
    throw new InvalidOperationException("Database:Provider deve ser Sqlite ou SqlServer.");
}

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
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                if (!Guid.TryParse(context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
                {
                    context.Fail("Sessão inválida.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<FlowFinanceDbContext>();
                if (!await db.Users.AnyAsync(x => x.Id == userId && x.Active && !x.MustChangePassword,
                    context.HttpContext.RequestAborted))
                    context.Fail("Sessão não autorizada.");
            }
        };
    });
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("Authentication", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 15,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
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
    var shouldSeedFinancialData = app.Environment.IsDevelopment() ||
        builder.Configuration.GetValue<bool>("FinancialSeed:Enabled");

    if (!await db.Users.AnyAsync())
    {
        if (!app.Environment.IsDevelopment() && !builder.Configuration.GetValue<bool>("BootstrapAdmin:Enabled"))
            throw new InvalidOperationException("Cadastre um administrador antes de iniciar fora do ambiente Development.");

        var adminEmail = builder.Configuration["BootstrapAdmin:Email"];
        var adminPassword = builder.Configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            throw new InvalidOperationException("Configure BootstrapAdmin:Email e BootstrapAdmin:Password para criar o administrador local.");

        if (!app.Environment.IsDevelopment() &&
            (adminPassword.Length < 16 || Encoding.UTF8.GetByteCount(adminPassword) > 72 ||
             !System.Net.Mail.MailAddress.TryCreate(adminEmail, out var address) ||
             address.Address != adminEmail.Trim()))
            throw new InvalidOperationException("Configure um e-mail válido e uma senha de 16 caracteres ou mais, até 72 bytes.");

        db.Users.Add(new AppUser
        {
            Name = builder.Configuration["BootstrapAdmin:Name"] ?? "Administrador",
            Email = adminEmail.Trim().ToLowerInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
            Role = "Admin"
        });
        await db.SaveChangesAsync();
    }

    if (shouldSeedFinancialData)
    {
        var seedCompanies = new[]
        {
            new Company { Name = "MB FLOW DIGITAL", TradeName = "MB FLOW", Active = true },
            new Company { Name = "BROTHERS DIGITAL", TradeName = "Brothers Digital", Active = true },
            new Company { Name = "MB TECH INNOVATION LTDA", TradeName = "MB TECH", Active = true }
        };
        foreach (var seedCompany in seedCompanies)
        {
            if (!await db.Companies.AnyAsync(x => x.Name == seedCompany.Name))
                db.Companies.Add(seedCompany);
        }
        await db.SaveChangesAsync();
    }

    if (shouldSeedFinancialData)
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

    if (shouldSeedFinancialData)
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

app.UseDefaultFiles();
app.UseStaticFiles();
if (app.Environment.IsDevelopment())
    app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
app.Run();
