using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FlowFinance.Api.Data;

public sealed class SqlServerFinanceDbContext(DbContextOptions<SqlServerFinanceDbContext> options)
    : FlowFinanceDbContext(options) { }

public sealed class SqlServerDesignFactory : IDesignTimeDbContextFactory<SqlServerFinanceDbContext>
{
    public SqlServerFinanceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqlServerFinanceDbContext>()
            .UseSqlServer("Server=design-time.invalid;Database=DesignOnly;Integrated Security=True")
            .Options;
        return new SqlServerFinanceDbContext(options);
    }
}