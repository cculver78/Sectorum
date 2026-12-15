using System;
using System.Collections.Generic;
using System.Data;
using Newtonsoft.Json;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class PveContractService : SectorumService
    {
        private const int ContractsPerPort = 3;
        private const int MaximumAcceptedContracts = 5;
        private const double AdditionalTargetRewardBonus = 0.15;
        private readonly GalaxyManager galaxyManager;

        public PveContractService(GalaxyManager gm) : base()
        {
            galaxyManager = gm;
        }

        public string GetContractData(long galaxyID, Player player, Ship ship, long portID)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            if (!galaxyManager.portOps.CanAccessPveContractBoard(galaxy, player, ship, portID)) return ProtocolCodes.FAILURE;

            CleanupExpiredOffers(galaxyID);
            GenerateContractsForPort(galaxy, portID);
            EvaluateContractsForPlayer(galaxyID, player.playerID);

            List<PveContract> available = LoadContracts(
                "c.GalaxyID = @GalaxyID AND c.PortID = @PortID AND c.PlayerID IS NULL AND c.State = 'Offered' AND c.ExpiryDate > @Now",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PortID", portID }, { "@Now", DateTime.UtcNow } });
            List<PveContract> active = LoadContracts(
                "c.GalaxyID = @GalaxyID AND c.PlayerID = @PlayerID AND c.State IN ('Accepted', 'Completed')",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } });

            return JsonConvert.SerializeObject(new { available, active });
        }

        public string AcceptContract(long galaxyID, Player player, Ship ship, long contractID, RequestIdentity identity = null)
        {
            string accessFailure = GetContractPortAccessFailure(galaxyID, player, ship, contractID);
            if (accessFailure != null) return accessFailure;

            string replayResponse = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "PVE_CONTRACT_ACCEPT", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE;
                }

                string sql = @"
                    IF (SELECT COUNT(*) FROM PveContract WITH (UPDLOCK, HOLDLOCK)
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND State = 'Accepted') >= @Maximum
                    BEGIN
                        SELECT -1;
                        RETURN;
                    END
                    IF EXISTS (
                        SELECT 1
                        FROM PveContract offeredContract
                        INNER JOIN PveContractObjective offeredObjective ON offeredObjective.ContractID = offeredContract.ContractID
                        INNER JOIN PveContract activeContract
                            ON activeContract.GalaxyID = offeredContract.GalaxyID
                            AND activeContract.PlayerID = @PlayerID
                            AND activeContract.State IN ('Accepted', 'Completed')
                        INNER JOIN PveContractObjective activeObjective
                            ON activeObjective.ContractID = activeContract.ContractID
                            AND activeObjective.ObjectiveType = offeredObjective.ObjectiveType
                            AND activeObjective.TargetID = offeredObjective.TargetID
                        WHERE offeredContract.ContractID = @ContractID
                            AND offeredContract.GalaxyID = @GalaxyID
                            AND offeredContract.PortID = @PortID
                            AND offeredContract.PlayerID IS NULL
                            AND offeredContract.State = 'Offered')
                    BEGIN
                        SELECT -2;
                        RETURN;
                    END
                    UPDATE PveContract
                    SET PlayerID = @PlayerID, State = 'Accepted', AcceptedDate = @Now
                    WHERE ContractID = @ContractID AND GalaxyID = @GalaxyID AND PortID = @PortID
                      AND PlayerID IS NULL AND State = 'Offered' AND ExpiryDate > @Now;
                    DECLARE @Rows INT = @@ROWCOUNT;
                    SELECT @Rows;";
                int result = Convert.ToInt32(db.ExecuteScalar(connection, transaction, sql, new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID }, { "@PortID", ship.currentPortID },
                    { "@ContractID", contractID }, { "@Maximum", MaximumAcceptedContracts }, { "@Now", DateTime.UtcNow }
                }));

                string localResponse = result == -1 ? "LIMIT_REACHED"
                    : result == -2 ? "DUPLICATE_OBJECTIVE"
                    : result == 1 ? ProtocolCodes.SUCCESS
                    : ProtocolCodes.FAILURE;
                
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });
            return replayResponse ?? response;
        }

        public string ClaimContract(long galaxyID, Player player, Ship ship, long contractID, RequestIdentity identity = null)
        {
            string accessFailure = GetContractPortAccessFailure(galaxyID, player, ship, contractID);
            if (accessFailure != null) return accessFailure;
            EvaluateContractsForPlayer(galaxyID, player.playerID);

            string replayResponse = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "PVE_CONTRACT_CLAIM", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE;
                }

                string sql = @"
                    DECLARE @Credits INT, @XP INT;
                    SELECT @Credits = RewardCredits, @XP = RewardXP
                    FROM PveContract WITH (UPDLOCK, HOLDLOCK)
                    WHERE ContractID = @ContractID AND GalaxyID = @GalaxyID AND PortID = @PortID
                      AND PlayerID = @PlayerID AND State = 'Completed';
                    IF @Credits IS NULL
                    BEGIN
                        SELECT 0;
                        RETURN;
                    END
                    UPDATE PveContract SET State = 'Claimed' WHERE ContractID = @ContractID;
                    UPDATE Player SET Experience = Experience + @XP WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;
                    UPDATE Ship SET Credits = Credits + @Credits
                    WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID AND OwningPlayerID = @PlayerID;
                    IF @@ROWCOUNT <> 1
                    BEGIN
                        SELECT 0;
                        RETURN;
                    END
                    SELECT 1;";
                int claimed = Convert.ToInt32(db.ExecuteScalar(connection, transaction, sql, new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID }, { "@PortID", ship.currentPortID },
                    { "@ShipID", ship.shipID }, { "@ContractID", contractID }
                }));

                string localResponse = claimed == 1 ? ProtocolCodes.SUCCESS : ProtocolCodes.FAILURE;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });
            if ((replayResponse ?? response) != ProtocolCodes.SUCCESS) return replayResponse ?? response;

            player.experience = Convert.ToInt64(db.ExecuteScalar("SELECT Experience FROM Player WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } }));
            ship.credits = Convert.ToInt64(db.ExecuteScalar("SELECT Credits FROM Ship WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@ShipID", ship.shipID } }));
            return ProtocolCodes.SUCCESS;
        }

        public string CancelContract(long galaxyID, Player player, Ship ship, long contractID, RequestIdentity identity = null)
        {
            string accessFailure = GetContractPortAccessFailure(galaxyID, player, ship, contractID);
            if (accessFailure != null) return accessFailure;
            
            string replayResponse = null;
            string response = EconomicLedgerService.ExecuteMutationWithRetry(db, (connection, transaction) =>
            {
                EconomicRequestClaim claim = EconomicLedgerService.TryClaimRequest(
                    db, connection, transaction, galaxyID, player.playerID, "PVE_CONTRACT_CANCEL", identity);
                if (!claim.ShouldExecute)
                {
                    replayResponse = claim.StoredResponse;
                    return ProtocolCodes.FAILURE;
                }

                string sql = @"
                    UPDATE PveContract SET State = 'Cancelled'
                    WHERE ContractID = @ContractID AND GalaxyID = @GalaxyID
                        AND PortID = @PortID AND PlayerID = @PlayerID AND State = 'Accepted';
                    DECLARE @Rows INT = @@ROWCOUNT;
                    SELECT @Rows;";
                int rows = Convert.ToInt32(db.ExecuteScalar(connection, transaction, sql, new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID },
                    { "@PortID", ship.currentPortID }, { "@ContractID", contractID }
                }));

                string localResponse = rows == 1 ? ProtocolCodes.SUCCESS : ProtocolCodes.FAILURE;
                EconomicLedgerService.CompleteRequest(db, connection, transaction, galaxyID, player.playerID, identity, localResponse);
                return localResponse;
            });
            return replayResponse ?? response;
        }

        private string GetContractPortAccessFailure(long galaxyID, Player player, Ship ship, long contractID)
        {
            if (!galaxyManager.portOps.CanAccessPveContractBoard(galaxyManager.galaxyOps.GetGalaxy(galaxyID), player, ship, ship?.currentPortID ?? 0)) return ProtocolCodes.FAILURE;

            DataTable portTable = db.ExecuteSQL(@"
                SELECT c.PortID
                FROM PveContract c
                WHERE c.ContractID = @ContractID AND c.GalaxyID = @GalaxyID",
                new Dictionary<string, object> { { "@ContractID", contractID }, { "@GalaxyID", galaxyID } });

            if (portTable.Rows.Count == 0 || portTable.Rows[0]["PortID"] == DBNull.Value) return ProtocolCodes.FAILURE;
            if (Convert.ToInt64(portTable.Rows[0]["PortID"]) == ship.currentPortID) return null;

            return ProtocolCodes.RETURN_TO_ISSUING_PORT;
        }

        private void CleanupExpiredOffers(long galaxyID)
        {
            string sql = @"SET XACT_ABORT ON; BEGIN TRANSACTION;
                DELETE PveContractObjective WHERE ContractID IN
                    (SELECT ContractID FROM PveContract WHERE GalaxyID = @GalaxyID
                        AND (PlayerID IS NULL OR State = 'Cancelled') AND ExpiryDate <= @Now);
                DELETE PveContract WHERE GalaxyID = @GalaxyID
                    AND (PlayerID IS NULL OR State = 'Cancelled') AND ExpiryDate <= @Now;
                COMMIT TRANSACTION;";
            db.ExecuteNonQuery(sql, new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@Now", DateTime.UtcNow } });
        }

        private List<PveContract> LoadContracts(string where, Dictionary<string, object> parameters)
        {
            DataTable table = db.ExecuteSQL(@"
                SELECT c.*, issuerPort.PortName AS IssuingPortName,
                    issuerPort.SectorNumber AS IssuingSectorNumber
                FROM PveContract c
                LEFT JOIN Port issuerPort
                    ON issuerPort.GalaxyID = c.GalaxyID
                    AND issuerPort.PortID = c.PortID
                WHERE " + where, parameters);
            List<PveContract> contracts = new List<PveContract>();
            foreach (DataRow row in table.Rows)
            {
                PveContract contract = PveContract.LoadPveContract(row);
                PopulateObjectives(contract);
                contracts.Add(contract);
            }
            return contracts;
        }

        private void PopulateObjectives(PveContract contract)
        {
            DataTable table = db.ExecuteSQL(@"
                SELECT objectiveRow.*, targetPlayer.PlayerName AS TargetName,
                    targetShip.CurrentSectorNumber AS TargetSectorNumber
                FROM PveContractObjective objectiveRow
                INNER JOIN PveContract contractRow ON contractRow.ContractID = objectiveRow.ContractID
                LEFT JOIN Player targetPlayer
                    ON targetPlayer.GalaxyID = contractRow.GalaxyID
                    AND targetPlayer.PlayerID = objectiveRow.TargetID
                    AND objectiveRow.ObjectiveType IN ('PirateKill', 'AlienKill')
                LEFT JOIN Ship targetShip
                    ON targetShip.GalaxyID = targetPlayer.GalaxyID
                    AND targetShip.ShipID = targetPlayer.CurrentShipID
                    AND targetShip.OwningPlayerID = targetPlayer.PlayerID
                WHERE objectiveRow.ContractID = @ContractID",
                new Dictionary<string, object> { { "@ContractID", contract.contractID } });
            foreach (DataRow row in table.Rows) contract.objectives.Add(PveContractObjective.LoadPveContractObjective(row));
        }

        private void GenerateContractsForPort(Galaxy galaxy, long portID)
        {
            int threatLevel = galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);
            if (threatLevel <= 0) return;
            Random random = new Random(unchecked((int)(DateTime.UtcNow.Ticks ^ portID)));
            for (int attempt = 0; attempt < ContractsPerPort; attempt++) GenerateRandomContract(galaxy.galaxyID, portID, threatLevel, random);
        }

        private void GenerateRandomContract(long galaxyID, long portID, int threatLevel, Random random)
        {
            int type = random.Next(3);
            int required = type == 0 ? (threatLevel >= 2 ? random.Next(3, 7) : random.Next(1, 4))
                : type == 1 ? (threatLevel >= 2 ? random.Next(2, 5) : random.Next(1, 3)) : 1;
            string objectiveType = type == 0 ? "PirateKill" : type == 1 ? "AlienKill" : "ObjectiveCleared";
            string title = type == 0 ? $"Bounty: Eliminate {required} Pirates" : type == 1 ? $"Threat Eradication: {required} Aliens" : "Strike Mission: Clear Objective";
            string description = type == 0 ? "Eliminate pirate ships for the local authorities." : type == 1 ? "Eliminate the specified number of alien ships." : "Destroy a hostile PvE installation.";
            long targetID = 0;
            if (type < 2 && random.Next(100) < 35)
            {
                object target = db.ExecuteScalar(
                    @"SELECT TOP 1 p.PlayerID FROM Player p
                      WHERE p.GalaxyID = @GalaxyID AND p.NPC = 1 AND p.IsAlien = @IsAlien
                        AND p.CurrentShipID > 0 AND p.PlayerName NOT LIKE '%Training Drone%' AND p.PlayerName NOT LIKE '%Test%'
                        AND EXISTS (SELECT 1 FROM Ship s WHERE s.GalaxyID = p.GalaxyID AND s.ShipID = p.CurrentShipID AND s.OwningPlayerID = p.PlayerID)
                      ORDER BY NEWID()",
                    new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@IsAlien", type == 1 } });
                if (target != null && target != DBNull.Value)
                {
                    targetID = Convert.ToInt64(target);
                    required = 1;
                    title = type == 0 ? "Targeted Bounty: Pirate Captain" : "Targeted Bounty: Alien Commander";
                    description = "Eliminate the specific hostile identified by this contract. Other kills do not count.";
                }
            }
            int credits = CalculateScaledContractReward(type == 0 ? 2000 : type == 1 ? 3500 : 15000, required, threatLevel);
            int xp = CalculateScaledContractReward(type == 0 ? 15 : type == 1 ? 25 : 150, required, threatLevel);
            if (required > 1)
            {
                description += $" Completion bonus: {Convert.ToInt32((required - 1) * AdditionalTargetRewardBonus * 100)}%.";
            }

            string sql = @"
                SET XACT_ABORT ON; BEGIN TRANSACTION;
                IF (SELECT COUNT(*) FROM PveContract WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID AND PortID = @PortID AND PlayerID IS NULL AND State = 'Offered' AND ExpiryDate > @Now) < @Desired
                BEGIN
                    INSERT PveContract (GalaxyID, PortID, PlayerID, ContractTitle, ContractDescription, RewardCredits, RewardXP, State, GeneratedDate, AcceptedDate, ExpiryDate)
                    VALUES (@GalaxyID, @PortID, NULL, @Title, @Description, @Credits, @XP, 'Offered', @Now, NULL, @Expiry);
                    DECLARE @ContractID BIGINT = SCOPE_IDENTITY();
                    INSERT PveContractObjective (ContractID, ObjectiveType, TargetID, RequiredAmount, CurrentAmount)
                    VALUES (@ContractID, @ObjectiveType, @TargetID, @Required, 0);
                END
                COMMIT TRANSACTION;";
            db.ExecuteNonQuery(sql, new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID }, { "@PortID", portID }, { "@Desired", ContractsPerPort }, { "@Now", DateTime.UtcNow },
                { "@Expiry", DateTime.UtcNow.AddHours(24) }, { "@Title", title }, { "@Description", description },
                { "@Credits", credits }, { "@XP", xp }, { "@ObjectiveType", objectiveType }, { "@TargetID", targetID }, { "@Required", required }
            });
        }

        public static int CalculateScaledContractReward(int rewardPerTarget, int requiredAmount, int threatLevel)
        {
            if (rewardPerTarget <= 0 || requiredAmount <= 0 || threatLevel <= 0)
            {
                return 0;
            }

            double completionMultiplier = 1.0 + ((requiredAmount - 1) * AdditionalTargetRewardBonus);
            double linearReward = (double)rewardPerTarget * requiredAmount * threatLevel;
            return Convert.ToInt32(Math.Round(
                linearReward * completionMultiplier,
                MidpointRounding.AwayFromZero));
        }

        private void EvaluateContractsForPlayer(long galaxyID, long playerID)
        {
            string sql = @"UPDATE c SET State = 'Completed' FROM PveContract c
                WHERE c.GalaxyID = @GalaxyID AND c.PlayerID = @PlayerID AND c.State = 'Accepted'
                AND EXISTS (SELECT 1 FROM PveContractObjective o WHERE o.ContractID = c.ContractID)
                AND NOT EXISTS (SELECT 1 FROM PveContractObjective o WHERE o.ContractID = c.ContractID AND o.CurrentAmount < o.RequiredAmount);";
            db.ExecuteNonQuery(sql, new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", playerID } });
        }

        public string GetCorporationObjectives(long galaxyID, Player player)
        {
            if (player == null || player.corporationID <= 0) return ProtocolCodes.FAILURE;

            long corporationID = player.corporationID;
            EnsureCorporationObjectives(galaxyID, corporationID);

            // Load objectives and contributions
            DataTable objTable = db.ExecuteSQL(@"
                SELECT * FROM PveCorporationObjective
                WHERE GalaxyID = @GalaxyID AND CorporationID = @CorporationID AND ExpiryDate > @Now AND State IN ('Active', 'Completed')",
                new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@CorporationID", corporationID },
                    { "@Now", DateTime.UtcNow }
                });

            List<PveCorporationObjective> objectives = new List<PveCorporationObjective>();
            foreach (DataRow row in objTable.Rows)
            {
                PveCorporationObjective obj = PveCorporationObjective.LoadPveCorporationObjective(row);

                // Load contributions
                DataTable contribTable = db.ExecuteSQL(@"
                    SELECT c.*, p.PlayerName
                    FROM PveCorporationContribution c
                    JOIN Player p ON c.PlayerID = p.PlayerID
                    WHERE c.ObjectiveID = @ObjectiveID",
                    new Dictionary<string, object> { { "@ObjectiveID", obj.objectiveID } });

                foreach (DataRow contribRow in contribTable.Rows)
                {
                    obj.contributions.Add(PveCorporationContribution.LoadPveCorporationContribution(contribRow));
                }

                objectives.Add(obj);
            }

            return JsonConvert.SerializeObject(objectives);
        }

        public void EnsureCorporationObjectives(long galaxyID, long corporationID)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            int threatLevel = galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);
            if (corporationID <= 0 || threatLevel <= 0) return;

            db.ExecuteNonQuery(@"
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                EXEC sp_getapplock @Resource = @LockName, @LockMode = 'Exclusive', @LockOwner = 'Transaction';

                DELETE c FROM PveCorporationContribution c
                INNER JOIN PveCorporationObjective o ON o.ObjectiveID = c.ObjectiveID
                WHERE o.GalaxyID = @GalaxyID AND o.CorporationID = @CorporationID
                  AND (o.ExpiryDate <= @Now OR (o.State = 'Completed' AND NOT EXISTS (
                      SELECT 1 FROM PveCorporationContribution pending
                      WHERE pending.ObjectiveID = o.ObjectiveID AND pending.RewardClaimed = 0)));
                DELETE o FROM PveCorporationObjective o
                WHERE o.GalaxyID = @GalaxyID AND o.CorporationID = @CorporationID
                  AND (o.ExpiryDate <= @Now OR (o.State = 'Completed' AND NOT EXISTS (
                      SELECT 1 FROM PveCorporationContribution pending
                      WHERE pending.ObjectiveID = o.ObjectiveID AND pending.RewardClaimed = 0)));

                DECLARE @ActiveCount INT;
                SELECT @ActiveCount = COUNT(*) FROM PveCorporationObjective WITH (UPDLOCK, HOLDLOCK)
                WHERE GalaxyID = @GalaxyID AND CorporationID = @CorporationID
                  AND State = 'Active' AND ExpiryDate > @Now;

                WHILE @ActiveCount < 3
                BEGIN
                    DECLARE @Type INT = ABS(CHECKSUM(NEWID())) % 3;
                    DECLARE @Required INT;
                    SET @Required = CASE @Type
                        WHEN 0 THEN CASE WHEN @ThreatLevel >= 2 THEN 15 + ABS(CHECKSUM(NEWID())) % 16 ELSE 5 + ABS(CHECKSUM(NEWID())) % 11 END
                        WHEN 1 THEN CASE WHEN @ThreatLevel >= 2 THEN 10 + ABS(CHECKSUM(NEWID())) % 11 ELSE 3 + ABS(CHECKSUM(NEWID())) % 8 END
                        ELSE CASE WHEN @ThreatLevel >= 2 THEN 3 + ABS(CHECKSUM(NEWID())) % 4 ELSE 1 + ABS(CHECKSUM(NEWID())) % 3 END
                    END;
                    DECLARE @ObjectiveType NVARCHAR(50) = CASE @Type WHEN 0 THEN 'PirateKill' WHEN 1 THEN 'AlienKill' ELSE 'ObjectiveCleared' END;
                    DECLARE @Title NVARCHAR(100) = CASE @Type
                        WHEN 0 THEN CONCAT('Corp Bounty: Eliminate ', @Required, ' Pirates')
                        WHEN 1 THEN CONCAT('Corp Threat Eradication: ', @Required, ' Aliens')
                        ELSE CONCAT('Corp Strike Mission: Clear ', @Required, ' Hostile Installations') END;
                    DECLARE @Description NVARCHAR(500) = CASE @Type
                        WHEN 0 THEN 'Eliminate pirate ships across the galaxy as a corporation.'
                        WHEN 1 THEN 'Eliminate alien ships as a corporation.'
                        ELSE 'Destroy hostile PvE installations as a corporation.' END;
                    DECLARE @Credits INT = @Required * CASE @Type WHEN 0 THEN 5000 WHEN 1 THEN 8000 ELSE 25000 END * @ThreatLevel;
                    DECLARE @XP INT = @Required * CASE @Type WHEN 0 THEN 30 WHEN 1 THEN 50 ELSE 250 END * @ThreatLevel;

                    INSERT INTO PveCorporationObjective
                        (GalaxyID, CorporationID, ObjectiveTitle, ObjectiveDescription, ObjectiveType, TargetID,
                         RequiredAmount, CurrentAmount, RewardCredits, RewardXP, State, GeneratedDate, ExpiryDate)
                    VALUES
                        (@GalaxyID, @CorporationID, @Title, @Description, @ObjectiveType, 0,
                         @Required, 0, @Credits, @XP, 'Active', @Now, DATEADD(hour, 48, @Now));
                    SET @ActiveCount = @ActiveCount + 1;
                END
                COMMIT TRANSACTION;",
                new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@CorporationID", corporationID },
                    { "@ThreatLevel", threatLevel },
                    { "@Now", DateTime.UtcNow },
                    { "@LockName", "PveCorporationObjectives:" + galaxyID + ":" + corporationID }
                });
        }

        public string ClaimCorporationObjective(long galaxyID, Player player, Ship ship, long objectiveID)
        {
            if (player == null || ship == null || player.corporationID <= 0) return ProtocolCodes.FAILURE;

            string sql = @"
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;

                DECLARE @RequiredAmount INT, @RewardCredits INT, @RewardXP INT, @State NVARCHAR(20);
                SELECT @RequiredAmount = RequiredAmount, @RewardCredits = RewardCredits, @RewardXP = RewardXP, @State = State
                FROM PveCorporationObjective WITH (UPDLOCK, HOLDLOCK)
                WHERE ObjectiveID = @ObjectiveID AND GalaxyID = @GalaxyID AND CorporationID = @CorporationID
                  AND ExpiryDate > @Now;

                IF @State IS NULL OR @State <> 'Completed'
                BEGIN
                    ROLLBACK TRANSACTION;
                    SELECT 0;
                    RETURN;
                END

                DECLARE @ContributionAmount INT, @RewardClaimed BIT;
                SELECT @ContributionAmount = ContributionAmount, @RewardClaimed = RewardClaimed
                FROM PveCorporationContribution WITH (UPDLOCK, HOLDLOCK)
                WHERE ObjectiveID = @ObjectiveID AND PlayerID = @PlayerID;

                IF @ContributionAmount IS NULL OR @ContributionAmount <= 0 OR @RewardClaimed = 1
                BEGIN
                    ROLLBACK TRANSACTION;
                    SELECT 0;
                    RETURN;
                END

                -- Calculate proportional shares
                DECLARE @CreditsShare INT, @XPShare INT;
                SET @CreditsShare = CAST(CAST(@ContributionAmount AS BIGINT) * @RewardCredits / @RequiredAmount AS INT);
                SET @XPShare = CAST(CAST(@ContributionAmount AS BIGINT) * @RewardXP / @RequiredAmount AS INT);

                UPDATE PveCorporationContribution
                SET RewardClaimed = 1
                WHERE ObjectiveID = @ObjectiveID AND PlayerID = @PlayerID;

                UPDATE Player SET Experience = Experience + @XPShare
                WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

                UPDATE Ship SET Credits = Credits + @CreditsShare
                WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID AND OwningPlayerID = @PlayerID;

                IF @@ROWCOUNT <> 1
                BEGIN
                    ROLLBACK TRANSACTION;
                    SELECT 0;
                    RETURN;
                END

                COMMIT TRANSACTION;
                SELECT 1;";

            int claimed = Convert.ToInt32(db.ExecuteScalar(sql, new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@CorporationID", player.corporationID },
                { "@PlayerID", player.playerID },
                { "@ShipID", ship.shipID },
                { "@ObjectiveID", objectiveID },
                { "@Now", DateTime.UtcNow }
            }));

            if (claimed != 1) return ProtocolCodes.FAILURE;

            player.experience = Convert.ToInt64(db.ExecuteScalar("SELECT Experience FROM Player WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } }));
            ship.credits = Convert.ToInt64(db.ExecuteScalar("SELECT Credits FROM Ship WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID",
                new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@ShipID", ship.shipID } }));

            return ProtocolCodes.SUCCESS;
        }
    }
}
