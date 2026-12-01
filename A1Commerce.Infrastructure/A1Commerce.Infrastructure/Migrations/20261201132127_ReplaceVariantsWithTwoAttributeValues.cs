using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A1Commerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceVariantsWithTwoAttributeValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockReceiptItems_ProductVariants_ProductAttributesId",
                table: "StockReceiptItems");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_ProductVariants_ProductAttributesId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductStocks_ProductVariants_ProductAttributesId",
                table: "ProductStocks");

            migrationBuilder.DropIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductAttributesId",
                table: "StockReceiptItems");

            migrationBuilder.DropIndex(
                name: "IX_ProductStocks_ProductId_ProductAttributesId",
                table: "ProductStocks");

            migrationBuilder.DropIndex(
                name: "IX_StockReceiptItems_ProductAttributesId",
                table: "StockReceiptItems");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_ProductAttributesId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ProductStocks_ProductAttributesId",
                table: "ProductStocks");

            migrationBuilder.AddColumn<int>(
                name: "ProductAttributeId",
                table: "StockReceiptItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductAttributeValueId",
                table: "StockReceiptItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductAttributeId",
                table: "StockMovements",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductAttributeValueId",
                table: "StockMovements",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductAttributeId",
                table: "ProductStocks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductAttributeValueId",
                table: "ProductStocks",
                type: "int",
                nullable: true);

            // The variants made so far become two links on each row: the variant's value of the product's first option
            // (lowest display order) goes to ProductAttributeId, its value of the second option to ProductAttributeValueId.
            // A variant has at most two values (products are limited to two options), so nothing is lost.
            migrationBuilder.Sql(@"
                SELECT vv.[ProductVariantId],
                       MAX(CASE WHEN r.[rn] = 1 THEN vv.[ProductAttributeValueId] END) AS [First],
                       MAX(CASE WHEN r.[rn] = 2 THEN vv.[ProductAttributeValueId] END) AS [Second]
                INTO #variant_values
                FROM [ProductVariantValues] vv
                CROSS APPLY (
                    SELECT COUNT(*) AS [rn] FROM [ProductVariantValues] o
                    JOIN [ProductAttributes] oa ON oa.[id] = o.[ProductAttributeId]
                    JOIN [ProductAttributes] va ON va.[id] = vv.[ProductAttributeId]
                    WHERE o.[ProductVariantId] = vv.[ProductVariantId]
                      AND (oa.[DisplayOrder] < va.[DisplayOrder] OR (oa.[DisplayOrder] = va.[DisplayOrder] AND oa.[id] <= va.[id]))
                ) r
                GROUP BY vv.[ProductVariantId];

                UPDATE t SET t.[ProductAttributeId] = v.[First], t.[ProductAttributeValueId] = v.[Second]
                FROM [ProductStocks] t JOIN #variant_values v ON v.[ProductVariantId] = t.[ProductAttributesId];
                UPDATE t SET t.[ProductAttributeId] = v.[First], t.[ProductAttributeValueId] = v.[Second]
                FROM [StockMovements] t JOIN #variant_values v ON v.[ProductVariantId] = t.[ProductAttributesId];
                UPDATE t SET t.[ProductAttributeId] = v.[First], t.[ProductAttributeValueId] = v.[Second]
                FROM [StockReceiptItems] t JOIN #variant_values v ON v.[ProductVariantId] = t.[ProductAttributesId];

                DROP TABLE #variant_values;
            ");

            migrationBuilder.DropColumn(
                name: "ProductAttributesId",
                table: "StockReceiptItems");

            migrationBuilder.DropColumn(
                name: "ProductAttributesId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ProductAttributesId",
                table: "ProductStocks");

            migrationBuilder.DropTable(
                name: "ProductVariantValues");

            migrationBuilder.DropTable(
                name: "ProductVariants");

            migrationBuilder.CreateIndex(
                name: "IX_StockReceiptItems_ProductAttributeId",
                table: "StockReceiptItems",
                column: "ProductAttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductAttributeId_ProductAttributeValueId",
                table: "StockReceiptItems",
                columns: new[] { "StockReceiptId", "ProductId", "ProductAttributeId", "ProductAttributeValueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductAttributeId",
                table: "StockMovements",
                column: "ProductAttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductStocks_ProductAttributeId",
                table: "ProductStocks",
                column: "ProductAttributeId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductStocks_ProductId_ProductAttributeId_ProductAttributeValueId",
                table: "ProductStocks",
                columns: new[] { "ProductId", "ProductAttributeId", "ProductAttributeValueId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductStocks_ProductAttributeValues_ProductAttributeId",
                table: "ProductStocks",
                column: "ProductAttributeId",
                principalTable: "ProductAttributeValues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductStocks_ProductAttributeValues_ProductAttributeValueId",
                table: "ProductStocks",
                column: "ProductAttributeValueId",
                principalTable: "ProductAttributeValues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_ProductAttributeValues_ProductAttributeId",
                table: "StockMovements",
                column: "ProductAttributeId",
                principalTable: "ProductAttributeValues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_ProductAttributeValues_ProductAttributeValueId",
                table: "StockMovements",
                column: "ProductAttributeValueId",
                principalTable: "ProductAttributeValues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockReceiptItems_ProductAttributeValues_ProductAttributeId",
                table: "StockReceiptItems",
                column: "ProductAttributeId",
                principalTable: "ProductAttributeValues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockReceiptItems_ProductAttributeValues_ProductAttributeValueId",
                table: "StockReceiptItems",
                column: "ProductAttributeValueId",
                principalTable: "ProductAttributeValues",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The variant tables are not rebuilt from the two links.
            throw new NotSupportedException("This migration cannot be undone.");
        }
    }
}
