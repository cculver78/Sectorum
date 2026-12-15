using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Http;
using System.IO;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using System.Web.Security;
using System.Web.SessionState;
using System.Configuration;

namespace Sectorum
{
    public class WebApiApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            GlobalConfiguration.Configure(WebApiConfig.Register);
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }

        protected void Application_BeginRequest(object sender, EventArgs e)
        {
            HttpRequest request = HttpContext.Current.Request;
            HttpResponse response = HttpContext.Current.Response;
            string origin = request.Headers["Origin"];

            if (!String.IsNullOrWhiteSpace(origin))
            {
                string configuredOrigins = ConfigurationManager.AppSettings["AllowedCorsOrigins"] ?? "";
                bool allowed = configuredOrigins.Split(',')
                    .Select(value => value.Trim())
                    .Any(value => String.Equals(value, origin, StringComparison.OrdinalIgnoreCase));

                if (!allowed)
                {
                    if (request.HttpMethod == "OPTIONS")
                    {
                        response.StatusCode = 403;
                        HttpContext.Current.ApplicationInstance.CompleteRequest();
                    }
                    return;
                }

                response.Headers["Access-Control-Allow-Origin"] = origin;
                response.Headers["Vary"] = "Origin";
                response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
                response.Headers["Access-Control-Allow-Headers"] = "Content-Type, App-Source, X-Sectorum-Session, X-Sectorum-GalaxyID, X-Sectorum-Request-Id, X-Sectorum-Scheduler-Secret";
            }

            if (request.HttpMethod == "OPTIONS")
            {
                response.StatusCode = 204;
                HttpContext.Current.ApplicationInstance.CompleteRequest();
            }
        }
    }
}
