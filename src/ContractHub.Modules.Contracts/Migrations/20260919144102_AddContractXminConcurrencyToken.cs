using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContractHub.Modules.Contracts.Migrations
{
    /// <inheritdoc />
    public partial class AddContractXminConcurrencyToken : Migration
    {
        // xmin is a built-in Postgres system column present on every table already —
        // there's nothing to add/drop. This migration exists only so EF Core's model
        // snapshot records the new shadow property (Contract now has a concurrency
        // token); without it, MigrateAsync refuses to run ("pending model changes").
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
