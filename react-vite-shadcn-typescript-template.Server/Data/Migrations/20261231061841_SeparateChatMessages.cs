using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gymbert.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeparateChatMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChatMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Owner = table.Column<string>(type: "varchar(64)", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    Data = table.Column<string>(type: "varchar(max)", unicode: false, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatMessages_Users_Owner",
                        column: x => x.Owner,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_Owner_Sequence",
                table: "ChatMessages",
                columns: new[] { "Owner", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Older application versions cannot read separate message rows.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [ChatMessages]) THROW 50006, 'Cannot downgrade while encrypted chat messages exist.', 1;");
            migrationBuilder.DropTable(
                name: "ChatMessages");
        }
    }
}
