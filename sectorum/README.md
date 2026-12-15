# Sectorum client

## Google sign-in setup

1. In Google Cloud, create an OAuth 2.0 client of type **Web application**.
2. Add the deployed game origin (for example, `https://game.sectorum.net`) and each local development origin to **Authorized JavaScript origins**.
3. Set the OAuth client ID as `GoogleClientId` in the backend's `C:\SectorumData\sectorum.config`. This is a public client identifier, not a client secret.
4. Build the Flutter web client with the same value:

   ```text
   flutter build web --release --dart-define=GOOGLE_CLIENT_ID=YOUR_CLIENT_ID.apps.googleusercontent.com
   ```

   `Rebuild-Flutter-Frontend.ps1` reads this value from `C:\SectorumData\sectorum.config` automatically. The legacy batch build accepts it through the `GOOGLE_CLIENT_ID` environment variable.
5. Restore NuGet packages for the ASP.NET project and run `Update SQL/migration_google_sign_in_sqlserver.sql` against an existing SQL Server database before deploying the backend.

The backend must use the same client ID so it can reject ID tokens issued to other applications. No Google client secret is used by this sign-in flow.
