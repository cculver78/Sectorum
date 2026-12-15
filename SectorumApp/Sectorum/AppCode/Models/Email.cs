using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using Sectorum.Util;

namespace Sectorum.Models
{
    public class Email : Entity, ICloneable
    {
        public long emailID = 0;
        public long galaxyID = 0;
        public long currentInboxID = 0; // when an email is sent, there are 2 copies, one in the sending player's inbox, and one in the receiving player's inbox
        public String folder = "inbox";
        public long fromPlayerID = 0;
        public long toPlayerID = 0;
        public long toCorporationID = 0;
        public String subject = "";
        public String text = "";
        public bool opened = false;
        public DateTime sendDate = new DateTime(2000, 1, 1);
        public DateTime openedDate = new DateTime(2000, 1, 1);

        // pulled back from some queries
        public String fromPlayerName = "";
        public String toPlayerName = "";
        public String toCorporationName = "";

        public Email() : base()
        {
        }

        public static Email LoadEmail(DataRow row)
        {
            Email email = new Email();

            email.emailID = (long)row["EmailID"];
            email.galaxyID = (long)row["GalaxyID"];
            email.currentInboxID = (long)row["CurrentInboxID"];
            email.folder = (string)row["Folder"];
            email.fromPlayerID = (long)row["FromPlayerID"];
            email.toPlayerID = (long)row["ToPlayerID"];
            email.toCorporationID = (long)row["ToCorporationID"];
            email.subject = (string)row["Subject"];
            email.text = (string)row["Text"];
            email.opened = (bool)row["Opened"];
            email.sendDate = (DateTime)row["SendDate"];
            email.openedDate = (DateTime)row["OpenedDate"];

            email.fromPlayerName = row["FromPlayerName"] != DBNull.Value ? (string)row["FromPlayerName"] : "System";
            email.toPlayerName = row["ToPlayerName"] != DBNull.Value ? (string)row["ToPlayerName"] : "";
            email.toCorporationName = row["ToCorporationName"] != DBNull.Value ? (string)row["ToCorporationName"] : "";

            return email;
        }

        public static void SaveEmail(Email email)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@EmailID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = email.emailID
            };

            db.ExecuteStoredProcedure("SaveEmail", new Dictionary<String, dynamic>() {
                { "@GalaxyID", email.galaxyID },
                { "@CurrentInboxID", email.currentInboxID },
                { "@Folder", email.folder },
                { "@FromPlayerID", email.fromPlayerID },
                { "@ToPlayerID", email.toPlayerID },
                { "@ToCorporationID", email.toCorporationID },
                { "@Subject", email.subject },
                { "@Text", email.text },
                { "@Opened", email.opened },
                { "@SendDate", email.sendDate },
                { "@OpenedDate", email.openedDate },
             }, new List<SqlParameter>() {
                        sp1
                    });

            if (email.emailID == 0)
            {
                email.emailID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            Email email = (Email)MemberwiseClone();

            return email;
        }

        public void PrepareForSerialization()
        {
            subject = StringUtil.StrongEscape(subject, false);
            text = StringUtil.StrongEscape(text, false);
        }
    }
}
