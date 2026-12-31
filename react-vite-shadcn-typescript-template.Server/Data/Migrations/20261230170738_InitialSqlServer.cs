using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gymbert.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Budget",
                columns: table => new
                {
                    Month = table.Column<string>(type: "varchar(7)", unicode: false, maxLength: 7, nullable: false),
                    Calls = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Budget", x => x.Month);
                    table.CheckConstraint("CK_Budget_Calls", "[Calls] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Generation = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Telegram = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    Link = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    Data = table.Column<string>(type: "varchar(max)", unicode: false, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Jobs",
                columns: table => new
                {
                    Owner = table.Column<string>(type: "varchar(64)", nullable: false),
                    Workout = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Due = table.Column<long>(type: "bigint", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Jobs", x => new { x.Owner, x.Workout });
                    table.CheckConstraint("CK_Jobs_Attempts", "[Attempts] >= 0");
                    table.ForeignKey(
                        name: "FK_Jobs_Users_Owner",
                        column: x => x.Owner,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Due",
                table: "Jobs",
                column: "Due",
                filter: "[Due] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Link",
                table: "Users",
                column: "Link",
                unique: true,
                filter: "[Link] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Telegram",
                table: "Users",
                column: "Telegram",
                unique: true,
                filter: "[Telegram] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Budget");

            migrationBuilder.DropTable(
                name: "Jobs");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
