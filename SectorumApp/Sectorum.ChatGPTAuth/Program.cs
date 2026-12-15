using System;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sectorum.Services;

namespace Sectorum.ChatGPTAuth
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("==================================================");
            Console.WriteLine("    Sectorum - ChatGPT Plan-Backed Auth CLI       ");
            Console.WriteLine("==================================================");
            Console.ResetColor();

            string command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";

            var credentialStore = new ChatGptCredentialStore();
            var authService = new ChatGptAuthService(credentialStore);

            try
            {
                switch (command)
                {
                    case "connect":
                        return await HandleConnectAsync(authService, args);

                    case "status":
                        return HandleStatus(credentialStore);

                    case "disconnect":
                        return await HandleDisconnectAsync(authService);

                    case "smoke-test":
                        return await HandleSmokeTestAsync(authService, args);

                    case "help":
                    case "--help":
                    case "-h":
                    default:
                        PrintUsage();
                        return 0;
                }
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n[ERROR] " + ex.Message);
                Console.ResetColor();
                return 1;
            }
        }

        private static async Task<int> HandleConnectAsync(ChatGptAuthService authService, string[] args)
        {
            int port = 14551;
            bool noBrowser = false;

            for (int i = 1; i < args.Length; i++)
            {
                if (args[i].Equals("--port", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    int.TryParse(args[++i], out port);
                }
                else if (args[i].Equals("--no-browser", StringComparison.OrdinalIgnoreCase))
                {
                    noBrowser = true;
                }
            }

            Console.WriteLine("\nStarting authorization flow on port " + port + "...");
            Console.WriteLine("If connecting on a remote headless server, forward the loopback port with:");
            Console.ForegroundColor = ConsoleColor.DarkYellow;
            Console.WriteLine("  ssh -N -L 127.0.0.1:" + port + ":127.0.0.1:" + port + " user@server\n");
            Console.ResetColor();

            var metadata = await authService.ConnectInteractiveAsync(
                port: port,
                openBrowser: !noBrowser,
                logMessage: msg => Console.WriteLine("[Auth] " + msg));

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n[SUCCESS] Connected successfully!");
            Console.ResetColor();
            Console.WriteLine("  Account:          " + (metadata.AccountEmail ?? metadata.Subject ?? "Unknown"));
            Console.WriteLine("  Issued Client ID: " + (metadata.IssuedClientId ?? "None"));
            Console.WriteLine("  Host ID:          " + metadata.ExtAgentHostId);
            Console.WriteLine("  Scopes:           " + string.Join(", ", metadata.GrantedScopes ?? new System.Collections.Generic.List<string>()));
            Console.WriteLine("  Token Expiry:     " + (metadata.AccessTokenExpiresAtUtc?.ToString("u") ?? "None"));
            return 0;
        }

        private static int HandleStatus(ChatGptCredentialStore credentialStore)
        {
            Console.WriteLine("\nChecking stored credentials...");
            var metadata = credentialStore.GetInstallationMetadata();
            var secrets = credentialStore.LoadSecrets();

            if (metadata == null)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("No installation metadata found. Run 'connect' to initiate registration.");
                Console.ResetColor();
                return 0;
            }

            bool hasTokens = secrets != null && !string.IsNullOrWhiteSpace(secrets.AccessToken);

            Console.WriteLine("  Connection State:   " + metadata.ConnectionState);
            Console.WriteLine("  Tokens Available:   " + (hasTokens ? "YES" : "NO"));
            Console.WriteLine("  Host ID:            " + (metadata.ExtAgentHostId ?? "None"));
            Console.WriteLine("  Issued Client ID:   " + (metadata.IssuedClientId ?? "None"));
            Console.WriteLine("  Account Email:      " + (metadata.AccountEmail ?? "Not signed in"));
            Console.WriteLine("  Granted Scopes:     " + (metadata.GrantedScopes != null ? string.Join(", ", metadata.GrantedScopes) : "None"));
            Console.WriteLine("  Access Token Exp:   " + (metadata.AccessTokenExpiresAtUtc?.ToString("u") ?? "None"));
            Console.WriteLine("  Earliest Refresh:   " + (metadata.EarliestRefreshAtUtc?.ToString("u") ?? "None"));
            Console.WriteLine("  Updated At:         " + (metadata.UpdatedAtUtc?.ToString("u") ?? "None"));
            Console.WriteLine("  Store Path:         " + credentialStore.StorageDirectory);

            if (hasTokens)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\nCredentials are ready for plan-backed inference.");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\nNo active session. Run 'connect' to sign in with your ChatGPT account.");
                Console.ResetColor();
            }

            return 0;
        }

        private static async Task<int> HandleDisconnectAsync(ChatGptAuthService authService)
        {
            Console.WriteLine("\nInitiating disconnect and token revocation...");
            bool revoked = await authService.DisconnectAsync(msg => Console.WriteLine("[Disconnect] " + msg));

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n[SUCCESS] Disconnected locally.");
            if (!revoked)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Notice: Remote revocation could not be confirmed by OpenAI; local credentials cleared.");
            }
            Console.ResetColor();
            return 0;
        }

        private static async Task<int> HandleSmokeTestAsync(ChatGptAuthService authService, string[] args)
        {
            string model = args.Length > 1
                ? args[1]
                : (ConfigurationManager.AppSettings["ChatGptNpcModel"] ?? "gpt-6-luna");
            Console.WriteLine("\nQuerying OpenAI /v1/models to verify account access for '" + model + "'...");

            bool available = await authService.SmokeTestModelsAsync(model);
            if (available)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("[PASS] Model '" + model + "' is listable and available on this ChatGPT account!");
                Console.ResetColor();
                return 0;
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("[WARN] Connected successfully, but model '" + model + "' was not found in the listable models.");
                Console.ResetColor();
                return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("\nUsage: Sectorum.ChatGPTAuth.exe <command> [options]");
            Console.WriteLine("\nCommands:");
            Console.WriteLine("  connect      Authenticate via ChatGPT OAuth and store credentials in App_Data/chatgpt");
            Console.WriteLine("               Options: --port <port> (default: 14551), --no-browser");
            Console.WriteLine("  status       Display connection state and metadata without exposing tokens");
            Console.WriteLine("  disconnect   Revoke tokens with OpenAI and wipe local credentials");
            Console.WriteLine("  smoke-test [model] Verify model access (default: ChatGptNpcModel, then gpt-6-luna)");
            Console.WriteLine("  help         Show this help screen\n");
        }
    }
}
