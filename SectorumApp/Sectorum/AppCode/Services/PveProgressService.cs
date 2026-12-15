using System;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class PveProgressService : SectorumService
    {
        private readonly GalaxyManager galaxyManager;

        public PveProgressService(GalaxyManager gm) : base()
        {
            this.galaxyManager = gm;
        }

        public void RecordEvent(long galaxyID, Player player, string eventType, long targetID, int sectorNumber, int amount, int threatTier)
        {
            if (player == null || player.playerID <= 0 || amount <= 0) return;

            string columnName = null;
            if (eventType == "PirateKill")
            {
                columnName = "PirateKills";
            }
            else if (eventType == "AlienKill")
            {
                columnName = "AlienKills";
            }
            // Note: PvePlayerStats.ObjectivesCleared is already updated directly within the atomic SQL transaction of PveObjectiveService.DamageAndClearObjective.
            // Bypassing here prevents double-counting, while still allowing contract updates and regional escalation tracking.

            string sql = "";
            if (columnName != null)
            {
                sql = $@"
                    SET XACT_ABORT ON;
                    BEGIN TRANSACTION;

                    UPDATE PvePlayerStats WITH (UPDLOCK, HOLDLOCK)
                    SET {columnName} = {columnName} + @Amount
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

                    IF @@ROWCOUNT = 0
                        INSERT INTO PvePlayerStats (GalaxyID, PlayerID, {columnName})
                        VALUES (@GalaxyID, @PlayerID, @Amount);

                    COMMIT TRANSACTION;";
            }

            if (!string.IsNullOrEmpty(sql))
            {
                var p = new System.Collections.Generic.Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                    { "@Amount", amount }
                };
                db.ExecuteNonQuery(sql, p);
            }

            string contractSql = @"
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                UPDATE o SET CurrentAmount = CASE
                    WHEN o.CurrentAmount + @Amount > o.RequiredAmount THEN o.RequiredAmount
                    ELSE o.CurrentAmount + @Amount END
                FROM PveContractObjective o
                INNER JOIN PveContract c ON c.ContractID = o.ContractID
                WHERE o.ObjectiveType = @EventType AND (o.TargetID = 0 OR o.TargetID = @TargetID)
                  AND c.GalaxyID = @GalaxyID AND c.PlayerID = @PlayerID AND c.State = 'Accepted';
                UPDATE c SET State = 'Completed' FROM PveContract c
                WHERE c.GalaxyID = @GalaxyID AND c.PlayerID = @PlayerID AND c.State = 'Accepted'
                  AND EXISTS (SELECT 1 FROM PveContractObjective o WHERE o.ContractID = c.ContractID)
                  AND NOT EXISTS (SELECT 1 FROM PveContractObjective o WHERE o.ContractID = c.ContractID AND o.CurrentAmount < o.RequiredAmount);
                COMMIT TRANSACTION;";

            db.ExecuteNonQuery(contractSql, new System.Collections.Generic.Dictionary<string, object>
            {
                { "@Amount", amount },
                { "@EventType", eventType },
                { "@TargetID", targetID },
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player.playerID }
            });

            // Phase 3: implement regional escalation points
            if (eventType == "PirateKill" || eventType == "AlienKill" || eventType == "ObjectiveCleared" || eventType == "ObjectiveDamaged")
            {
                Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
                if (sector != null)
                {
                    int boxID = sector.galaxyBoxID;
                    Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
                    double maxEsc = Math.Max(0.0, galaxy.GetDoubleProperty("pveRegionalEscalationMax", 10.0));
                    double points = 0.0;
                    if (eventType == "ObjectiveCleared")
                    {
                        points = galaxy.GetDoubleProperty("pveRegionalEscalationClearPoints", 5.0);
                    }
                    else if (eventType == "ObjectiveDamaged")
                    {
                        double pointsPerHundredDamage = galaxy.GetDoubleProperty("pveRegionalEscalationDamagePoints", 0.5);
                        points = pointsPerHundredDamage * amount / 100.0;
                    }
                    else
                    {
                        points = galaxy.GetDoubleProperty("pveRegionalEscalationKillPoints", 1.0);
                    }

                    if (points > 0)
                    {
                        string escalationSql = @"
                            SET XACT_ABORT ON;
                            BEGIN TRANSACTION;
                            UPDATE PveRegionalEscalation WITH (UPDLOCK, HOLDLOCK)
                            SET EscalationValue = CASE
                                WHEN EscalationValue + @Points > @MaxEsc THEN @MaxEsc
                                ELSE EscalationValue + @Points END,
                                LastUpdated = GETDATE()
                            WHERE GalaxyID = @GalaxyID AND GalaxyBoxID = @GalaxyBoxID;

                            IF @@ROWCOUNT = 0
                                INSERT INTO PveRegionalEscalation (GalaxyID, GalaxyBoxID, EscalationValue, LastUpdated)
                                VALUES (@GalaxyID, @GalaxyBoxID,
                                    CASE WHEN @Points > @MaxEsc THEN @MaxEsc ELSE @Points END, GETDATE());
                            COMMIT TRANSACTION;";

                        db.ExecuteNonQuery(escalationSql, new System.Collections.Generic.Dictionary<string, object>
                        {
                            { "@GalaxyID", galaxyID },
                            { "@GalaxyBoxID", boxID },
                            { "@Points", points },
                            { "@MaxEsc", maxEsc }
                        });
                    }
                }
            }

            // Phase 4: Corporation PvE objectives progress and anti-farming check
            if (player.corporationID > 0 && (eventType == "PirateKill" || eventType == "AlienKill" || eventType == "ObjectiveCleared"))
            {
                galaxyManager.pveContractService.EnsureCorporationObjectives(galaxyID, player.corporationID);
                UpdateCorporationProgress(galaxyID, player, eventType, sectorNumber, amount);
            }
        }

        private void UpdateCorporationProgress(long galaxyID, Player player, string eventType, int sectorNumber, int amount)
        {
            System.Data.DataTable dt = db.ExecuteSQL(@"
                SELECT ObjectiveID
                FROM PveCorporationObjective
                WHERE GalaxyID = @GalaxyID AND CorporationID = @CorporationID AND State = 'Active' AND ObjectiveType = @ObjectiveType AND ExpiryDate > @Now",
                new System.Collections.Generic.Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@CorporationID", player.corporationID },
                    { "@ObjectiveType", eventType },
                    { "@Now", DateTime.UtcNow }
                });

            foreach (System.Data.DataRow row in dt.Rows)
            {
                long objectiveID = (long)row["ObjectiveID"];
                string sql = @"
                    SET XACT_ABORT ON;
                    BEGIN TRANSACTION;

                    DECLARE @RequiredAmount INT, @CurrentAmount INT;
                    SELECT @RequiredAmount = RequiredAmount, @CurrentAmount = CurrentAmount
                    FROM PveCorporationObjective WITH (UPDLOCK, HOLDLOCK)
                    WHERE ObjectiveID = @ObjectiveID AND GalaxyID = @GalaxyID
                      AND CorporationID = @CorporationID AND State = 'Active'
                      AND ObjectiveType = @ObjectiveType AND ExpiryDate > @Now;

                    IF @RequiredAmount IS NULL
                    BEGIN
                        COMMIT TRANSACTION;
                        RETURN;
                    END

                    DECLARE @Sectors NVARCHAR(1000) = '';
                    SELECT @Sectors = ContributedSectors
                    FROM PveCorporationContribution WITH (UPDLOCK, HOLDLOCK)
                    WHERE ObjectiveID = @ObjectiveID AND PlayerID = @PlayerID;

                    DECLARE @SectorToken NVARCHAR(30) = CONCAT(',', @SectorNumber, ',');
                    DECLARE @SectorCount INT = (LEN(@Sectors) - LEN(REPLACE(@Sectors, @SectorToken, ''))) / LEN(@SectorToken);
                    IF @SectorCount >= 3
                    BEGIN
                        COMMIT TRANSACTION;
                        RETURN;
                    END

                    DECLARE @AppliedAmount INT = CASE
                        WHEN @Amount > @RequiredAmount - @CurrentAmount THEN @RequiredAmount - @CurrentAmount
                        ELSE @Amount END;
                    DECLARE @NewSectors NVARCHAR(1000) = CONCAT(@Sectors, @SectorToken);

                    IF EXISTS (SELECT 1 FROM PveCorporationContribution WHERE ObjectiveID = @ObjectiveID AND PlayerID = @PlayerID)
                        UPDATE PveCorporationContribution
                        SET ContributionAmount = ContributionAmount + @AppliedAmount,
                            ContributedSectors = @NewSectors
                        WHERE ObjectiveID = @ObjectiveID AND PlayerID = @PlayerID;
                    ELSE
                        INSERT INTO PveCorporationContribution (ObjectiveID, PlayerID, ContributionAmount, ContributedSectors, RewardClaimed)
                        VALUES (@ObjectiveID, @PlayerID, @AppliedAmount, @NewSectors, 0);

                    UPDATE PveCorporationObjective
                    SET CurrentAmount = CurrentAmount + @AppliedAmount,
                        State = CASE WHEN CurrentAmount + @AppliedAmount >= RequiredAmount THEN 'Completed' ELSE State END,
                        ExpiryDate = CASE WHEN CurrentAmount + @AppliedAmount >= RequiredAmount
                            THEN DATEADD(hour, 48, @Now) ELSE ExpiryDate END
                    WHERE ObjectiveID = @ObjectiveID;
                    COMMIT TRANSACTION;";

                db.ExecuteNonQuery(sql, new System.Collections.Generic.Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@CorporationID", player.corporationID },
                    { "@ObjectiveID", objectiveID },
                    { "@PlayerID", player.playerID },
                    { "@ObjectiveType", eventType },
                    { "@SectorNumber", sectorNumber },
                    { "@Amount", amount },
                    { "@Now", DateTime.UtcNow }
                });
            }

            galaxyManager.pveContractService.EnsureCorporationObjectives(galaxyID, player.corporationID);
        }
    }
}
