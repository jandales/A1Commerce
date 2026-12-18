using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;
using CatalogAttribute = A1Commerce.Core.Entities.Attribute;

namespace A1Commerce.Web.Seeding
{
    public sealed class DemoCatalogSeeder
    {
        public const string CommandLineSwitch = "--seed-demo-catalog";

        private static readonly string[] Kids = { "2Y", "3Y", "4Y", "5Y", "6Y", "8Y", "10Y", "12Y" };
        private static readonly string[] Teens = { "10Y", "12Y", "14Y", "16Y" };
        private static readonly string[] Baby = { "0-3M", "3-6M", "6-12M", "12-18M", "18-24M" };
        private static readonly string[] Shoes = { "EU 24", "EU 26", "EU 28", "EU 30", "EU 32", "EU 34" };
        private static readonly string[] OneSize = { "One Size" };

        private sealed record SeedCategory(string Slug, string Name, string Description, string ImageId);

        private sealed record SeedProduct(
            string Slug, string Name, string Brand, string Category, decimal Price, decimal? CompareAt, bool Featured,
            string[] Images, string[] Colors, string[] Sizes, string Description, string ShortDescription);

        private static readonly SeedCategory[] Categories =
        {
            new("tops", "Tops & Shirts", "Tees, blouses and button-downs for every day.", "1622290291468-a28f7a7dc6a8"),
            new("dresses", "Dresses", "Twirl-ready dresses for parties and play.", "1578897366846-358bb1c2412a"),
            new("knitwear", "Knitwear", "Soft sweaters made to be handed down.", "1767779734185-dab25585c821"),
            new("outerwear", "Jackets & Coats", "Denim, fleece and quilted layers.", "1681551210432-228395e59420"),
            new("sets", "Sets", "Matching outfits, ready to wear.", "1596392927852-2a18c336fb78"),
            new("footwear", "Footwear", "Sneakers, sandals and clogs for little feet.", "1773653711976-c676431d16f6"),
            new("accessories", "Accessories", "Hats, bags and finishing touches.", "1620508458727-85ff8a78d160"),
        };

