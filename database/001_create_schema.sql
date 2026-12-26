SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0)
BEGIN
    THROW 51000, 'The EIG schema script requires a fresh, empty database.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    CREATE TABLE dbo.Orders
    (
        Id BIGINT IDENTITY(1, 1) NOT NULL,
        ExternalId NVARCHAR(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
        CustomerName NVARCHAR(200) NOT NULL,
        OrderDate DATETIME2(3) NOT NULL,
        TotalAmount DECIMAL(19, 4) NOT NULL,
        ImportedAt DATETIME2(3) NOT NULL
            CONSTRAINT DF_Orders_ImportedAt_UTC
            DEFAULT CONVERT(DATETIME2(3), SYSUTCDATETIME()),

        CONSTRAINT PK_Orders
            PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_Orders_ExternalId
            UNIQUE NONCLUSTERED (ExternalId),
        CONSTRAINT CK_Orders_ExternalId_Canonical
            CHECK
            (
                DATALENGTH(ExternalId) BETWEEN 2 AND 100
                AND DATALENGTH(ExternalId) = LEN(ExternalId) * 2
                AND ExternalId NOT LIKE N'%[^0-9A-Z-]%'
            ),
        CONSTRAINT CK_Orders_TotalAmount_Nonnegative
            CHECK (TotalAmount >= 0)
    );

    CREATE TABLE dbo.OrderItems
    (
        Id BIGINT IDENTITY(1, 1) NOT NULL,
        OrderId BIGINT NOT NULL,
        LineNumber TINYINT NOT NULL,
        ProductCode NVARCHAR(50) NOT NULL,
        Quantity INT NOT NULL,
        UnitPrice DECIMAL(19, 4) NOT NULL,

        CONSTRAINT PK_OrderItems
            PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_OrderItems_Orders
            FOREIGN KEY (OrderId)
            REFERENCES dbo.Orders (Id)
            ON DELETE NO ACTION,
        CONSTRAINT UQ_OrderItems_OrderId_LineNumber
            UNIQUE NONCLUSTERED (OrderId, LineNumber),
        CONSTRAINT CK_OrderItems_LineNumber_Range
            CHECK (LineNumber BETWEEN 1 AND 100),
        CONSTRAINT CK_OrderItems_Quantity_Positive
            CHECK (Quantity > 0),
        CONSTRAINT CK_OrderItems_UnitPrice_Nonnegative
            CHECK (UnitPrice >= 0)
    );

    CREATE NONCLUSTERED INDEX IX_Orders_ImportedAt_Id
        ON dbo.Orders (ImportedAt DESC, Id DESC);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
    BEGIN
        ROLLBACK TRANSACTION;
    END;

    THROW;
END CATCH;
