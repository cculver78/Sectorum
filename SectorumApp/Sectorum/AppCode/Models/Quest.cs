using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Data;
using System.Linq;
using System.Web;
using Sectorum.Util;

namespace Sectorum.Models
{
    public class Quest : Entity, ICloneable
    {
        public long questID = 0;
        public long galaxyID = 0;
        public long playerID = 0;
        public string questKey = "";
        public string questName = "";
        public string questImage = "";
        public int questType = 0;
        public DateTime createDate;
        public bool accepted = false;
        public bool completed = false;
        public int xp = 0;
        public int alignment = 0;
        public string description = "";
        public String inProgressDescription = "";
        public String completedDescription = "";
        public string reward = "";
        public int difficultyLevel = 0;
        public string startLocation = "";
        public string endLocation = "";
        public int requiredLevel = 0;
        public string questData = "";

        public Quest() : base()
        {
        }

        public static Quest LoadQuest(DataRow row)
        {
            Quest quest = new Quest();

            quest.questID = (long)row["QuestID"];
            quest.galaxyID = (long)row["GalaxyID"];
            quest.playerID = (long)row["PlayerID"];
            quest.questKey = (string)row["QuestKey"];
            quest.questName = (string)row["QuestName"];
            quest.questImage = (string)row["QuestImage"];
            quest.questType = (int)row["QuestType"];  // 0 = normal, 1 = tutorial, 2 = planet, 3 = port, 4 = ship, 5 = trading, 6 = galaxy, 7 = corporation, 8 = bounty, 9 = exploration, 10 = mission
            quest.createDate = (DateTime)row["CreateDate"];
            quest.active = (bool)row["Active"];
            quest.accepted = (bool)row["Accepted"];
            quest.completed = (bool)row["Completed"];
            quest.xp = (int)row["XP"];
            quest.alignment = (int)row["Alignment"];
            quest.description = (string)row["Description"];
            quest.inProgressDescription = row["InProgressDescription"] == DBNull.Value ? "" : (string)row["InProgressDescription"];
            quest.completedDescription = row["CompletedDescription"] == DBNull.Value ? "" : (string)row["CompletedDescription"];
            quest.reward = (string)row["Reward"];
            quest.difficultyLevel = (int)row["DifficultyLevel"];
            quest.startLocation = row["StartLocation"] == DBNull.Value ? "" : (string)row["StartLocation"];
            quest.endLocation = row["EndLocation"] == DBNull.Value ? "" : (string)row["EndLocation"];
            quest.requiredLevel = (int)row["RequiredLevel"];
            quest.questData = (string)row["questData"];

            return quest;
        }

        public static void SaveQuest(Quest quest)
        {
            SaveQuest(quest, null, null);
        }

        public static void SaveQuest(Quest quest, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@QuestID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = quest.questID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", quest.galaxyID },
                { "@PlayerID", quest.playerID },
                { "@QuestKey", quest.questKey },
                { "@QuestName", quest.questName },
                { "@QuestImage", quest.questImage },
                { "@QuestType", quest.questType },
                { "@CreateDate", quest.createDate },
                { "@Active", quest.active },
                { "@Accepted", quest.accepted },
                { "@Completed", quest.completed },
                { "@XP", quest.xp },
                { "@Alignment", quest.alignment },
                { "@Description", StringUtil.UndoStrongEscape(quest.description) },
                { "@InProgressDescription", StringUtil.UndoStrongEscape(quest.inProgressDescription) },
                { "@CompletedDescription", StringUtil.UndoStrongEscape(quest.completedDescription) },
                { "@Reward", quest.reward },
                { "@DifficultyLevel", quest.difficultyLevel },
                { "@StartLocation", quest.startLocation },
                { "@EndLocation", quest.endLocation },
                { "@RequiredLevel", quest.requiredLevel },
                { "@QuestData", quest.questData },
            };
            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SaveQuest", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SaveQuest", parameters, outputParameters);
            }

            if (quest.questID == 0)
            {
                quest.questID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            Quest quest = (Quest)this.MemberwiseClone();

            return quest;
        }

        public void PrepareForSerialization()
        {
            description = StringUtil.StrongEscape(description, false);
            inProgressDescription = StringUtil.StrongEscape(inProgressDescription, false);
            completedDescription = StringUtil.StrongEscape(completedDescription, false);
            reward = StringUtil.StrongEscape(reward, false);
            
        }
    }
}