        private static readonly SeedProduct[] Products =
        {
            new("tiered-ruffle-dress", "Tiered Ruffle Dress", "Maison Pip", "dresses", 68, 85, true,
                new[] { "1578897367107-2828e351c8a8", "1578897366846-358bb1c2412a" }, new[] { "Poppy", "Ivory" }, Kids,
                "A twirl-ready dress with three softly gathered tiers, a rounded collar and covered buttons at the back. Made for birthdays, holidays and every day in between.",
                "Three softly gathered tiers in cotton poplin."),
            new("straw-brim-sun-hat", "Straw Brim Sun Hat", "Petit Nuage", "accessories", 32, null, false,
                new[] { "1787385974057-18d07d504d81", "1787385973996-d6172b7d22ae", "1787385974015-5acc0f975b76", "1787385974097-d386bc24e323" }, new[] { "Natural" }, OneSize,
                "A generous woven brim that shades face and shoulders, with an adjustable inner band so it grows with them.",
                "Woven paper straw with an adjustable band."),
            new("tulle-party-dress", "Tulle Party Dress", "Saffron Kids", "dresses", 74, null, false,
                new[] { "1759313560255-0458c8f4e615" }, new[] { "Periwinkle", "Blush" }, Kids,
                "Layers of soft tulle over a cotton-lined bodice with flutter sleeves. A celebration dress that is still comfortable enough to dance in.",
                "Soft tulle layers with flutter sleeves."),
            new("varsity-baseball-set", "Varsity Baseball Set", "Saffron Kids", "sets", 58, 72, false,
                new[] { "1759313560190-d160c3567170" }, new[] { "Navy", "Sand" }, Kids,
                "A button-front jersey and matching shorts with contrast piping. Easy to pull on, easy to move in.",
                "Button-front jersey and matching shorts."),
            new("essential-organic-tee", "Essential Organic Tee", "Little Atelier", "tops", 18, null, true,
                new[] { "1622290291468-a28f7a7dc6a8", "1622290291165-d341f1938b8a" }, new[] { "White", "Blush", "Sand" }, Kids,
                "The tee they reach for first: a relaxed fit in heavyweight organic cotton that keeps its shape wash after wash.",
                "Relaxed fit in heavyweight organic cotton."),
            new("organic-bodysuit-trio", "Organic Bodysuit Trio", "Little Atelier", "sets", 36, null, true,
                new[] { "1622290319146-7b63df48a635", "1622290291720-ac961c43ee30", "1569974641446-22542de88536" }, new[] { "White", "Ivory" }, Baby,
                "Three short-sleeve bodysuits with envelope necklines and snap closures for quick changes.",
                "Three organic cotton rib bodysuits."),
            new("denim-trucker-jacket", "Denim Trucker Jacket", "Nordling", "outerwear", 64, null, false,
                new[] { "1681551210432-228395e59420", "1681551210430-6fa83eb95a8e" }, new[] { "Denim" }, Kids,
                "A classic light-wash trucker with chest pockets and a soft-washed finish that feels broken in from day one.",
                "Light-wash denim with chest pockets."),
            new("colorblock-track-jacket", "Colorblock Track Jacket", "Oak & Ollie", "outerwear", 56, 70, false,
                new[] { "1596870230751-ebdfce98ec42" }, new[] { "Forest", "Navy" }, Teens,
                "A retro zip-through track jacket with colour-blocked panels and a stand collar.",
                "Retro zip-through with colour-blocked panels."),
            new("polka-dot-smock-blouse", "Polka Dot Smock Blouse", "Maison Pip", "tops", 42, null, false,
                new[] { "1518831959646-742c3a14ebf7" }, new[] { "Charcoal", "Ivory" }, Kids,
                "A loose smocked blouse with balloon sleeves and a classic dot print. Pair it with jeans or tuck it into a skirt.",
                "Smocked cotton voile with balloon sleeves."),
            new("check-poplin-shirt", "Check Poplin Shirt", "Oak & Ollie", "tops", 38, null, false,
                new[] { "1586537182864-75d5ea8a0e3d", "1604303768345-038b79a8c47a" }, new[] { "Denim", "Poppy" }, Kids,
                "A crisp button-down in a small check, cut a little longer at the back so it stays tucked.",
                "Crisp cotton poplin button-down."),
            new("garden-print-sun-top", "Garden Print Sun Top", "Petit Nuage", "tops", 29, 39, false,
                new[] { "1590480598135-3be152c87913", "1536849131226-76da468ea3e4" }, new[] { "Sage", "Blush" }, Kids,
                "A breezy sleeveless top in an illustrated garden print, finished with a ruffled neckline.",
                "Sleeveless cotton lawn with a ruffled neckline."),
            new("charm-garden-clogs", "Charm Garden Clogs", "Wren & Fox", "footwear", 34, null, true,
                new[] { "1773653711976-c676431d16f6", "1768896041267-f15e07697fc8" }, new[] { "Lilac", "Rose" }, Shoes,
                "Lightweight, waterproof clogs with a pivoting heel strap and a set of removable charms to make them their own.",
                "Waterproof clogs with removable charms."),
            new("canvas-high-top-sneakers", "Canvas High-Top Sneakers", "Nordling", "footwear", 48, null, true,
                new[] { "1636130748629-655be0c60041" }, new[] { "Charcoal", "White" }, Shoes,
                "Sturdy canvas high-tops with a side zip for easy on and off, and a grippy natural rubber sole.",
                "Canvas high-tops with a side zip."),
            new("pastel-strap-sandals", "Pastel Strap Sandals", "Wren & Fox", "footwear", 39, 49, false,
                new[] { "1742390671765-c87aaed67ad8" }, new[] { "Lilac", "Sage" }, Shoes,
                "Adjustable hook-and-loop straps and a cushioned footbed for long summer days.",
                "Adjustable straps and a cushioned footbed."),
            new("suede-boat-shoes", "Suede Boat Shoes", "Wren & Fox", "footwear", 52, null, false,
                new[] { "1742390671657-c8738e123962" }, new[] { "Camel", "Navy" }, Shoes,
                "Soft suede deck shoes with elastic laces, so there is nothing to tie.",
                "Suede deck shoes with elastic laces."),
            new("cotton-bucket-hat", "Cotton Bucket Hat", "Nordling", "accessories", 24, null, false,
                new[] { "1749816220966-128ce22f5381" }, new[] { "Ivory", "Charcoal" }, OneSize,
                "A soft structured bucket hat that folds flat into a backpack.",
                "Cotton twill that folds flat."),
            new("chunky-cable-sweater", "Chunky Cable Sweater", "Hearth & Loom", "knitwear", 54, null, false,
                new[] { "1767779734185-dab25585c821", "1624272949900-9ae4c56397e8" }, new[] { "Poppy", "Ivory" }, Kids,
                "A cosy cable knit with dropped shoulders and ribbed cuffs, made to be handed down.",
                "Cotton and merino cable knit."),
            new("washed-denim-jacket", "Washed Denim Jacket", "Nordling", "outerwear", 69, null, false,
                new[] { "1606841466616-795c2c8dec72" }, new[] { "Denim" }, Teens,
                "A slightly cropped denim jacket in a mid-blue wash, with a soft-touch finish.",
                "Cropped mid-blue denim."),
            new("quilted-hooded-coat", "Quilted Hooded Coat", "Hearth & Loom", "outerwear", 89, 110, true,
                new[] { "1759473434572-64c4bfd8cb31" }, new[] { "Mustard", "Navy" }, Kids,
                "A warm, lightweight quilted coat with a water-repellent shell and a cosy fleece-lined hood.",
                "Water-repellent with a fleece-lined hood."),
            new("teddy-ear-fleece-jacket", "Teddy Ear Fleece Jacket", "Petit Nuage", "outerwear", 58, null, false,
                new[] { "1773176862337-17602cd46015" }, new[] { "Blush", "Ivory" }, Kids,
                "A plush fleece jacket with a playful eared hood and deep pockets for collected treasures.",
                "Plush fleece with an eared hood."),
            new("merino-crew-sweater", "Merino Crew Sweater", "Hearth & Loom", "knitwear", 58, null, false,
                new[] { "1773238582974-9c0aea55e842" }, new[] { "Navy", "Forest" }, Kids,
                "A fine-gauge merino crew neck that is warm without the bulk, and soft enough for sensitive skin.",
                "Fine-gauge extra-fine merino."),
            new("knit-bear-bonnet-set", "Knit Bear Bonnet Set", "Little Atelier", "accessories", 28, null, false,
                new[] { "1546015720-b8b30df5aa27", "1522771930-78848d9293e8" }, new[] { "Charcoal", "Ivory" }, Baby,
                "A snug knitted bonnet with tiny bear ears and matching mittens.",
                "Knitted bonnet and mittens."),
            new("linen-shirt-chino-set", "Linen Shirt & Chino Set", "Oak & Ollie", "sets", 62, null, false,
                new[] { "1596392927852-2a18c336fb78", "1519238263530-99bdd11df2ea" }, new[] { "Denim", "Camel" }, Kids,
                "A smart linen-blend shirt with pull-on chinos. Wedding-guest ready without the fuss.",
                "Linen-blend shirt with pull-on chinos."),
            new("sunshine-cotton-dress", "Sunshine Cotton Dress", "Saffron Kids", "dresses", 44, null, false,
                new[] { "1611003967145-fb3960072424", "1562438995-20c8bc11d4a9" }, new[] { "Mustard", "White" }, Kids,
                "A simple sleeveless dress in a sunny cotton, with hidden side pockets.",
                "Sleeveless cotton with side pockets."),
            new("woven-fedora", "Woven Fedora", "Oak & Ollie", "accessories", 26, 34, false,
                new[] { "1608345078610-6dc386ec5b43", "1620508458727-85ff8a78d160" }, new[] { "Natural" }, OneSize,
                "A lightweight woven fedora with a grosgrain band. Smart for special days, practical for sunny ones.",
                "Woven paper straw with a grosgrain band."),
            new("graphic-tee-shorts-set", "Graphic Tee & Shorts Set", "Oak & Ollie", "sets", 46, null, false,
                new[] { "1725071287951-b12b67bd3dd9" }, new[] { "White", "Sand" }, Teens,
                "A boxy graphic tee and relaxed twill shorts, made for city summers.",
                "Boxy graphic tee and twill shorts."),
            new("everyday-school-backpack", "Everyday School Backpack", "Nordling", "accessories", 45, null, true,
                new[] { "1764662366894-fd7fa31f5d36" }, new[] { "Forest", "Navy", "Poppy" }, OneSize,
                "A water-resistant backpack with padded straps, a reflective trim and a front pocket for snacks.",
                "Water-resistant with padded straps."),
            new("soft-rib-sweater", "Soft Rib Sweater", "Hearth & Loom", "knitwear", 49, null, false,
                new[] { "1797373247024-3247abd86e72", "1739660223481-cd22f4219a86" }, new[] { "Sand", "Ivory" }, Kids,
                "A soft ribbed sweater in a warm neutral, relaxed enough to layer over a shirt.",
                "Cotton and alpaca rib knit."),
        };

