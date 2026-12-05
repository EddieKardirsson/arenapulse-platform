using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Data;

public class ArenaPulseDbContext(DbContextOptions<ArenaPulseDbContext> options) : DbContext(options)
{
}