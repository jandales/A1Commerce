using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A1Commerce.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SeedShippingMethods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [ShippingMethods])
BEGIN
    INSERT INTO [ShippingMethods] ([Name], [Fee], [IsActive], [intConcurrencyId], [CreateAt], [ModifiedAt])
    VALUES (N'Standard delivery', 6.95, 1, 0, SYSUTCDATETIME(), SYSUTCDATETIME()),
           (N'Express delivery', 14.95, 1, 0, SYSUTCDATETIME(), SYSUTCDATETIME());
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