        private readonly I25DbContext _db;
        private readonly ILogger<DemoCatalogSeeder> _logger;

        public DemoCatalogSeeder(I25DbContext db, ILogger<DemoCatalogSeeder> logger)
        {
            _db = db;
            _logger = logger;
        }

        private static string PhotoUrl(string id) => $"https://images.unsplash.com/photo-{id}?w=1200&q=80&auto=format&fit=crop";

        public async Task RunAsync(CancellationToken cancellationToken = default)
        {
            var color = await EnsureAttributeAsync("color", "Color", 0, cancellationToken);
            var size = await EnsureAttributeAsync("size", "Size", 1, cancellationToken);

            var categoryIds = new Dictionary<string, int>();
            var categoriesAdded = 0;
            foreach (var seed in Categories)
            {
                var category = await _db.Categories.FirstOrDefaultAsync(c => c.Slug == seed.Slug, cancellationToken);
                if (category == null)
                {
                    category = new Category { Slug = seed.Slug, Name = seed.Name, Description = seed.Description, Image = PhotoUrl(seed.ImageId) };
                    _db.Categories.Add(category);
                    await _db.SaveChangesAsync(cancellationToken);
                    categoriesAdded++;
                }
                categoryIds[seed.Slug] = category.id;
            }

            var existing = await _db.Products.Select(p => p.Slug).ToListAsync(cancellationToken);
            var productsAdded = 0;
            foreach (var seed in Products.Where(p => !existing.Contains(p.Slug)))
            {
                _db.Products.Add(new Product
                {
                    Slug = seed.Slug,
                    Name = seed.Name,
                    Brand = seed.Brand,
                    Description = seed.Description,
                    ShortDescription = seed.ShortDescription,
                    CategoryId = categoryIds[seed.Category],
                    RegularPrice = seed.CompareAt ?? seed.Price,
                    SalePrice = seed.CompareAt.HasValue ? seed.Price : null,
                    IsActive = true,
                    IsFeatured = seed.Featured,
                    Images = seed.Images.Select((id, i) => new ProductImage
                    {
                        Path = PhotoUrl(id),
                        AltText = seed.Name,
                        IsPrimary = i == 0,
                        SortOrder = i,
                    }).ToList(),
                    Attributes = new List<ProductAttribute>
                    {
                        Option(color.id, 0, seed.Colors),
                        Option(size.id, 1, seed.Sizes),
                    },
                });
                productsAdded++;
            }

            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Demo catalog seeded: {Categories} categories and {Products} products added ({Skipped} products already existed).",
                categoriesAdded, productsAdded, Products.Length - productsAdded);

