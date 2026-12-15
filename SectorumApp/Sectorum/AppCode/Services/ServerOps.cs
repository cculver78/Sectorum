using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Web;
using System.Web.Helpers;
using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum;

namespace Sectorum.Services
{
    public class ServerOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public ServerOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public Dictionary<string, string> GetServerProperties()
        {
            if (app.properties == null)
            {
                app.properties = new Dictionary<string, string>();

                DataTable dt = db.ExecuteStoredProcedure("GetServerProperties", new Dictionary<String, dynamic>() { });

                foreach (DataRow row in dt.Rows)
                {
                    string propName = (string)row["PropName"];
                    string propValue = (string)row["PropValue"];

                    app.properties[propName] = propValue;
                }
            }

            return app.properties;
        }

        public void SetServerProperty(String propName, string propValue)
        {
            if (app.properties == null)
            {
                GetServerProperties();
            }

            db.ExecuteStoredProcedure("SaveServerProperty", new Dictionary<String, dynamic>() {
                { "@PropName", propName },
                { "@PropValue", propValue },
            });

            app.properties[propName] = propValue;
        }

        public String UpdateServerStatus(bool locked, bool closed, String textMessage, String alertMessage, SectorumUser user)
        {
            SetServerProperty("locked", locked ? "1" : "0");
            SetServerProperty("closed", closed ? "1" : "0");
            SetServerProperty("textMessage", textMessage ?? "");
            SetServerProperty("alertMessage", alertMessage ?? "");

            return ProtocolCodes.SUCCESS;
        }

        public String GetServerStatus()
        {
            GetServerProperties();
            return JsonConvert.SerializeObject(app.properties);
        }


        public void EnsureRoadmapVotesTable()
        {
            String sql = @"
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='RoadmapVotes' AND xtype='U')
                CREATE TABLE [dbo].[RoadmapVotes](
                    [VoteID] [bigint] IDENTITY(1,1) NOT NULL,
                    [UserID] [bigint] NOT NULL,
                    [Topic] [nvarchar](255) NOT NULL,
                    [CreatedDate] [datetime] NOT NULL DEFAULT (getdate()),
                 CONSTRAINT [PK_RoadmapVotes] PRIMARY KEY CLUSTERED 
                (
                    [VoteID] ASC
                )WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
                ) ON [PRIMARY]
            ";

            db.ExecuteNonQuery(sql);
        }

        public String LogRoadmapVote(String topic, SectorumUser user)
        {
            if (topic == null || topic.IsNullOrWhiteSpace())
            {
                return ProtocolCodes.FAILURE;
            }

            EnsureRoadmapVotesTable();

            DataTable dt = db.ExecuteSQL("SELECT * FROM RoadmapVotes WHERE UserID=@UserID AND Topic=@Topic", new Dictionary<String, object>() {
                { "@UserID", user.userID },
                { "@Topic", topic }
            });

            if (dt.Rows.Count > 0)
            {
                return ProtocolCodes.ALREADY_VOTED;
            }

            // log the vote in our new table
            db.ExecuteNonQuery("INSERT INTO RoadmapVotes (UserID, Topic) VALUES (@UserID, @Topic)", new Dictionary<String, object>() {
                { "@UserID", user.userID },
                { "@Topic", topic }
            });

            // log the vote in the old sp (so the counts still work for now - eventually we can deprecate this)
            db.ExecuteStoredProcedure("LogRoadmapVote", new Dictionary<string, dynamic> {
                { "@Topic", topic },
            });

            return ProtocolCodes.SUCCESS;
        }

        public String GetRoadmapVotes(SectorumUser user)
        {
            EnsureRoadmapVotesTable();

            DataTable dt = db.ExecuteSQL("SELECT Topic FROM RoadmapVotes WHERE UserID=@UserID", new Dictionary<String, object>() {
                { "@UserID", user.userID }
            });
            List<String> topics = new List<string>();

            foreach (DataRow row in dt.Rows)
            {
                topics.Add((String)row["Topic"]);
            }

            return JsonConvert.SerializeObject(topics);
        }

        public String PostFeedback(long galaxyID, String feedback, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (feedback == null || feedback.IsNullOrWhiteSpace() || feedback.Trim().Length > 2500)
            {
                return ProtocolCodes.FAILURE;
            }
            feedback = feedback.Trim();

            db.ExecuteStoredProcedure("PostFeedback", new Dictionary<string, dynamic> {
                { "@UserID", user.userID },
                { "@LoginID", user.loginID },
                { "@GalaxyID", galaxyID },
                { "@PlayerID", player != null ? player.playerID : 0 },
                { "@Feedback", feedback },
            });

            Ship currentShip = player?.CurrentShip;
            string playerName = player?.playerName ?? "Unknown Player";
            bool playerInOuterRim = player?.locationType == LocationType.OuterRim;
            int sectorNumber = playerInOuterRim
                ? player.currentOuterRimSectorNumber ?? 0
                : player?.currentSectorNumber ?? 0;
            string shipName = currentShip?.shipName ?? "Unknown Ship";
            long shipId = currentShip?.shipID ?? 0;
            string galaxyName = galaxyManager.galaxyOps.GetGalaxy(galaxyID)?.galaxyName ?? "Unknown Galaxy";
            string playerLocation = playerInOuterRim
                ? $"Outer Rim region {player.currentOuterRimRegionID?.ToString() ?? "unknown"}, local sector {player.currentOuterRimSectorNumber?.ToString() ?? "unknown"}"
                : $"Core sector {player?.currentSectorNumber?.ToString() ?? "unknown"}";
            string shipLocation = currentShip == null
                ? "Unknown"
                : currentShip.locationType == LocationType.OuterRim
                    ? $"Outer Rim region {currentShip.currentOuterRimRegionID?.ToString() ?? "unknown"}, local sector {currentShip.currentOuterRimSectorNumber?.ToString() ?? "unknown"}"
                    : $"Core sector {currentShip.currentSectorNumber?.ToString() ?? "unknown"}";
            string gameSnapshot = player == null
                ? "No active player character was found for this galaxy."
                : $"Player ID: {player.playerID}\nLevel: {player.currentLevel}\nExperience: {player.experience}\nTurns: {player.turnsLeft}\nLocation: {playerLocation}\nShip class: {currentShip?.shipClassKey ?? "Unknown"}\nShip location: {shipLocation}";

            // Send email notification
            try
            {
                EmailService.SendFeedbackEmail(feedback, user.loginID, user.email, user.emailVerified, galaxyID, galaxyName, playerName, sectorNumber, shipId, shipName, gameSnapshot);
            }
            catch (Exception ex)
            {
                // Log email failure but don't fail the feedback submission
                LogError(galaxyID, user.userID, player != null ? player.playerID : 0, "PostFeedback_EmailNotification", feedback, ex.Message, ex.StackTrace);
            }

            return ProtocolCodes.SUCCESS;
        }

        public String GetFeedback()
        {
            DataTable dt = db.ExecuteStoredProcedure("GetFeedback", new Dictionary<string, dynamic> {});

            return JsonConvert.SerializeObject(dt);
        }

        public String DeleteFeedback(long feedbackID)
        {
            db.ExecuteStoredProcedure("DeleteFeedback", new Dictionary<string, dynamic> { { "@FeedbackID", feedbackID } });

            return ProtocolCodes.SUCCESS;
        }
    }
}
