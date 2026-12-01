using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A1Commerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkStockToProductVariant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_VariantKey",
                table: "StockReceiptItems");

            migrationBuilder.DropIndex(
                name: "IX_ProductStocks_ProductId_VariantKey",
                table: "ProductStocks");

            migrationBuilder.AddColumn<int>(
                name: "ProductVariantId",
                table: "StockReceiptItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductVariantId",
                table: "StockMovements",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductVariantId",
                table: "ProductStocks",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductVariants",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    ValueKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    intConcurrencyId = table.Column<int>(type: "int", nullable: true),
                    CreateAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductVariants", x => x.id);
                    table.ForeignKey(
                        name: "FK_ProductVariants_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductVariantValues",
                columns: table => new
                {
                    ProductVariantId = table.Column<int>(type: "int", nullable: false),
                    ProductAttributeId = table.Column<int>(type: "int", nullable: false),
                    ProductAttributeValueId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductVariantValues", x => new { x.ProductVariantId, x.ProductAttributeId });
                    table.ForeignKey(
                        name: "FK_ProductVariantValues_ProductAttributeValues_ProductAttributeValueId",
                        column: x => x.ProductAttributeValueId,
                        principalTable: "ProductAttributeValues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductVariantValues_ProductAttributes_ProductAttributeId",
                        column: x => x.ProductAttributeId,
                        principalTable: "ProductAttributes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductVariantValues_ProductVariants_ProductVariantId",
                        column: x => x.ProductVariantId,
                        principalTable: "ProductVariants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Variants that already exist as a text key ("8-12" = the ids of the attribute values) become ProductVariants
            // linked to their attributes and values, and the stock, ledger and receipt rows are pointed at them.
            migrationBuilder.Sql(@"
                INSERT INTO [ProductVariants] ([ProductId], [ValueKey], [CreateAt])
                SELECT [ProductId], [VariantKey], SYSUTCDATETIME() FROM (
                    SELECT [ProductId], [VariantKey] FROM [ProductStocks]
                    UNION SELECT [ProductId], [VariantKey] FROM [StockMovements]
                    UNION SELECT [ProductId], [VariantKey] FROM [StockReceiptItems]
                ) k WHERE [VariantKey] IS NOT NULL;

                INSERT INTO [ProductVariantValues] ([ProductVariantId], [ProductAttributeId], [ProductAttributeValueId])
                SELECT v.[id], pav.[ProductAttributeId], pav.[id]
                FROM [ProductVariants] v
                CROSS APPLY STRING_SPLIT(v.[ValueKey], '-') s
                JOIN [ProductAttributeValues] pav ON pav.[id] = TRY_CAST(s.[value] AS int);

                UPDATE t SET t.[ProductVariantId] = v.[id] FROM [ProductStocks] t
                    JOIN [ProductVariants] v ON v.[ProductId] = t.[ProductId] AND v.[ValueKey] = t.[VariantKey];
                UPDATE t SET t.[ProductVariantId] = v.[id] FROM [StockMovements] t
                    JOIN [ProductVariants] v ON v.[ProductId] = t.[ProductId] AND v.[ValueKey] = t.[VariantKey];
                UPDATE t SET t.[ProductVariantId] = v.[id] FROM [StockReceiptItems] t
                    JOIN [ProductVariants] v ON v.[ProductId] = t.[ProductId] AND v.[ValueKey] = t.[VariantKey];
            ");

            migrationBuilder.CreateIndex(
                name: "IX_StockReceiptItems_ProductVariantId",
                table: "StockReceiptItems",
                column: "ProductVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductVariantId",
                table: "StockReceiptItems",
                columns: new[] { "StockReceiptId", "ProductId", "ProductVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductVariantId",
                table: "StockMovements",
                column: "ProductVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductStocks_ProductId_ProductVariantId",
                table: "ProductStocks",
                columns: new[] { "ProductId", "ProductVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductStocks_ProductVariantId",
                table: "ProductStocks",
                column: "ProductVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_ProductId_ValueKey",
                table: "ProductVariants",
                columns: new[] { "ProductId", "ValueKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariantValues_ProductAttributeId",
                table: "ProductVariantValues",
                column: "ProductAttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariantValues_ProductAttributeValueId",
                table: "ProductVariantValues",
                column: "ProductAttributeValueId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductStocks_ProductVariants_ProductVariantId",
                table: "ProductStocks",
                column: "ProductVariantId",
                principalTable: "ProductVariants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_ProductVariants_ProductVariantId",
                table: "StockMovements",
                column: "ProductVariantId",
                principalTable: "ProductVariants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockReceiptItems_ProductVariants_ProductVariantId",
                table: "StockReceiptItems",
                column: "ProductVariantId",
                principalTable: "ProductVariants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropColumn(
                name: "VariantKey",
                table: "StockReceiptItems");

            migrationBuilder.DropColumn(
                name: "VariantKey",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "VariantKey",
                table: "ProductStocks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductStocks_ProductVariants_ProductVariantId",
                table: "ProductStocks");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_ProductVariants_ProductVariantId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockReceiptItems_ProductVariants_ProductVariantId",
                table: "StockReceiptItems");

            migrationBuilder.DropTable(
                name: "ProductVariantValues");

            migrationBuilder.DropTable(
                name: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_StockReceiptItems_ProductVariantId",
                table: "StockReceiptItems");

            migrationBuilder.DropIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductVariantId",
                table: "StockReceiptItems");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ProductVariantId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ProductStocks_ProductId_ProductVariantId",
                table: "ProductStocks");

            migrationBuilder.DropIndex(
                name: "IX_ProductStocks_ProductVariantId",
                table: "ProductStocks");

            migrationBuilder.DropColumn(
                name: "ProductVariantId",
                table: "StockReceiptItems");

            migrationBuilder.DropColumn(
                name: "ProductVariantId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ProductVariantId",
                table: "ProductStocks");

            migrationBuilder.AddColumn<string>(
                name: "VariantKey",
                table: "StockReceiptItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VariantKey",
                table: "StockMovements",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VariantKey",
                table: "ProductStocks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_VariantKey",
                table: "StockReceiptItems",
                columns: new[] { "StockReceiptId", "ProductId", "VariantKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductStocks_ProductId_VariantKey",
                table: "ProductStocks",
                columns: new[] { "ProductId", "VariantKey" },
                unique: true);
        }
    }
}
