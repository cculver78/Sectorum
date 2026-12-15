USE [sectorum]
GO

-- Delete a test user and all their associated data
-- Replace 'testuser123' with the actual login ID

DECLARE @LoginID NVARCHAR(100) = 'testuser123' -- change this to the test user's login ID

DECLARE @UserID BIGINT = (SELECT UserID FROM SectorumUser WHERE LoginID = @LoginID)

IF @UserID IS NOT NULL
BEGIN
    -- Delete ship inventory
    DELETE FROM Inventory WHERE ShipID IN (SELECT ShipID FROM Ship WHERE OwningPlayerID IN (SELECT PlayerID FROM Player WHERE UserID = @UserID))
    
    -- Delete ships
    DELETE FROM Ship WHERE OwningPlayerID IN (SELECT PlayerID FROM Player WHERE UserID = @UserID)
    
    -- Delete visited sector data
    DELETE FROM VisitedSectorData WHERE PlayerID IN (SELECT PlayerID FROM Player WHERE UserID = @UserID)
    
    -- Delete map notes
    DELETE FROM MapNotes WHERE PlayerID IN (SELECT PlayerID FROM Player WHERE UserID = @UserID)
    
    -- Delete player
    DELETE FROM Player WHERE UserID = @UserID
    
    -- Delete billing entitlements
    DELETE FROM UserEntitlement WHERE UserID = @UserID
    
    -- Delete owned private galaxies (if any)
    DELETE FROM Galaxy WHERE OwnerUserID = @UserID AND IsPrivateHosted = 1
    
    -- Delete the user/login
    DELETE FROM SectorumUser WHERE UserID = @UserID
    
    PRINT 'Deleted user: ' + @LoginID
END
ELSE
BEGIN
    PRINT 'User not found: ' + @LoginID
END
