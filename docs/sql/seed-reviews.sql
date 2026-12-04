-- Sample reviews for the dev database. Safe to re-run: skips pairs that already have a review.
-- Delivered orders get a review linked to the order; some other customer/product pairs get one with no order.
-- Rating, text and the blocked flag come from the row number, so the data is the same each run.
SET NOCOUNT ON;

;WITH pairs AS (
    SELECT c.id AS CustomerId, p.id AS ProductId,
           (SELECT TOP 1 o.id FROM Orders o JOIN OrderItems i ON i.OrderId = o.id
             WHERE o.CustomerId = c.id AND i.ProductId = p.id AND o.Status = 2 ORDER BY o.OrderDate DESC) AS OrderId,
           ROW_NUMBER() OVER (ORDER BY c.id, p.id) AS n
    FROM Customers c CROSS JOIN Products p
), pick AS (
    SELECT * FROM pairs WHERE OrderId IS NOT NULL OR n % 4 = 0
)
INSERT INTO Reviews (ProductId, CustomerId, OrderId, Rating, Comment, IsBlocked, intConcurrencyId, CreateAt, ModifiedAt)
SELECT ProductId, CustomerId, OrderId,
       CHOOSE(n % 5 + 1, 5, 4, 3, 5, 2),
       CHOOSE(n % 5 + 1,
              'Great quality, exactly as described. Would buy again.',
              'Good value for the price. Delivery was quick.',
              'It is okay. Does the job but nothing special.',
              'Love it! My family uses it every day.',
              'Not what I expected. The finish is rough.'),
       CASE WHEN n % 9 = 0 THEN 1 ELSE 0 END,
       0, DATEADD(DAY, -(n % 30), SYSUTCDATETIME()), DATEADD(DAY, -(n % 30), SYSUTCDATETIME())
FROM pick p
WHERE NOT EXISTS (SELECT 1 FROM Reviews r WHERE r.ProductId = p.ProductId AND r.CustomerId = p.CustomerId);

SELECT COUNT(*) AS Reviews, SUM(CASE WHEN IsBlocked = 1 THEN 1 ELSE 0 END) AS Blocked FROM Reviews;
