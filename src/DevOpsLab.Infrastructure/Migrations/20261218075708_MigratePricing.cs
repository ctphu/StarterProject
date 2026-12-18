using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DevOpsLab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MigratePricing : Migration
    {
        /// <inheritdoc />
         protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Migrate phase: fill the new column for every existing row.
            // Idempotent: only rows that still have no ListPrice are touched.
            migrationBuilder.Sql("UPDATE Products SET ListPrice = Price WHERE ListPrice IS NULL;");
        }

        /// <inheritdoc />
         protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: ListPrice stays filled, and the previous version ignores it.
        }
    }
}
