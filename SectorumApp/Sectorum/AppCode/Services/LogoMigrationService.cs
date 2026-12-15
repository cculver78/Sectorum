using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using Sectorum.Database;

namespace Sectorum.Services
{
    /// <summary>
    /// Housekeeping processor for cloned legacy corporation logo files.
    /// Ensures that each cloned scoped logo database record receives its own physical copy
    /// of the original image file and retries queue entries whose source file is not ready.
    /// </summary>
    public static class LogoMigrationService
    {
        public static void ProcessPendingLogoFileCopies()
        {
            try
            {
                DatabaseHelper db = new DatabaseHelper();
                DataTable dt = db.ExecuteSQL("SELECT QueueID, SourceFileKey, TargetFileKey FROM dbo.LogoFileMigrationQueue WHERE Copied = 0");

                if (dt.Rows.Count == 0)
                    return;

                string logoDir = Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "CorporationLogos");
                if (!Directory.Exists(logoDir))
                {
                    Directory.CreateDirectory(logoDir);
                }

                foreach (DataRow row in dt.Rows)
                {
                    long queueId = (long)row["QueueID"];
                    string sourceKey = (string)row["SourceFileKey"];
                    string targetKey = (string)row["TargetFileKey"];

                    string srcPath = Path.Combine(logoDir, sourceKey + ".png");
                    string dstPath = Path.Combine(logoDir, targetKey + ".png");

                    try
                    {
                        if (!File.Exists(dstPath))
                        {
                            if (!File.Exists(srcPath))
                            {
                                SectorumApp.Instance.logToDisk($"LogoMigrationService: Source file {sourceKey}.png is missing; QueueID {queueId} remains pending.");
                                continue;
                            }

                            File.Copy(srcPath, dstPath, overwrite: true);
                        }

                        if (File.Exists(dstPath))
                        {
                            db.ExecuteNonQuery("UPDATE dbo.LogoFileMigrationQueue SET Copied = 1 WHERE QueueID = @QueueID", new Dictionary<string, object>
                            {
                                { "@QueueID", queueId }
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        SectorumApp.Instance.logToDisk($"LogoMigrationService: Failed copying {sourceKey} to {targetKey} (QueueID {queueId}): {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"LogoMigrationService.ProcessPendingLogoFileCopies error: {ex.Message}");
            }
        }
    }
}
