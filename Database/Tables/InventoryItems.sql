CREATE TABLE dbo.InventoryItems
(
    InventoryItemId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_InventoryItems PRIMARY KEY,
    Sku                 NVARCHAR(50)  NOT NULL CONSTRAINT UQ_InventoryItems_Sku UNIQUE,
    ItemName            NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(500) NULL,
    Category            NVARCHAR(100) NULL,
    UnitPrice           DECIMAL(18,2) NOT NULL,
    QuantityOnHand      INT NOT NULL CONSTRAINT CK_InventoryItems_QuantityOnHand CHECK (QuantityOnHand >= 0),
    ReorderLevel        INT NOT NULL CONSTRAINT DF_InventoryItems_ReorderLevel DEFAULT (10),
    IsActive            BIT NOT NULL CONSTRAINT DF_InventoryItems_IsActive DEFAULT (1),
    CreatedAtUtc        DATETIME2(3) NOT NULL CONSTRAINT DF_InventoryItems_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc        DATETIME2(3) NULL
);
GO