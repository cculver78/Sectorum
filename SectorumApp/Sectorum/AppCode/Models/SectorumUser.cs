using Antlr.Runtime.Misc;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using System.Web.UI.WebControls;

namespace Sectorum.Models
{
    public class SectorumUser : Entity, ICloneable
    {
        public long userID = 0;
        public String loginID = "";
        public String password = "";
        public bool isAdmin = false;
        public bool isSuperAdmin = false;
        public String securityQuestion = "";
        public String securityAnswer = "";
        public String seed = "";
        public String userLogonMessage = "";

        public bool premiumMember = false;
        public DateTime premiumMemberStartDate = DateTime.Parse("1/1/2000");
        public DateTime premiumMemberEndDate = DateTime.Parse("1/1/2000");
        public bool adBlockEnabled = false;
        public DateTime adBlockStartDate = DateTime.Parse("1/1/2000");
        public DateTime adBlockEndDate = DateTime.Parse("1/1/2000");

        public String email = "";
        public bool emailVerified = false;
        public String emailVerificationToken = "";
        [JsonIgnore]
        public String googleSubject = "";


        // these are loaded at runtime, not stored in database
        public String sessionGUID = "";
        public string selectedTheme = "dark_electric";

        [JsonIgnore]
        public DateTime lastLoginDate = DateTime.Parse("1/1/2000");

        [JsonIgnore]
        public String lastLoginIP = "";
        public List<long> galaxies = new List<long>();

        public SectorumUser() : base()
        {
        }

        public static SectorumUser LoadUser(DataRow row)
        {
            SectorumUser user = new SectorumUser();
            user.userID = (long)row["UserID"];
            user.loginID = (string)row["LoginID"];
            user.password = (string)row["Password"];
            user.isAdmin = (bool)row["IsAdmin"];
            user.isSuperAdmin = (bool)row["IsSuperAdmin"];
            user.sessionGUID = row["SessionGUID"] != DBNull.Value ? (string)row["SessionGUID"] : "";
            user.lastLoginDate = row["LastLoginDate"] != DBNull.Value ? (DateTime)row["LastLoginDate"] : DateTime.Parse("1/1/2000");
            user.lastLoginIP = row["LastLoginIP"] != DBNull.Value ? (string)row["LastLoginIP"] : "";
            user.securityQuestion = (string)row["SecurityQuestion"];
            user.securityAnswer = (string)row["SecurityAnswer"];
            user.seed = (string)row["Seed"];
            user.userLogonMessage = (string)row["UserLogonMessage"];
            user.premiumMember = (bool)row["PremiumMember"];
            user.premiumMemberStartDate = (DateTime)row["PremiumMemberStartDate"];
            user.premiumMemberEndDate = (DateTime)row["PremiumMemberEndDate"];
            user.adBlockEnabled = (bool)row["AdBlockEnabled"];
            user.adBlockStartDate = (DateTime)row["AdBlockStartDate"];
            user.adBlockEndDate = (DateTime)row["AdBlockEndDate"];
            user.email = (String)row["Email"];
            user.emailVerified = (bool)row["EmailVerified"];
            user.emailVerificationToken = row.Table.Columns.Contains("EmailVerificationToken") && row["EmailVerificationToken"] != DBNull.Value ? (string)row["EmailVerificationToken"] : "";
            user.googleSubject = row.Table.Columns.Contains("GoogleSubject") && row["GoogleSubject"] != DBNull.Value ? (string)row["GoogleSubject"] : "";

            LoadBaseData(user, row);

            return user;
        }

        public static void SaveUser(SectorumUser user)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@UserID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = user.userID,
            };

            db.ExecuteStoredProcedure("SaveUser", new Dictionary<String, dynamic>() {
                { "@LoginID", user.loginID },
                { "@Password", user.password },
                { "@IsAdmin", user.isAdmin },
                { "@IsSuperAdmin", user.isSuperAdmin },
                { "@CreatedDate", user.createdDate },
                { "@UpdatedDate", user.updatedDate },
                { "@Active", user.active },
                { "@SessionGUID", user.sessionGUID },
                { "@LastLoginDate", user.lastLoginDate },
                { "@LastLoginIP", user.lastLoginIP },
                { "@SecurityQuestion", user.securityQuestion },
                { "@SecurityAnswer", user.securityAnswer },
                { "@Seed", user.seed },
                { "@UserLogonMessage", user.userLogonMessage },
                { "@PremiumMember", user.premiumMember },
                { "@PremiumMemberStartDate", user.premiumMemberStartDate },
                { "@PremiumMemberEndDate", user.premiumMemberEndDate },
                { "@AdBlockEnabled", user.adBlockEnabled },
                { "@AdBlockStartDate", user.adBlockStartDate },
                { "@AdBlockEndDate", user.adBlockEndDate },
                { "@Email", user.email },
                { "@EmailVerified", user.emailVerified },
                { "@EmailVerificationToken", user.emailVerificationToken },
                { "@GoogleSubject", String.IsNullOrWhiteSpace(user.googleSubject) ? (object)DBNull.Value : user.googleSubject },
        }, new List<SqlParameter>() {
                sp1
            });

            if (user.userID == 0)
            {
                user.userID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            SectorumUser sectorumUser = (SectorumUser)MemberwiseClone();

            sectorumUser.galaxies = new List<long>();

            foreach (long gid in galaxies)
            {
                sectorumUser.galaxies.Add(gid);
            }

            return sectorumUser;
        }
    }
}
