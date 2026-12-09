using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Siculingo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudyReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudyReminders",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Midday = table.Column<bool>(type: "bit", nullable: false),
                    Evening = table.Column<bool>(type: "bit", nullable: false),
                    Streak = table.Column<bool>(type: "bit", nullable: false),
                    Practice = table.Column<bool>(type: "bit", nullable: false),
                    Endpoint = table.Column<string>(type: "varchar(2048)", unicode: false, maxLength: 2048, nullable: true),
                    EndpointHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    PublicKey = table.Column<string>(type: "varchar(87)", unicode: false, maxLength: 87, nullable: true),
                    AuthSecret = table.Column<string>(type: "varchar(22)", unicode: false, maxLength: 22, nullable: true),
                    SecurityStamp = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: true),
                    LastAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PreviousAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastAttemptKind = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyReminders", x => x.UserId);
                    table.CheckConstraint("CK_StudyReminders_Preferences", "([Midday] = 1 OR [Evening] = 1) AND ([Streak] = 1 OR [Practice] = 1)");
                    table.ForeignKey(
                        name: "FK_StudyReminders_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudyReminders_EndpointHash",
                table: "StudyReminders",
                column: "EndpointHash",
                unique: true,
                filter: "[EndpointHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudyReminders_LastAttemptUtc",
                table: "StudyReminders",
                column: "LastAttemptUtc",
                filter: "[EndpointHash] IS NOT NULL AND [Enabled] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudyReminders");
        }
    }
}
