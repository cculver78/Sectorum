using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Web;


namespace Sectorum.Util
{
    public class MailUtil
    {
        string relayServer = "";
        string supportEmail = "";
        string emailEnabled = "";

        public MailUtil()
        {
            relayServer = System.Configuration.ConfigurationManager.AppSettings["EmailRelayServer"];
            supportEmail = System.Configuration.ConfigurationManager.AppSettings["SupportEmail"];
            emailEnabled = System.Configuration.ConfigurationManager.AppSettings["EmailEnabled"];
        }

        public string SendMailToSupport(string subject, string content)
        {
            return SendMail("support@example.com", subject, content);
        }

        public string SendMail(string to, string subject, string content, string cc = null, string bcc = null, string from = null, bool html = false)
        {
            string errors = null;

            try
            {
                if (string.IsNullOrWhiteSpace(emailEnabled) || String.Equals(emailEnabled, "false", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                if (string.IsNullOrWhiteSpace(relayServer))
                {
                    return "Email configuration error: Relay server is not configured.";
                }

                if (from == null)
                {
                    from = supportEmail ?? "support@example.com";
                }

                using (SmtpClient client = new SmtpClient(relayServer, 25))
                {
                    using (MailMessage mail = new MailMessage(from, to, subject, content))
                    {
                        mail.IsBodyHtml = html;

                        if (!string.IsNullOrWhiteSpace(cc))
                        {
                            mail.CC.Add(cc);
                        }

                        if (!string.IsNullOrWhiteSpace(bcc))
                        {
                            mail.Bcc.Add(bcc);
                        }

                        client.Send(mail);
                    }
                }
            }
            catch (Exception ex)
            {
                errors = "Unable to send mail. " + ex.Message + ": " + ex.StackTrace;
            }

            return errors;
        }
    }
}