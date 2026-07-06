-- Post-deployment seed: insert default inventory items only when the table is empty.
/*
IF NOT EXISTS (SELECT 1 FROM dbo.InventoryItems)
BEGIN
    INSERT INTO dbo.InventoryItems
    (
        Sku,
        ItemName,
        Description,
        Category,
        UnitPrice,
        QuantityOnHand,
        ReorderLevel,
        IsActive
    )
    VALUES
    ('SKU-1001', 'Wireless Mouse',               '2.4GHz ergonomic wireless mouse',               'Electronics', 19.99,  120, 20, 1),
    ('SKU-1002', 'Mechanical Keyboard',           'RGB mechanical keyboard with blue switches',     'Electronics', 59.99,   75, 15, 1),
    ('SKU-1003', 'USB-C Cable',                   '1 meter braided USB-C charging cable',           'Accessories',  9.99,  500, 50, 1),
    ('SKU-1004', 'Laptop Stand',                  'Aluminium adjustable laptop stand',              'Accessories', 34.50,   45, 10, 1),
    ('SKU-1005', 'Noise Cancelling Headphones',   'Over-ear wireless headphones',                   'Electronics',129.00,   30,  8, 1),
    ('SKU-1006', 'Office Chair',                  'Ergonomic chair with lumbar support',            'Furniture',  249.99,   18,  5, 1),
    ('SKU-1007', 'Desk Lamp',                     'LED desk lamp with touch control',               'Furniture',   27.25,   65, 10, 1),
    ('SKU-1008', 'Notebook Pack',                 'Pack of 5 ruled notebooks',                      'Stationery',  14.75,  200, 25, 1);
END
*/