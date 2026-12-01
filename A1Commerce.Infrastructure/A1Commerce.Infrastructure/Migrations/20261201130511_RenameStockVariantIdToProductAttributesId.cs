using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A1Commerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameStockVariantIdToProductAttributesId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.RenameColumn(
                name: "ProductVariantId",
                table: "StockReceiptItems",
                newName: "ProductAttributesId");

            migrationBuilder.RenameIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductVariantId",
                table: "StockReceiptItems",
                newName: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductAttributesId");

            migrationBuilder.RenameIndex(
                name: "IX_StockReceiptItems_ProductVariantId",
                table: "StockReceiptItems",
                newName: "IX_StockReceiptItems_ProductAttributesId");

            migrationBuilder.RenameColumn(
                name: "ProductVariantId",
                table: "StockMovements",
                newName: "ProductAttributesId");

            migrationBuilder.RenameIndex(
                name: "IX_StockMovements_ProductVariantId",
                table: "StockMovements",
                newName: "IX_StockMovements_ProductAttributesId");

            migrationBuilder.RenameColumn(
                name: "ProductVariantId",
                table: "ProductStocks",
                newName: "ProductAttributesId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductStocks_ProductVariantId",
                table: "ProductStocks",
                newName: "IX_ProductStocks_ProductAttributesId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductStocks_ProductId_ProductVariantId",
                table: "ProductStocks",
                newName: "IX_ProductStocks_ProductId_ProductAttributesId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductStocks_ProductVariants_ProductAttributesId",
                table: "ProductStocks",
                column: "ProductAttributesId",
                principalTable: "ProductVariants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_ProductVariants_ProductAttributesId",
                table: "StockMovements",
                column: "ProductAttributesId",
                principalTable: "ProductVariants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockReceiptItems_ProductVariants_ProductAttributesId",
                table: "StockReceiptItems",
                column: "ProductAttributesId",
                principalTable: "ProductVariants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductStocks_ProductVariants_ProductAttributesId",
                table: "ProductStocks");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_ProductVariants_ProductAttributesId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockReceiptItems_ProductVariants_ProductAttributesId",
                table: "StockReceiptItems");

            migrationBuilder.RenameColumn(
                name: "ProductAttributesId",
                table: "StockReceiptItems",
                newName: "ProductVariantId");

            migrationBuilder.RenameIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductAttributesId",
                table: "StockReceiptItems",
                newName: "IX_StockReceiptItems_StockReceiptId_ProductId_ProductVariantId");

            migrationBuilder.RenameIndex(
                name: "IX_StockReceiptItems_ProductAttributesId",
                table: "StockReceiptItems",
                newName: "IX_StockReceiptItems_ProductVariantId");

            migrationBuilder.RenameColumn(
                name: "ProductAttributesId",
                table: "StockMovements",
                newName: "ProductVariantId");

            migrationBuilder.RenameIndex(
                name: "IX_StockMovements_ProductAttributesId",
                table: "StockMovements",
                newName: "IX_StockMovements_ProductVariantId");

            migrationBuilder.RenameColumn(
                name: "ProductAttributesId",
                table: "ProductStocks",
                newName: "ProductVariantId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductStocks_ProductId_ProductAttributesId",
                table: "ProductStocks",
                newName: "IX_ProductStocks_ProductId_ProductVariantId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductStocks_ProductAttributesId",
                table: "ProductStocks",
                newName: "IX_ProductStocks_ProductVariantId");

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
        }
    }
}
