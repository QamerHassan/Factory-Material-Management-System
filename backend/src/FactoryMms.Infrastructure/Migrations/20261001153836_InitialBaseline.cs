using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Empty baseline migration representing the pre-existing 21 tables created via 01_DATABASE_SCHEMA.sql
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Empty baseline rollback
        }
    }
}
