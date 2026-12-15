[CmdletBinding()]
param(
    [string]$ConfigPath = 'C:\SectorumData\sectorum.config',
    [ValidateRange(1, 1000)]
    [int]$CreditCount = 3
)

$ErrorActionPreference = 'Stop'

# The only interactive inputs are the account and galaxy identifiers.
$userInput = Read-Host 'Enter account UserID'
$galaxyInput = Read-Host 'Enter target GalaxyID'

[long]$userID = 0
[long]$galaxyID = 0
if (-not [long]::TryParse($userInput, [ref]$userID) -or $userID -le 0) {
    throw 'UserID must be a positive integer.'
}
if (-not [long]::TryParse($galaxyInput, [ref]$galaxyID) -or $galaxyID -le 0) {
    throw 'GalaxyID must be a positive integer.'
}

if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) {
    throw "Database settings file not found: $ConfigPath. Supply -ConfigPath if it is stored elsewhere."
}

try {
    [xml]$configXml = Get-Content -LiteralPath $ConfigPath -Raw
}
catch {
    throw "Could not read database settings XML from '$ConfigPath': $($_.Exception.Message)"
}

$settingNodes = $configXml.SelectNodes("/*[local-name()='appSettings']/*[local-name()='add'] | /*[local-name()='configuration']/*[local-name()='appSettings']/*[local-name()='add']")
$settings = @{}
foreach ($node in $settingNodes) {
    $key = [string]$node.key
    if (-not [string]::IsNullOrWhiteSpace($key)) {
        $settings[$key] = [string]$node.value
    }
}

foreach ($requiredKey in @('DatabaseServer', 'DatabaseName', 'DatabaseUser', 'DatabasePassword')) {
    if (-not $settings.ContainsKey($requiredKey) -or [string]::IsNullOrWhiteSpace($settings[$requiredKey])) {
        throw "Database setting '$requiredKey' is missing from '$ConfigPath'."
    }
}

Add-Type -AssemblyName System.Data
$connectionStringBuilder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$connectionStringBuilder.DataSource = $settings['DatabaseServer']
$connectionStringBuilder.InitialCatalog = $settings['DatabaseName']
$connectionStringBuilder.UserID = $settings['DatabaseUser']
$connectionStringBuilder.Password = $settings['DatabasePassword']
$connectionStringBuilder.PersistSecurityInfo = $false

$connection = New-Object System.Data.SqlClient.SqlConnection
$connection.ConnectionString = $connectionStringBuilder.ConnectionString
$transaction = $null
$command = $null

try {
    $connection.Open()
    $transaction = $connection.BeginTransaction()
    $command = $connection.CreateCommand()
    $command.Transaction = $transaction
    $command.CommandTimeout = 30
    $command.CommandText = @'
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SectorumUser WHERE UserID = @UserID)
    THROW 50002, 'UserID does not exist.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Galaxy WHERE GalaxyID = @GalaxyID)
    THROW 50003, 'GalaxyID does not exist.', 1;

INSERT INTO dbo.GalaxyStarNamingPurchase
    (UserID, GalaxyID, PlanKey, CreditsPurchased, CreditsRemaining,
     PaymentStatus, DisputeStatus, CreditStatus, AmountMinorUnits,
     AmountRefundedMinorUnits, Currency, Notes)
VALUES
    (@UserID, @GalaxyID, 'admin_free', @CreditCount, @CreditCount,
     'paid', 'none', 'available', 0, 0, 'USD', @GrantNote);

DECLARE @PurchaseID BIGINT = CONVERT(BIGINT, SCOPE_IDENTITY());

INSERT INTO dbo.GalaxyStarNamingTransaction
    (UserID, GalaxyID, PurchaseID, TransactionType, CreditDelta, Notes)
VALUES
    (@UserID, @GalaxyID, @PurchaseID, 'admin_free_grant', @CreditCount, @GrantNote);

SELECT @PurchaseID;
'@

    $null = $command.Parameters.Add('@UserID', [System.Data.SqlDbType]::BigInt)
    $command.Parameters['@UserID'].Value = $userID
    $null = $command.Parameters.Add('@GalaxyID', [System.Data.SqlDbType]::BigInt)
    $command.Parameters['@GalaxyID'].Value = $galaxyID
    $null = $command.Parameters.Add('@CreditCount', [System.Data.SqlDbType]::Int)
    $command.Parameters['@CreditCount'].Value = $CreditCount
    $null = $command.Parameters.Add('@GrantNote', [System.Data.SqlDbType]::NVarChar, 500)
    $command.Parameters['@GrantNote'].Value = 'Admin-granted free star-naming credits'

    [long]$purchaseID = $command.ExecuteScalar()
    $transaction.Commit()

    Write-Host "Granted $CreditCount free star-naming credit(s) to UserID $userID in GalaxyID $galaxyID. PurchaseID: $purchaseID"
}
catch {
    if ($null -ne $transaction) {
        try { $transaction.Rollback() } catch { }
    }
    throw
}
finally {
    if ($null -ne $command) { $command.Dispose() }
    if ($null -ne $transaction) { $transaction.Dispose() }
    if ($null -ne $connection) {
        if ($connection.State -ne [System.Data.ConnectionState]::Closed) { $connection.Close() }
        $connection.Dispose()
    }
}
