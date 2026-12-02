using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A1Commerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StoreSettings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false),
                    StoreName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tagline = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    StoreUrl = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    StoreEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DateFormat = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TimeFormat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CompanyAddress = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CompanyCity = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CompanyRegion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CompanyCountry = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CompanyPostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CompanyPhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LowStockThreshold = table.Column<int>(type: "int", nullable: false),
                    CashOnDeliveryEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CashEnabled = table.Column<bool>(type: "bit", nullable: false),
                    BankTransferEnabled = table.Column<bool>(type: "bit", nullable: false),
                    GCashEnabled = table.Column<bool>(type: "bit", nullable: false),
                    MayaEnabled = table.Column<bool>(type: "bit", nullable: false),
                    OtherEnabled = table.Column<bool>(type: "bit", nullable: false),
                    intConcurrencyId = table.Column<int>(type: "int", nullable: true),
                    CreateAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreSettings", x => x.id);
                    table.CheckConstraint("CK_StoreSettings_LowStock", "[LowStockThreshold] >= 0 AND [LowStockThreshold] <= 1000");
                    table.CheckConstraint("CK_StoreSettings_SingleRow", "[id] = 1");
                });

            migrationBuilder.InsertData(
                table: "StoreSettings",
                columns: new[] { "id", "BankTransferEnabled", "CashEnabled", "CashOnDeliveryEnabled", "CompanyAddress", "CompanyCity", "CompanyCountry", "CompanyName", "CompanyPhone", "CompanyPostalCode", "CompanyRegion", "CreateAt", "CurrencyCode", "DateFormat", "GCashEnabled", "LowStockThreshold", "MayaEnabled", "ModifiedAt", "OtherEnabled", "StoreEmail", "StoreName", "StoreUrl", "Tagline", "TimeFormat", "TimeZone", "intConcurrencyId" },
                values: new object[] { 1, true, true, true, null, null, null, null, null, null, null, new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Utc), "USD", "d MMM yyyy", true, 5, true, new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Utc), true, null, "A1Commerce", null, null, "12h", "Asia/Manila", 0 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StoreSettings");
        }
    }
}
