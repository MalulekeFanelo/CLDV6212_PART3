CREATE TABLE Users(
Id INT PRIMARY KEY IDENTITY(1,1),
Username NVARCHAR(100) NOT NULL,
PasswordHash NVARCHAR (256) NOT NULL,
Role NVARCHAR (20) NOT NULL --'Customer' ог 'Admin'
);

INSERT INTO Users (Username,PasswordHash, Role)
VALUES
('customer1','password123','Customer'),
('admin1', 'adminpass456', 'Admin');

SELECT * FROM Users;

CREATE TABLE cart(
Id INT PRIMARY KEY IDENTITY, 
CustomerUsername NVARCHAR(100), 
ProductId NVARCHAR(100),
Quantity INT
);
ALTER TABLE Users 
ADD 
    Email NVARCHAR(256) NULL,
    FirstName NVARCHAR(100) NULL,
    LastName NVARCHAR(100) NULL,
    PhoneNumber NVARCHAR(20) NULL,
    ShippingAddress NVARCHAR(500) NULL,
    City NVARCHAR(100) NULL,
    ZipCode NVARCHAR(20) NULL,
    CreatedAt DATETIME2 DEFAULT GETUTCDATE()

	SELECT 
    dc.name AS ConstraintName,
    c.name AS ColumnName
FROM sys.default_constraints dc
JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
WHERE dc.parent_object_id = OBJECT_ID('Users') 
AND c.name = 'CreatedAt'

ALTER TABLE Users 
DROP CONSTRAINT DF__Users__CreatedAt__71D1E811

ALTER TABLE Users 
DROP COLUMN CreatedAt