using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Perimita.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixVisitorInvitedByFk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Visitors_Users_InvitedByUserId",
                table: "Visitors");

            migrationBuilder.DropIndex(
                name: "IX_Visitors_InvitedByUserId",
                table: "Visitors");

            migrationBuilder.DropColumn(
                name: "InvitedByUserId",
                table: "Visitors");

            migrationBuilder.CreateIndex(
                name: "IX_Visitors_InvitedBy",
                table: "Visitors",
                column: "InvitedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_Visitors_Users_InvitedBy",
                table: "Visitors",
                column: "InvitedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Visitors_Users_InvitedBy",
                table: "Visitors");

            migrationBuilder.DropIndex(
                name: "IX_Visitors_InvitedBy",
                table: "Visitors");

            migrationBuilder.AddColumn<Guid>(
                name: "InvitedByUserId",
                table: "Visitors",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Visitors_InvitedByUserId",
                table: "Visitors",
                column: "InvitedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Visitors_Users_InvitedByUserId",
                table: "Visitors",
                column: "InvitedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
