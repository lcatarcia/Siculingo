using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Siculingo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReportReporterFeedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReporterAcknowledgedAtUtc",
                table: "UserReports",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [UserReports] SET [ReporterAcknowledgedAtUtc] = SYSDATETIMEOFFSET() WHERE [Status] IN (2, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReporterAcknowledgedAtUtc",
                table: "UserReports");
        }
    }
}
