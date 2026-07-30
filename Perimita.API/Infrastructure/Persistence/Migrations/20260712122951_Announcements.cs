using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Perimita.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Announcements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Announcements_EstateId",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "Content",
                table: "Announcements");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "Announcements",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "Body",
                table: "Announcements",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "Announcements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsUrgent",
                table: "Announcements",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "PostedById",
                table: "Announcements",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_EstateId_CreatedAt",
                table: "Announcements",
                columns: new[] { "EstateId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_PostedById",
                table: "Announcements",
                column: "PostedById");

            migrationBuilder.AddForeignKey(
                name: "FK_Announcements_Users_PostedById",
                table: "Announcements",
                column: "PostedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Announcements_Users_PostedById",
                table: "Announcements");

            migrationBuilder.DropIndex(
                name: "IX_Announcements_EstateId_CreatedAt",
                table: "Announcements");

            migrationBuilder.DropIndex(
                name: "IX_Announcements_PostedById",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "Body",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "IsUrgent",
                table: "Announcements");

            migrationBuilder.DropColumn(
                name: "PostedById",
                table: "Announcements");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "Announcements",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150);

            migrationBuilder.AddColumn<string>(
                name: "Content",
                table: "Announcements",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_EstateId",
                table: "Announcements",
                column: "EstateId");
        }
    }
}
