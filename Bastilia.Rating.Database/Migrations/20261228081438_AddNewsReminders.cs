using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bastilia.Rating.Database.Migrations;

/// <inheritdoc />
public partial class _20261228081438_AddNewsReminders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "LastNewsReminderDate",
            table: "BastiliaProjects",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "NewsRemindersSent",
            table: "BastiliaProjects",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastNewsReminderDate",
            table: "BastiliaProjects");

        migrationBuilder.DropColumn(
            name: "NewsRemindersSent",
            table: "BastiliaProjects");
    }
}
