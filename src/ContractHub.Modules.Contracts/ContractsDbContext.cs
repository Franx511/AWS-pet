using Microsoft.EntityFrameworkCore;

namespace ContractHub.Modules.Contracts;

internal sealed class ContractsDbContext : DbContext
{
    public ContractsDbContext(DbContextOptions<ContractsDbContext> options) : base(options)
    {
    }

    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<ContractDocument> ContractDocuments => Set<ContractDocument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Contract>(entity =>
        {
            entity.HasKey(c => c.Id);
            // Get-only properties EF never sees another way to configure (no setter, no
            // constructor binding since a parameterless ctor also exists) are silently
            // dropped from the model unless named here explicitly — no error, no warning,
            // the column just never gets created. TenantId/CreatedAtUtc hit exactly this.
            entity.Property(c => c.TenantId);
            entity.Property(c => c.CreatedAtUtc);
            entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(32);
            // Week 4: optimistic concurrency via Postgres' built-in xmin system column —
            // no extra column/migration needed, EF just needs to know it exists. EF adds
            // "WHERE xmin = @p" to every UPDATE; 0 rows affected (someone else wrote first)
            // throws DbUpdateConcurrencyException instead of silently overwriting (the
            // lost-update bug from the Week 4 repro).
            entity.Property<uint>("xmin").HasColumnType("xid").IsRowVersion();
            entity.HasMany(c => c.Documents)
                .WithOne()
                .HasForeignKey(d => d.ContractId)
                .OnDelete(DeleteBehavior.Cascade);
            // Documents has no public setter — EF must go through the backing field,
            // not a property, to materialize it.
            entity.Navigation(c => c.Documents).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ContractDocument>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.UploadedAtUtc);
            entity.Property(d => d.FileName).HasMaxLength(256);
        });
    }
}
