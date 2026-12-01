using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A1Commerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStockVariantKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // An earlier, single-attribute version of receiving by option may already have been applied to a database
            // (stock keyed by ProductAttributeValueId, ProductAttributes.TracksStock). Remove it if present; a fresh
            // database does not have these, so every step is guarded. No variant-level stock existed to carry over.
            migrationBuilder.Sql(@"
                DECLARE @sql nvarchar(max) = N'';
                SELECT @sql += N'ALTER TABLE [' + OBJECT_NAME(parent_object_id) + N'] DROP CONSTRAINT [' + name + N'];'
                FROM sys.foreign_keys
                WHERE referenced_object_id = OBJECT_ID(N'ProductAttributeValues')
                  AND OBJECT_NAME(parent_object_id) IN (N'ProductStocks', N'StockMovements', N'StockReceiptItems');
                EXEC sp_executesql @sql;

                SET @sql = N'';
                SELECT @sql += N'DROP INDEX [' + i.name + N'] ON [' + OBJECT_NAME(i.object_id) + N'];'
                FROM sys.indexes i
                WHERE OBJECT_NAME(i.object_id) IN (N'ProductStocks', N'StockMovements', N'StockReceiptItems')
                  AND i.name LIKE N'%ProductAttributeValueId%';
                EXEC sp_executesql @sql;

                SET @sql = N'';
                SELECT @sql += N'ALTER TABLE [' + t.name + N'] DROP COLUMN [ProductAttributeValueId];'
                FROM sys.tables t
                WHERE t.name IN (N'ProductStocks', N'StockMovements', N'StockReceiptItems')
                  AND COL_LENGTH(t.name, N'ProductAttributeValueId') IS NOT NULL;
                EXEC sp_executesql @sql;

                IF COL_LENGTH(N'ProductAttributes', N'TracksStock') IS NOT NULL
                BEGIN
                    SET @sql = N'';
                    SELECT @sql += N'DROP INDEX [' + name + N'] ON [ProductAttributes];'
                    FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'ProductAttributes') AND name LIKE N'%TracksStock%';
                    EXEC sp_executesql @sql;

                    SET @sql = N'';
                    SELECT @sql += N'ALTER TABLE [ProductAttributes] DROP CONSTRAINT [' + name + N'];'
                    FROM sys.default_constraints
                    WHERE parent_object_id = OBJECT_ID(N'ProductAttributes')
                      AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'ProductAttributes'), N'TracksStock', 'ColumnId');
                    EXEC sp_executesql @sql;
                    ALTER TABLE [ProductAttributes] DROP COLUMN [TracksStock];
                END

                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockReceiptItems_StockReceiptId_ProductId' AND object_id = OBJECT_ID(N'StockReceiptItems'))
                    DROP INDEX [IX_StockReceiptItems_StockReceiptId_ProductId] ON [StockReceiptItems];
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockReceiptItems_StockReceiptId' AND object_id = OBJECT_ID(N'StockReceiptItems'))
                    DROP INDEX [IX_StockReceiptItems_StockReceiptId] ON [StockReceiptItems];
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductStocks_ProductId' AND object_id = OBJECT_ID(N'ProductStocks'))
                    DROP INDEX [IX_ProductStocks_ProductId] ON [ProductStocks];
            ");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId_VariantKey",
                table: "StockReceiptItems");

            migrationBuilder.DropIndex(
                name: "IX_ProductStocks_ProductId_VariantKey",
                table: "ProductStocks");

            migrationBuilder.DropColumn(
                name: "VariantKey",
                table: "StockReceiptItems");

            migrationBuilder.DropColumn(
                name: "VariantKey",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "VariantKey",
                table: "ProductStocks");

            migrationBuilder.CreateIndex(
                name: "IX_StockReceiptItems_StockReceiptId_ProductId",
                table: "StockReceiptItems",
                columns: new[] { "StockReceiptId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductStocks_ProductId",
                table: "ProductStocks",
                column: "ProductId",
                unique: true);
        }
    }
}
