using Microsoft.Data.SqlClient;

namespace Recharge.Api.Data;

public sealed class SqlConnectionFactory(IConfiguration configuration)
{
    public SqlConnection Create()
    {
        var value = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
        return new SqlConnection(value);
    }
}
