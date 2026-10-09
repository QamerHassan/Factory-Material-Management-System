using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhaseB1_WastageTransactionType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE inventory_transactions DROP CONSTRAINT IF EXISTS chk_transaction_type;");
            migrationBuilder.Sql("ALTER TABLE inventory_transactions ADD CONSTRAINT chk_transaction_type CHECK (transaction_type IN ('IN', 'OUT', 'ADJUSTMENT', 'WASTAGE'));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE inventory_transactions DROP CONSTRAINT IF EXISTS chk_transaction_type;");
            migrationBuilder.Sql("ALTER TABLE inventory_transactions ADD CONSTRAINT chk_transaction_type CHECK (transaction_type IN ('IN', 'OUT', 'ADJUSTMENT'));");
        }
    }
}
