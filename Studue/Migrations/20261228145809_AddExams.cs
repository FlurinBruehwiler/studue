using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudueSharp.Migrations
{
    /// <inheritdoc />
    public partial class AddExams : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignements_Students_CreatedById",
                table: "Assignements");

            migrationBuilder.DropForeignKey(
                name: "FK_Assignements_Students_UpdatedById",
                table: "Assignements");

            migrationBuilder.DropIndex(
                name: "IX_Assignements_ModuleInstanceId",
                table: "Assignements");

            migrationBuilder.AlterColumn<int>(
                name: "UpdatedById",
                table: "Assignements",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AlterColumn<int>(
                name: "CreatedById",
                table: "Assignements",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddColumn<int>(
                name: "ExamDay",
                table: "Assignements",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExamEnd",
                table: "Assignements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExamGroups",
                table: "Assignements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExamInfo",
                table: "Assignements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExamKind",
                table: "Assignements",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignements_ModuleInstanceId_ExamKind_ExamDay",
                table: "Assignements",
                columns: new[] { "ModuleInstanceId", "ExamKind", "ExamDay" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Assignements_Students_CreatedById",
                table: "Assignements",
                column: "CreatedById",
                principalTable: "Students",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignements_Students_UpdatedById",
                table: "Assignements",
                column: "UpdatedById",
                principalTable: "Students",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignements_Students_CreatedById",
                table: "Assignements");

            migrationBuilder.DropForeignKey(
                name: "FK_Assignements_Students_UpdatedById",
                table: "Assignements");

            migrationBuilder.DropIndex(
                name: "IX_Assignements_ModuleInstanceId_ExamKind_ExamDay",
                table: "Assignements");

            migrationBuilder.DropColumn(
                name: "ExamDay",
                table: "Assignements");

            migrationBuilder.DropColumn(
                name: "ExamEnd",
                table: "Assignements");

            migrationBuilder.DropColumn(
                name: "ExamGroups",
                table: "Assignements");

            migrationBuilder.DropColumn(
                name: "ExamInfo",
                table: "Assignements");

            migrationBuilder.DropColumn(
                name: "ExamKind",
                table: "Assignements");

            migrationBuilder.AlterColumn<int>(
                name: "UpdatedById",
                table: "Assignements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CreatedById",
                table: "Assignements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignements_ModuleInstanceId",
                table: "Assignements",
                column: "ModuleInstanceId");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignements_Students_CreatedById",
                table: "Assignements",
                column: "CreatedById",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Assignements_Students_UpdatedById",
                table: "Assignements",
                column: "UpdatedById",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