            await SeedStockAsync(cancellationToken);
        }

        private async Task SeedStockAsync(CancellationToken cancellationToken)
        {
            var products = await _db.Products
                .AsNoTracking()
                .Where(p => !_db.ProductStocks.Any(s => s.ProductId == p.id))
                .Select(p => new { p.id, p.Name, Price = p.SalePrice ?? p.RegularPrice })
                .ToListAsync(cancellationToken);

            var productIds = products.Select(p => p.id).ToList();
            var options = await _db.ProductAttributes
                .AsNoTracking()
                .Where(a => productIds.Contains(a.ProductId) && a.Values.Any())
                .Select(a => new { a.ProductId, a.DisplayOrder, a.id, ValueIds = a.Values.OrderBy(v => v.DisplayOrder).ThenBy(v => v.id).Select(v => v.id).ToList() })
                .ToListAsync(cancellationToken);

            var rows = 0;
            var units = 0;

            foreach (var product in products)
            {
                var own = options.Where(o => o.ProductId == product.id).OrderBy(o => o.DisplayOrder).ThenBy(o => o.id).ToList();

                if (own.Count > 2)
                {
                    _logger.LogWarning("Skipped stock for {Product}: it has more than two options.", product.Name);
                    continue;
                }

                var firsts = own.Count > 0 ? own[0].ValueIds.Select(v => (int?)v).ToList() : new List<int?> { null };
                var seconds = own.Count > 1 ? own[1].ValueIds.Select(v => (int?)v).ToList() : new List<int?> { null };
                var cost = Math.Round(product.Price * 0.45m, 2, MidpointRounding.AwayFromZero);
                var index = 0;

                foreach (var first in firsts)
                {
                    foreach (var second in seconds)
                    {
                        var qty = 5 + (product.id * 7 + index++ * 3) % 16;

                        _db.ProductStocks.Add(new ProductStock
                        {
                            ProductId = product.id,
                            ProductAttributeId = first,
                            ProductAttributeValueId = second,
                            QtyAvailable = qty,
                            Cost = cost
                        });

                        _db.StockMovements.Add(new StockMovement
                        {
                            ProductId = product.id,
                            ProductAttributeId = first,
                            ProductAttributeValueId = second,
                            Reason = StockMovementReason.Received,
                            AvailableChange = qty,
                            AvailableAfter = qty,
                            DamagedAfter = 0,
                            Note = "Opening stock (demo seed)"
                        });

                        rows++;
                        units += qty;
                    }
                }
            }

            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Demo stock seeded: {Rows} variants with {Units} units for {Products} products.", rows, units, products.Count);
        }

        private static ProductAttribute Option(int attributeId, int displayOrder, IEnumerable<string> values) => new()
        {
            AttributeId = attributeId,
            DisplayOrder = displayOrder,
            Values = values.Select((value, i) => new ProductAttributeValue { Value = value, DisplayOrder = i }).ToList(),
        };

        private async Task<CatalogAttribute> EnsureAttributeAsync(string slug, string name, int displayOrder, CancellationToken cancellationToken)
        {
            var attribute = await _db.Attributes.FirstOrDefaultAsync(a => a.Slug == slug || a.Name == name, cancellationToken);
            if (attribute != null)
                return attribute;

            attribute = new CatalogAttribute { Slug = slug, Name = name, DisplayOrder = displayOrder, IsActive = true };
            _db.Attributes.Add(attribute);
            await _db.SaveChangesAsync(cancellationToken);
            return attribute;
        }
    }
}
