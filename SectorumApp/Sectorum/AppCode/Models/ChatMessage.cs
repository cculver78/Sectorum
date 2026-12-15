using Sectorum.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Sectorum.Models
{
    public class ChatMessage
    {
        public static long ID_COUNTER = 1;

        public long msgID = 0;
        public long fromPlayerID = 0;
        public long toPlayerID = 0; // -1 means ALL
        public String fromPlayerName = "";
        public String toPlayerName = "";
        public String text = "";
        public String createDateString = "";
        public DateTime createDate = DateTime.Now;

        public ChatMessage()
        {
            msgID = ID_COUNTER++;

            createDate = DateTime.Now;
            createDateString = createDate.ToString("HH:mm:ss");            
        }

        public object Clone()
        {
            ChatMessage sm = (ChatMessage)MemberwiseClone();

            return sm;
        }

        public void PrepareForSerialization()
        {
            text = StringUtil.StrongEscape(text, false);
        }


    }
}