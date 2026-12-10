using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Final_Project.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLawnServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LawnServices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LawnServices", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "LawnServices",
                columns: new[] { "Id", "Description", "IsActive", "Name", "Price" },
                values: new object[,]
                {
                    { 1, "Mowing of the full lawn, with clippings cleaned off walkways.", true, "Lawn Mowing", 45m },
                    { 2, "Treatment of weeds across the lawn and garden edges.", true, "Weed Control", 65m },
                    { 3, "Fertilizer application to keep the lawn healthy and green.", true, "Fertilization", 60m },
                    { 4, "Clearing snow from driveways and walkways during winter.", true, "Snow Removal (seasonal)", 75m },
                    { 5, "Raking and hauling away fallen leaves in the fall.", true, "Leaf Removal (seasonal)", 80m },
                    { 6, "Core aeration to loosen soil and help roots grow.", true, "Lawn Aeration", 90m },
                    { 7, "Trimming around obstacles and edging along sidewalks and beds.", true, "Lawn Trimming and Edging", 40m }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LawnServices");
        }
    }
}
